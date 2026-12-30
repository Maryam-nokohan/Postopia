using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public struct LobbyMember : INetworkSerializable, System.IEquatable<LobbyMember> {
    public ulong id; public FixedString64Bytes name; public int team; public bool ready;
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter {
        s.SerializeValue(ref id); s.SerializeValue(ref name); s.SerializeValue(ref team); s.SerializeValue(ref ready);
    }
    public bool Equals(LobbyMember o) => id == o.id && name.Equals(o.name) && team == o.team && ready == o.ready;
}

// The crew lobby: everyone picks a side, readies up, then the host starts. Team 0 = postmen, 1 = thieves.
public partial class Game {
    public NetworkList<LobbyMember> members;
    public NetworkVariable<bool> inLobby = new(true), fillBots = new();
    public NetworkVariable<int> teamSize = new(2);
    public NetworkVariable<FixedString64Bytes> hostAddress = new();
    bool starting; float copiedUntil; string notice = "";

    void Awake() => members = new NetworkList<LobbyMember>();

    void LobbySpawn() {
        if (IsServer) {
            teamSize.Value = GameMode.Tutorial ? 1 : Mathf.Clamp(GameMode.TeamSize, 1, 4);
            fillBots.Value = GameMode.Single;
            hostAddress.Value = GameMode.JoinCode ?? LocalAddress();
            NetworkManager.OnClientDisconnectCallback += Left;
        }
        Cursor.lockState = CursorLockMode.None;
        if (!FindObjectOfType<LobbyStage>()) new GameObject("LobbyStageLoader").AddComponent<LobbyStage>();
        JoinServerRpc(Postopia.PostopiaMenu.PlayerName, (GameMode.Tutorial ? GameMode.TutorialThief : Postopia.PostopiaMenu.IsThief) ? 1 : 0);
    }
    void LobbyDespawn() { if (IsServer && NetworkManager) NetworkManager.OnClientDisconnectCallback -= Left; }

    static string LocalAddress() {
        try {
            var all = Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToList();
            return all.FirstOrDefault(a => a.StartsWith("192.168.")) ?? all.FirstOrDefault(a => !a.StartsWith("127.")) ?? "127.0.0.1";
        } catch { return "unknown"; }
    }
    int IndexOf(ulong id) { for (int i = 0; i < members.Count; i++) if (members[i].id == id) return i; return -1; }
    int CountOn(int team) { int n = 0; foreach (var m in members) if (m.team == team) n++; return n; }

    [ServerRpc(RequireOwnership = false)] void JoinServerRpc(FixedString64Bytes name, int wanted, ServerRpcParams rpc = default) {
        ulong id = rpc.Receive.SenderClientId;
        if (IndexOf(id) >= 0) return;
        int team = wanted == 1 ? 1 : 0;
        if (CountOn(team) >= teamSize.Value) team = 1 - team;
        members.Add(new LobbyMember { id = id, name = name, team = team });
        teamSize.Value = Mathf.Clamp(Mathf.Max(teamSize.Value, CountOn(team)), 1, 4);
        if (!inLobby.Value) { // joined during a match: take a bot's place
            var bot = FindObjectsOfType<Player>().FirstOrDefault(p => p.IsBot && p.team.Value == team);
            int slot = bot ? bot.botSlot : CountOn(team) - 1;
            if (bot) bot.NetworkObject.Despawn(true);
            SpawnPlayer(team, slot, id, false);
        }
    }
    [ServerRpc(RequireOwnership = false)] void SideServerRpc(int team, ServerRpcParams rpc = default) {
        int i = IndexOf(rpc.Receive.SenderClientId);
        if (!inLobby.Value || i < 0 || team < 0 || team > 1) return;
        var m = members[i];
        if (m.team == team || CountOn(team) >= teamSize.Value) return;
        m.team = team; m.ready = false; members[i] = m;
    }
    [ServerRpc(RequireOwnership = false)] void ReadyServerRpc(ServerRpcParams rpc = default) {
        int i = IndexOf(rpc.Receive.SenderClientId);
        if (!inLobby.Value || i < 0) return;
        var m = members[i]; m.ready = !m.ready; members[i] = m;
    }
    void Left(ulong id) { int i = IndexOf(id); if (i >= 0) members.RemoveAt(i); }

