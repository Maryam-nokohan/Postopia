using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
public class Boot : MonoBehaviour {
    public GameObject playerPrefab, gamePrefab;
    NetworkManager nm; UnityTransport utp; string ip = "127.0.0.1";
    void Start() {
        nm = gameObject.AddComponent<NetworkManager>();
        utp = gameObject.AddComponent<UnityTransport>();
        nm.NetworkConfig = new NetworkConfig { NetworkTransport = utp, PlayerPrefab = playerPrefab };
        nm.AddNetworkPrefab(gamePrefab);
        nm.NetworkConfig.ConnectionApproval = true;
        nm.ConnectionApprovalCallback = (req, res) => { res.Approved = nm.ConnectedClientsIds.Count < 8; res.CreatePlayerObject = res.Approved; };
        nm.OnServerStarted += () => Instantiate(gamePrefab).GetComponent<NetworkObject>().Spawn();
    }
    void OnGUI() {
        if (!nm || nm.IsListening) return;
        GUILayout.BeginArea(new Rect(Screen.width / 2 - 120, Screen.height / 2 - 90, 240, 180), GUI.skin.box);
        GUILayout.Label("POSTMEN VS THIEVES");
        if (GUILayout.Button("Host")) { utp.SetConnectionData("127.0.0.1", 7777, "0.0.0.0"); nm.StartHost(); }
        GUILayout.Label("Host IP:"); ip = GUILayout.TextField(ip);
        if (GUILayout.Button("Join")) { utp.SetConnectionData(ip.Trim(), 7777); nm.StartClient(); }
        GUILayout.EndArea();
    }
}
