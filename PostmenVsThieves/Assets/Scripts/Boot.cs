using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum Launch { None, Single, Host, Join }

// Chosen in the main menu before the Game scene loads.
public static class GameMode {
    public static Launch Next;       // what Boot starts when the Game scene opens
    public static bool Single;
    public static bool HumanPostman = true;
    public static bool SmallMap = false;
    public static int TeamSize = 2;
    public static string HostIp = "127.0.0.1";
    public static string Notice;     // why the last game ended, shown by the menu
}

public class Boot : MonoBehaviour {
    const string MenuScene = "MainMenu";
    public GameObject playerPrefab, gamePrefab;
    NetworkManager nm; UnityTransport utp;
    bool started, connected, leaving;

    void Start() {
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
            res.CreatePlayerObject = res.Approved;
        };
        nm.OnServerStarted += () => Instantiate(gamePrefab).GetComponent<NetworkObject>().Spawn();

        GameMode.Single = launch == Launch.Single;
        if (launch == Launch.Single) {
            utp.SetConnectionData("127.0.0.1", 7778, "127.0.0.1");
            started = nm.StartHost();
            if (started) StartCoroutine(AddBots());
        } else if (launch == Launch.Host) {
            utp.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
            started = nm.StartHost();
        } else {
            utp.SetConnectionData(GameMode.HostIp, 7777);
            started = nm.StartClient();
        }
        if (!started) Leave(launch == Launch.Join ? "Could not connect to that address." : "Could not start. Is a game already running?");
    }

    void Update() {
        if (!started || leaving) return;
        connected |= nm.IsConnectedClient;
        if (!nm.IsListening) Leave(connected ? "The connection to the game was lost." : "Could not connect to the host.");
        else if (Input.GetKeyDown(KeyCode.F10) && !InIntro) Leave(null);
    }

    // leaving during the intro cinematic would strand its camera and props
    static bool InIntro => Game.I && Game.I.running.Value && Game.I.endTime.Value - Game.I.Now > Game.I.matchSeconds;

    void Leave(string notice) {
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

    IEnumerator AddBots() {
        while (!Game.I || nm.LocalClient?.PlayerObject == null) yield return null;
        yield return null;
        foreach (bool postman in new[] { true, false }) {
            bool humanTeam = postman == GameMode.HumanPostman;
            for (int slot = humanTeam ? 1 : 0; slot < GameMode.TeamSize; slot++) {
                var go = Instantiate(playerPrefab);
                go.name = (postman ? "Bot_Postman_" : "Bot_Thief_") + slot;
                var p = go.GetComponent<Player>();
                p.IsBot = true; p.botPostman = postman; p.botSlot = slot; // must be set before Spawn
                go.GetComponent<NetworkObject>().Spawn(true);
            }
        }
        yield return new WaitForSeconds(1);
        Game.I.StartMatch();
    }

    void OnGUI() {
        if (!started || leaving || connected) return;
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var box = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / s / 2 - 220, 310, 440, 100), $"Connecting to {GameMode.HostIp}...\nF10 to cancel", box);
    }
}