    // ---------- server: start and stop ----------
    string Blocker() {
        foreach (var m in members) if (m.id != NetworkManager.ServerClientId && !m.ready) return "Waiting for everyone to be ready";
        if (!fillBots.Value && members.Count > 1 && (CountOn(0) == 0 || CountOn(1) == 0)) return "Both sides need a player (or turn bots on)";
        return null;
    }
    void BeginMatch() {
        if (!IsServer || starting || Blocker() != null) return;
        starting = true; inLobby.Value = false;
        int host = IndexOf(NetworkManager.ServerClientId);
        GameMode.HumanPostman = host < 0 || members[host].team == 0;
        for (int team = 0; team < 2; team++) {
            int slot = 0;
            foreach (var m in members) if (m.team == team) SpawnPlayer(team, slot++, m.id, false);
            while (fillBots.Value && slot < teamSize.Value) SpawnPlayer(team, slot++, 0, true);
        }
        StartCoroutine(StartSoon());
    }
    IEnumerator StartSoon() { yield return new WaitForSeconds(1); starting = false; StartMatch(); }
    void SpawnPlayer(int team, int slot, ulong id, bool bot) {
        var go = Instantiate(NetworkManager.NetworkConfig.PlayerPrefab);
        var p = go.GetComponent<Player>();
        p.team.Value = team; p.slot.Value = slot; // set before spawning, so the right character is built
        int who = bot ? -1 : IndexOf(id);
        p.storyName = who >= 0 ? members[who].name.ToString() : (team == 0 ? "Stork bot " : "Frog bot ") + (slot + 1);
        if (bot) {
            go.name = (team == 0 ? "Bot_Postman_" : "Bot_Thief_") + slot;
            p.IsBot = true; p.botSlot = slot;
            go.GetComponent<NetworkObject>().Spawn(true);
        } else go.GetComponent<NetworkObject>().SpawnAsPlayerObject(id, true);
    }
    public bool CanReturnToLobby => IsServer && !starting && !inLobby.Value && !(running.Value && endTime.Value - Now > matchSeconds);
    public void ReturnToLobby() {
        if (!CanReturnToLobby) return;
        running.Value = false; goldenOut.Value = false; matchStory = ""; portalOn.Value = portalWarn.Value = false; jamUntil.Value = 0; endTime.Value = 0;
        foreach (var p in FindObjectsOfType<Player>()) p.NetworkObject.Despawn(true);
        for (int i = 0; i < members.Count; i++) { var m = members[i]; m.ready = false; members[i] = m; }
        inLobby.Value = true;
    }

