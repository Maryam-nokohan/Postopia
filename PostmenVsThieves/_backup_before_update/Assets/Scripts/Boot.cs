using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Chosen in the menu before the network starts.
public static class GameMode {
    public static bool Single;
    public static bool HumanPostman = true;
    public static bool SmallMap = false;
}

public class Boot : MonoBehaviour {
    public GameObject playerPrefab, gamePrefab;
    enum Page { Main, Single, Multi }
    Page page;
    NetworkManager nm; UnityTransport utp; string ip = "127.0.0.1";
    int teamSize = 2;

    void Start() {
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
    }

    void Update() {
        if (nm && nm.IsListening && Input.GetKeyDown(KeyCode.F10) && !InIntro) {
            StopAllCoroutines();
            nm.Shutdown();
            page = Page.Main;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
    }

    // leaving during the intro cinematic would strand its camera and props
    static bool InIntro => Game.I && Game.I.running.Value && Game.I.endTime.Value - Game.I.Now > Game.I.matchSeconds;

    void StartSingle() {
        GameMode.Single = true;
        utp.SetConnectionData("127.0.0.1", 7778, "127.0.0.1");
        if (nm.StartHost()) StartCoroutine(AddBots());
    }

    IEnumerator AddBots() {
        while (!Game.I || nm.LocalClient?.PlayerObject == null) yield return null;
        yield return null;
        foreach (bool postman in new[] { true, false }) {
            bool humanTeam = postman == GameMode.HumanPostman;
            for (int slot = humanTeam ? 1 : 0; slot < teamSize; slot++) {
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
        if (!nm || nm.IsListening || nm.ShutdownInProgress) return;
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(20, 20, 16, 16) };
        var title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        var label = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        var button = new GUIStyle(GUI.skin.button) { fontSize = 20, fixedHeight = 44, margin = new RectOffset(4, 4, 6, 6) };
        var field = new GUIStyle(GUI.skin.textField) { fontSize = 20, fixedHeight = 36, alignment = TextAnchor.MiddleCenter };

        GUILayout.BeginArea(new Rect(Screen.width / s / 2 - 190, 140, 380, 480), box);
        GUILayout.Label("POSTMEN VS THIEVES", title);
        GUILayout.Space(12);

        if (page == Page.Main) {
            if (GUILayout.Button("Single Player", button)) page = Page.Single;
            if (GUILayout.Button("Multiplayer", button)) page = Page.Multi;
        } else if (page == Page.Single) {
            GUILayout.Label("Choose your team", label);
            GUILayout.BeginHorizontal();
            TeamButton("Postmen", true, new Color(.35f, .65f, 1), button);
            TeamButton("Thieves", false, new Color(1, .4f, .45f), button);
            GUILayout.EndHorizontal();
            GUILayout.Label($"Players per team: {teamSize}", label);
            teamSize = Mathf.RoundToInt(GUILayout.HorizontalSlider(teamSize, 1, 4));
            GUILayout.Space(16);
            GameMode.SmallMap = GUILayout.Toggle(GameMode.SmallMap, " Small map (no downtown)");
            if (GUILayout.Button("Start", button)) StartSingle();
            if (GUILayout.Button("Back", button)) page = Page.Main;
        } else {
            GameMode.SmallMap = GUILayout.Toggle(GameMode.SmallMap, " Small map (host decides)");
            if (GUILayout.Button("Host", button)) {
                GameMode.Single = false;
                utp.SetConnectionData("127.0.0.1", 7777, "0.0.0.0"); nm.StartHost();
            }
            GUILayout.Label("Host IP:", label);
            ip = GUILayout.TextField(ip, field);
            if (GUILayout.Button("Join", button)) {
                GameMode.Single = false;
                utp.SetConnectionData(ip.Trim(), 7777); nm.StartClient();
            }
            if (GUILayout.Button("Back", button)) page = Page.Main;
        }
        GUILayout.Space(8);
        GUILayout.Label("In game: F10 returns to this menu", label);
        GUILayout.EndArea();
    }

    void TeamButton(string name, bool postman, Color colour, GUIStyle style) {
        var old = GUI.backgroundColor;
        bool picked = GameMode.HumanPostman == postman;
        if (picked) GUI.backgroundColor = colour;
        if (GUILayout.Button(picked ? $"> {name} <" : name, style)) GameMode.HumanPostman = postman;
        GUI.backgroundColor = old;
    }
}
