using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
// Server-authoritative match rules.
public class Game : NetworkBehaviour {
    public static Game I;
    public float matchSeconds = 300;
    public const float Intro = 7;
    public NetworkVariable<int> postScore = new(), thiefScore = new(), target = new(1);
    public NetworkVariable<bool> smallMap = new(), running = new(), portalOn = new(), portalWarn = new();
    public NetworkVariable<double> endTime = new(), jamUntil = new();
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
        if (IsServer) { smallMap.Value = GameMode.SmallMap; target.Value = Arena.NextDelivery(); }
        portal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(portal.GetComponent<Collider>());
        portal.transform.localScale = new Vector3(3, .05f, 3);
        portal.GetComponent<Renderer>().material.color = Color.magenta;
    }
    public override void OnNetworkDespawn() { Arena.Apply(false); Destroy(portal); I = null; }
    public void StartMatch() {
        postScore.Value = thiefScore.Value = 0; jamUntil.Value = 0; target.Value = Arena.NextDelivery();
        endTime.Value = Now + matchSeconds + Intro; running.Value = true;
        foreach (var p in FindObjectsOfType<Player>()) { p.carrying.Value = false; p.leaking.Value = false; p.RespawnClientRpc(); }
    }
    void Update() {
        Arena.Apply(smallMap.Value);
        portal.SetActive(portalOn.Value); portal.transform.position = portalPos.Value;
        if (!IsServer || !running.Value) return;
        if (Now >= endTime.Value) { running.Value = false; portalOn.Value = false; return; }
        foreach (var p in FindObjectsOfType<Player>()) {
            var pos = p.transform.position;
            if (p.IsPostman) {
                if (!p.carrying.Value && Near(pos, "PostOffice", 4)) { p.carrying.Value = true; p.sips.Value = 0; }
                else if (p.carrying.Value && Near(pos, "Delivery_" + target.Value, 2.5f)) {
                    p.carrying.Value = false; p.credits.Value += 30; Explain(p, $"DELIVERED! +{3 - p.sips.Value} points. Get the next one at the Post Office."); postScore.Value += 3 - p.sips.Value; target.Value = Arena.NextDelivery();
                }
            } else if (p.carrying.Value && Near(pos, "Garage", 4)) { p.carrying.Value = false; thiefScore.Value += 2; p.credits.Value += 30; Explain(p, "Drink stashed in your Garage! +2 points."); }
            if (p.carrying.Value && p.shieldUntil.Value < Now)
                foreach (var h in GameObject.FindGameObjectsWithTag("Respawn")) // hunters
                    if (p.carrying.Value && Vector3.Distance(pos, h.transform.position) < 1.8f) { p.carrying.Value = false; Explain(p, "A hunter knocked your drink away!"); }
            if (!p.carrying.Value) p.leaking.Value = false;
        }
    }
    // tells the player why the drink left their hand
    void Explain(Player p, string why) { Debug.Log($"Player {p.OwnerClientId} at {p.transform.position}: {why}"); ExplainClientRpc(p.NetworkObjectId, why); }
    [ClientRpc] void ExplainClientRpc(ulong id, string why) {
        foreach (var p in FindObjectsOfType<Player>()) if (p.IsOwner && p.NetworkObjectId == id) p.Say(why);
    }
    static bool Near(Vector3 p, string mark, float r) => Vector3.Distance(p, Mark(mark)) < r;
}
