using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
// Server-authoritative match rules.
public partial class Game : NetworkBehaviour {
    public static Game I;
    public float matchSeconds = 300;
    public const float RushSeconds = 60; // last minute: every score counts double
    public bool Rush => running.Value && endTime.Value - Now <= RushSeconds;
    public const float Intro = 7;
    public NetworkVariable<int> postScore = new(), thiefScore = new(), target = new(1);
    public NetworkVariable<bool> smallMap = new(), running = new(), portalOn = new(), portalWarn = new();
    public NetworkVariable<double> endTime = new(), jamUntil = new(), phoneReady = new();
    public NetworkVariable<int> deliveries = new(); // this match: unlocks the thieves' phone
    public NetworkVariable<Vector3> portalPos = new();
    GameObject portal;
    public double Now => NetworkManager.ServerTime.Time;
    // GameObject.Find searches all 17,000 city objects, so look each mark up only once
    static readonly Dictionary<string, Transform> marks = new();
    public static Vector3 Mark(string n) {
        if (!marks.TryGetValue(n, out var t) || !t) marks[n] = t = GameObject.Find(n).transform;
        return t.position;
    }
    public override void OnNetworkSpawn() {
        I = this;
        Shop.Build();
        if (IsServer) { smallMap.Value = !GameMode.Tutorial && GameMode.SmallMap; target.Value = Arena.NextDelivery(); }
        portal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(portal.GetComponent<Collider>());
        portal.transform.localScale = new Vector3(3, .05f, 3);
        portal.GetComponent<Renderer>().material.color = Color.magenta;
        LobbySpawn();
    }
    public override void OnNetworkDespawn() { if (goldenProp) Destroy(goldenProp); if (goldenBeam) Destroy(goldenBeam.gameObject); LobbyDespawn(); Arena.Apply(false); Destroy(portal); I = null; }
    public void StartMatch() {
        postScore.Value = thiefScore.Value = 0; jamUntil.Value = 0; phoneReady.Value = 0; deliveries.Value = 0; target.Value = Arena.NextDelivery();
        endTime.Value = Now + matchSeconds + Intro; running.Value = true;
        StartStory();
        foreach (var p in FindObjectsOfType<Player>()) { p.carrying.Value = false; p.leaking.Value = false; p.ResetTheft(); p.RespawnClientRpc(); }
    }
    void Update() {
        if (GameMode.Tutorial && IsServer && inLobby.Value && members.Count > 0) { matchSeconds = 3600; BeginMatch(); }
        Arena.Apply(smallMap.Value);
        portal.SetActive(portalOn.Value); portal.transform.position = portalPos.Value;
        GoldenVisual();
        if (!IsServer || !running.Value) return;
        if (Now >= endTime.Value) { SendStory(); running.Value = false; portalOn.Value = false; goldenOut.Value = false; return; }
        GoldenTick();
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.InSnatch) continue; // no scoring in the middle of a tug-of-war
            var pos = p.transform.position;
            if (p.IsPostman) {
                if (!p.carrying.Value && Near(pos, "PostOffice", 4)) p.PickUp();
                else if (p.carrying.Value && Near(pos, "Delivery_" + target.Value, 2.5f)) {
                    int what = p.parcel.Value, bonus = Mathf.Min(p.streak.Value, 1) + (p.relayed.Value ? 1 : 0);
                    int points = (Mathf.Max(1, Player.DeliveryPoints(what) - (what == (int)Parcel.Chips || what == (int)Parcel.Golden ? 0 : p.sips.Value)) + bonus) * (Rush ? 2 : 1);
                    p.carrying.Value = false; p.streak.Value++; deliveries.Value++; p.credits.Value += Player.DeliveryCredits(what);
                    Explain(p, $"DELIVERED! +{points} points{(bonus > 0 ? " with bonus" : "")}. Streak x{p.streak.Value}");
                    Note(what == (int)Parcel.Golden ? 6 : 1, p, $"{p.storyName} delivered the {Player.ParcelName(what)} for {points}", Stat.None);
                    postScore.Value += points; target.Value = Arena.NextDelivery();
                }
            } else if (p.carrying.Value && Near(pos, "Garage", 4)) { int points = Player.StashPoints(p.parcel.Value) * (Rush ? 2 : 1); Note(p.parcel.Value == (int)Parcel.Golden ? 6 : 1, p, $"{p.storyName} stashed the {Player.ParcelName(p.parcel.Value)} for {points}", Stat.None); p.carrying.Value = false; thiefScore.Value += points; p.credits.Value += 30; Explain(p, $"Stashed in your Garage! +{points} points."); }
            if (p.carrying.Value && p.shieldUntil.Value < Now)
                foreach (var h in GameObject.FindGameObjectsWithTag("Respawn")) // hunters
                    if (p.carrying.Value && Vector3.Distance(pos, h.transform.position) < 1.8f) { p.carrying.Value = false; p.streak.Value = 0; Explain(p, "A hunter knocked your drink away!"); }
            if (!p.carrying.Value) p.leaking.Value = false;
        }
    }
    // tells the player why the drink left their hand
    void Explain(Player p, string why) { Debug.Log($"Player {p.OwnerClientId} at {p.transform.position}: {why}"); ExplainClientRpc(p.NetworkObjectId, why); }
    [ClientRpc] void ExplainClientRpc(ulong id, string why) {
        foreach (var p in FindObjectsOfType<Player>()) if (p.IsLocal && p.NetworkObjectId == id) p.Say(why);
    }
    static bool Near(Vector3 p, string mark, float r) => Vector3.Distance(p, Mark(mark)) < r;
}
