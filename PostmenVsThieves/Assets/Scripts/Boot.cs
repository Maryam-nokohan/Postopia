using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum Launch { None, Single, Host, Join }

// Chosen in the main menu before the Game scene loads.
public static class GameMode {
    public static Launch Next;       // what Boot starts when the Game scene opens
    public static bool Single;
    public static bool Tutorial, TutorialThief; // set by the Tutorial scene
    public static bool HumanPostman = true;
    public static bool SmallMap = false;
    public static int TeamSize = 2;
    public static string HostIp = "";    // a join code (internet) or an IP address (LAN)
    public static string JoinCode;       // set while hosting online
    public static string Notice;     // why the last game ended, shown by the menu
}

public class Boot : MonoBehaviour {
    const string MenuScene = "MainMenu";
    public GameObject playerPrefab, gamePrefab;
    NetworkManager nm; UnityTransport utp;
    bool started, connected, leaving;

    async void Start() {
        var launch = GameMode.Next; GameMode.Next = Launch.None;
        // Game.unity was opened without the menu
        if (launch == Launch.None) { leaving = true; SceneManager.LoadScene(MenuScene); return; }

        nm = gameObject.AddComponent<NetworkManager>();
        utp = gameObject.AddComponent<UnityTransport>();
        nm.NetworkConfig = new NetworkConfig { NetworkTransport = utp, PlayerPrefab = playerPrefab };
        nm.AddNetworkPrefab(gamePrefab);
        nm.NetworkConfig.ConnectionApproval = true;
        nm.ConnectionApprovalCallback = (req, res) => {
            // single player accepts only the host itself
            res.Approved = GameMode.Single ? req.ClientNetworkId == NetworkManager.ServerClientId : nm.ConnectedClientsIds.Count < 8;
            res.CreatePlayerObject = false; // the lobby spawns players once sides are picked
        };
        nm.OnServerStarted += () => Instantiate(gamePrefab).GetComponent<NetworkObject>().Spawn();

        GameMode.Single = launch == Launch.Single;
        GameMode.JoinCode = null;
        if (launch == Launch.Single) {
            utp.SetConnectionData("127.0.0.1", 7778, "127.0.0.1");
            started = nm.StartHost();
        } else if (launch == Launch.Host) {
            try {
                await SignIn();
                var allocation = await RelayService.Instance.CreateAllocationAsync(7); // 7 friends + host
                GameMode.JoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                utp.UseWebSockets = true; // TCP 443, for networks that block UDP
                utp.SetRelayServerData(allocation.ToRelayServerData("wss"));
            } catch (System.Exception e) {
                Debug.LogWarning("Online hosting failed, hosting on LAN only: " + e);
                GameMode.JoinCode = null;
                utp.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
            }
            if (!this) return;
            started = nm.StartHost();
        } else if (GameMode.HostIp.Contains(".")) { // LAN or VPN address
            utp.SetConnectionData(GameMode.HostIp, 7777);
            started = nm.StartClient();
        } else {
            try {
                await SignIn();
                var join = await RelayService.Instance.JoinAllocationAsync(GameMode.HostIp.Trim().ToUpperInvariant());
                utp.UseWebSockets = true; // TCP 443, for networks that block UDP
                utp.SetRelayServerData(join.ToRelayServerData("wss"));
            } catch (System.Exception e) {
                Debug.LogWarning("Join failed: " + e);
                if (this) Leave("Could not join. Check the code and your internet.");
                return;
            }
            if (!this) return;
            started = nm.StartClient();
        }
        if (started) nm.SceneManager.VerifySceneBeforeLoading = (index, name, mode) => name != LobbyStage.SceneName;
        if (!started) Leave(launch == Launch.Join ? "Could not connect to that address." : "Could not start. Is a game already running?");
    }

    static async Task SignIn() {
        if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    void Update() {
        if (!started || leaving) return;
        connected |= nm.IsConnectedClient;
        if (!nm.IsListening) Leave(connected ? "The connection to the game was lost." : "Could not connect to the host.");
        else if (Input.GetKeyDown(KeyCode.F10) && !InIntro) Leave(null);
    }

    // leaving during the intro cinematic would strand its camera and props
    static bool InIntro => Game.I && Game.I.running.Value && Game.I.endTime.Value - Game.I.Now > Game.I.matchSeconds;

    public void Leave(string notice) {
        if (leaving) return;
        leaving = true;
        GameMode.Notice = notice;
        StopAllCoroutines();
        StartCoroutine(BackToMenu());
    }

    IEnumerator BackToMenu() {
        if (nm.IsListening) nm.Shutdown();
        while (nm.ShutdownInProgress) yield return null;
        yield return null;
        SceneManager.LoadScene(MenuScene);
        Destroy(gameObject); // the network manager survives scene loads, so remove it by hand
    }

    void OnGUI() {
        if (leaving || connected) return;
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var box = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / s / 2 - 220, 310, 440, 100), started ? "Connecting...\nF10 to cancel" : "Going online...", box);
    }
}