    // ---------- the lobby screen: drawn over the Lobby scene ----------
    void OnGUI() {
        if (!IsSpawned || !inLobby.Value || GameMode.Tutorial) return;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        int me = IndexOf(NetworkManager.LocalClientId);
        bool stage = LobbyStage.View;
        PostArt.Begin(stage ? Color.clear : PostArt.Paper);
        PostArt.Title(new Rect(486, 24, 700, 110), "CREW LOBBY");
        if (!stage) PostArt.Text(new Rect(286, 420, 1100, 80), Application.CanStreamedLevelBeLoaded(LobbyStage.SceneName)
            ? "Loading..." : "Lobby scene missing: stop Play, then run PvT > Build Lobby Scene", 34, PostArt.Ink);

        // invite card, top left
        PostArt.Sheet(new Rect(30, 30, 420, 190), PostArt.Paper, PostArt.Blue);
        PostArt.Sticker(new Vector2(60, 34), -28);
        if (GameMode.Single) PostArt.Text(new Rect(30, 30, 420, 190), "SOLO RUN", 48, PostArt.Ink);
        else if (IsServer) {
            PostArt.Text(new Rect(30, 48, 420, 30), GameMode.JoinCode != null ? "SEND FRIENDS THIS CODE" : "LAN ONLY: SEND THIS ADDRESS", 24, PostArt.Ink);
            PostArt.Text(new Rect(30, 86, 420, 46), hostAddress.Value.ToString(), 42, PostArt.Blue);
            if (PostArt.Button(new Rect(120, 146, 240, 52), Time.unscaledTime < copiedUntil ? "COPIED!" : "COPY", 28)) {
                GUIUtility.systemCopyBuffer = hostAddress.Value.ToString(); copiedUntil = Time.unscaledTime + 1.5f;
            }
        } else PostArt.Text(new Rect(30, 30, 420, 190), "IN THE HOST'S CREW", 34, PostArt.Ink);
        if (PostArt.Button(new Rect(30, 244, 170, 54), "LEAVE", 26)) FindObjectOfType<Boot>().Leave(null);

        // match rules, top right (host only can change them)
        if (PostArt.Button(new Rect(1232, 30, 410, 64), $"TEAM SIZE   {teamSize.Value} v {teamSize.Value}", 30, false, IsServer)) {
            int least = Mathf.Max(1, Mathf.Max(CountOn(0), CountOn(1)));
            teamSize.Value = teamSize.Value >= 4 ? least : teamSize.Value + 1;
            GameMode.TeamSize = teamSize.Value;
        }
        if (PostArt.Button(new Rect(1232, 112, 410, 64), smallMap.Value ? "MAP   SMALL" : "MAP   FULL CITY", 30, false, IsServer)) {
            GameMode.SmallMap = smallMap.Value = !smallMap.Value; target.Value = Arena.NextDelivery();
        }
        if (PostArt.Button(new Rect(1232, 194, 410, 64), "FILL WITH BOTS   " + (fillBots.Value ? "ON" : "OFF"), 30, false, IsServer)) fillBots.Value = !fillBots.Value;

        if (stage) { NamePlates(0, me); NamePlates(1, me); }
        SideButton(0, new Rect(60, 790, 420, 96), me);
        SideButton(1, new Rect(1192, 790, 420, 96), me);

        if (IsServer) {
            string why = Blocker();
            if (PostArt.Button(new Rect(636, 766, 400, 104), "START MATCH", 54, why == null, why == null)) BeginMatch();
            notice = why ?? "Everyone is set!";
        } else if (me >= 0) {
            if (PostArt.Button(new Rect(636, 766, 400, 104), members[me].ready ? "NOT READY" : "READY!", 54, members[me].ready)) ReadyServerRpc();
            notice = members[me].ready ? "Waiting for the host" : "Pick a side, then ready up";
        }
        PostArt.Sheet(new Rect(576, 884, 520, 42), PostArt.Paper, Color.clear);
        PostArt.Text(new Rect(576, 884, 520, 42), notice, 22, PostArt.Ink);
    }
    void SideButton(int team, Rect r, int me) {
        if (me < 0) return;
        bool mine = members[me].team == team, full = CountOn(team) >= teamSize.Value;
        string side = team == 0 ? "POSTMEN" : "THIEVES";
        if (PostArt.Button(r, mine ? "YOU: " + side : full ? side + " FULL" : "JOIN " + side, 40, mine, mine || !full) && !mine) {
            PlayerPrefs.SetInt("Postopia.Thief", team); SideServerRpc(team);
        }
    }
    void NamePlates(int team, int me) {
        Color colour = team == 0 ? PostArt.Blue : PostArt.Pink;
        var people = Crew(team);
        for (int i = 0; i < Mathf.Min(4, teamSize.Value); i++) {
            var spot = LobbyStage.Spots[team, i]; if (!spot) continue;
            var at = PostArt.ToCanvas(LobbyStage.View, spot.position);
            var r = new Rect(at.x - 88, at.y + 22 + i % 2 * 12, 176, 72);
            bool person = i < people.Length;
            PostArt.Sheet(r, PostArt.Paper, colour);
            if (person && me >= 0 && people[i].id == members[me].id) PostArt.Swipe(new Rect(r.x + 8, r.y + 8, r.width - 16, 32));
            string name = person ? people[i].name.ToString() : fillBots.Value ? "BOT" : "OPEN";
            string state = !person ? "" : people[i].id == NetworkManager.ServerClientId ? "HOST" : people[i].ready ? "READY" : "NOT READY";
            PostArt.Text(new Rect(r.x, r.y + 6, r.width, 36), name, name.Length > 9 ? 22 : 28, PostArt.Ink);
            PostArt.Text(new Rect(r.x, r.y + 42, r.width, 24), state, 20, colour);
        }
    }
    LobbyMember[] Crew(int team) {
        var list = new System.Collections.Generic.List<LobbyMember>();
        foreach (var m in members) if (m.team == team) list.Add(m);
        return list.ToArray();
    }
}
