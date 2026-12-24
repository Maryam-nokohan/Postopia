using Unity.Netcode;
using UnityEngine;
// Server-authoritative match rules.
public class Game : NetworkBehaviour {
    public static Game I;
    public float matchSeconds = 300;
    public const float Intro = 7;
    public NetworkVariable<int> postScore = new(), thiefScore = new(), target = new(1);
    public NetworkVariable<bool> running = new(), portalOn = new();
    public NetworkVariable<double> endTime = new(), jamUntil = new();
    public NetworkVariable<Vector3> portalPos = new();
    float portalTimer = 5; GameObject portal;
    public double Now => NetworkManager.ServerTime.Time;
    public static Vector3 Mark(string n) => GameObject.Find(n).transform.position;
    public override void OnNetworkSpawn() {
        I = this;
        portal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(portal.GetComponent<Collider>());
        portal.transform.localScale = new Vector3(3, .05f, 3);
        portal.GetComponent<Renderer>().material.color = Color.magenta;
    }
    public override void OnNetworkDespawn() { Destroy(portal); I = null; }
    public void StartMatch() {
        postScore.Value = thiefScore.Value = 0; jamUntil.Value = 0;
        endTime.Value = Now + matchSeconds + Intro; running.Value = true;
        foreach (var p in FindObjectsOfType<Player>()) { p.carrying.Value = false; p.leaking.Value = false; p.RespawnClientRpc(); }
    }
    void Update() {
        portal.SetActive(portalOn.Value); portal.transform.position = portalPos.Value;
        if (!IsServer || !running.Value) return;
        if (Now >= endTime.Value) { running.Value = false; portalOn.Value = false; return; }
        portalTimer -= Time.deltaTime;
        if (portalTimer <= 0) {
            portalOn.Value = !portalOn.Value;
            portalTimer = portalOn.Value ? 8 : Random.Range(5, 15);
            if (portalOn.Value) {
                var all = FindObjectsOfType<Player>(); var v = all[Random.Range(0, all.Length)].transform;
                // half of the time it opens just ahead of a random player on the street
                bool underFeet = Random.value < .5f && v.position.y > 0 && v.position.y < 2;
                portalPos.Value = underFeet ? v.position + v.forward * 2.5f + Vector3.down : Mark("PortalSpot_" + Random.Range(0, 5));
            }
        }
        foreach (var p in FindObjectsOfType<Player>()) {
            var pos = p.transform.position;
            if (p.IsPostman) {
                if (!p.carrying.Value && Near(pos, "PostOffice", 4)) { p.carrying.Value = true; p.sips.Value = 0; }
                else if (p.carrying.Value && Near(pos, "Delivery_" + target.Value, 2.5f)) {
                    p.carrying.Value = false; postScore.Value += 3 - p.sips.Value; target.Value = Random.Range(0, 8);
                }
            } else if (p.carrying.Value && Near(pos, "Garage", 4)) { p.carrying.Value = false; thiefScore.Value += 2; }
            if (p.carrying.Value && p.shieldUntil.Value < Now)
                foreach (var h in GameObject.FindGameObjectsWithTag("Respawn")) // hunters
                    if (Vector3.Distance(pos, h.transform.position) < 1.8f) p.carrying.Value = false;
            if (!p.carrying.Value) p.leaking.Value = false;
        }
    }
    static bool Near(Vector3 p, string mark, float r) => Vector3.Distance(p, Mark(mark)) < r;
}
