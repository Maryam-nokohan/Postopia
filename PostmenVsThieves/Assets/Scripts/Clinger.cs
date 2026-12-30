using UnityEngine;
// The monster of The Sink. It dives between six dens in the gap between the roofs, locks on to where somebody stands
// ("DODGE!"), then lashes that spot with its tongue. Keep moving and it misses. Behaviour from Postopia "The Sink V2".
public class Clinger : MonoBehaviour {
    // ---------- tuning ----------
    const float Reach = 13, Warning = 1.25f, Lash = .72f, Cooldown = 2.2f, Dive = .85f, HitAt = .25f, HitRadius = 1.45f;
    const int Watch = 0, Down = 1, Up = 2, Windup = 3, Strike = 4;

    public Transform head; public Material paint;
    Vector3 anchor, home; LineRenderer tongue, ring; bool struck; double struckFor;
    static readonly Vector3 Mouth = new Vector3(-.46f, 0, -1).normalized;

    LineRenderer Line(string title, int count, float width, Color c) {
        var l = new GameObject(title).AddComponent<LineRenderer>(); l.transform.SetParent(transform, false);
        l.sharedMaterial = new Material(Shader.Find("Sprites/Default")); l.positionCount = count; l.widthMultiplier = width;
        l.startColor = l.endColor = c; l.numCapVertices = 6; l.enabled = false;
        return l;
    }
    void Start() {
        anchor = transform.position; home = head.localPosition;
        tongue = Line("Lash", 17, .23f, new Color(1, .13f, .23f)); tongue.widthCurve = AnimationCurve.Linear(0, 1.6f, 1, .55f);
        ring = Line("StrikeZone", 48, .1f, new Color(1, .22f, .08f)); ring.loop = true;
    }
    Vector3 Spot(int den) => anchor + new Vector3(0, den / 2 % 2, 13 * (den / 2) - den % 2);
    static Quaternion Facing(int den) => Quaternion.Euler(0, den % 2 * 180, 0);
    static Vector3 Chest(Player p) => p.transform.position + Vector3.up * .4f;
    static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, ~(1 << 2), QueryTriggerInteraction.Ignore);
    static bool Prey(Player p) => p.IsSpawned && Zones.Sink(p.transform.position) && p.transform.position.y > TheSink.Fallen;

    Player Nearest(Vector3 from) {
        Player best = null; float near = float.MaxValue;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (!Prey(p)) continue;
            float d = Vector3.Distance(from, p.transform.position);
            if (d < near) { near = d; best = p; }
        }
        return best;
    }

    // ---------- server ----------
    void Think(Game g) {
        var s = g.clinger.Value; float t = (float)(g.Now - s.since);
        void Set(int phase) { s.phase = phase; s.since = g.Now; g.clinger.Value = s; }
        if (s.phase == Down) { if (t >= Dive) { s.den = s.next; Set(Up); } return; }
        if (s.phase == Up) { if (t >= Dive) Set(Watch); return; }
        if (s.phase == Windup) { if (t >= Warning) Set(Strike); return; }
        if (s.phase == Strike) {
            if (t >= HitAt && struckFor != s.since) {
                struckFor = s.since;
                foreach (var p in FindObjectsOfType<Player>()) {
                    if (!Prey(p) || p.Shielded || p.Safe || Vector3.Distance(Chest(p), s.aim) >= HitRadius) continue;
                    var away = Vector3.ProjectOnPlane(Chest(p) - Spot(s.den), Vector3.up).normalized;
                    p.LashedClientRpc(away);
                }
            }
            if (t >= Lash) Set(Watch);
            return;
        }
        if (!g.running.Value) return;
        var prey = Nearest(Spot(s.den));
        if (!prey) return;
        var at = Chest(prey);
        int want = BestDen(at, s.den);
        if (want != s.den && t > 1.45f) { s.next = want; Set(Down); return; }
        var skull = Spot(s.den) + Facing(s.den) * home;
        if (t < Cooldown || Vector3.Distance(at, skull) > Reach || Vector3.Angle(Facing(s.den) * Mouth, at - skull) > 105 || Blocked(skull, at)) return;
        s.aim = at; Set(Windup);
    }
    int BestDen(Vector3 p, int now) {
        int best = now; float value = float.MaxValue;
        for (int i = 0; i < 6; i++) {
            var v = p - Spot(i); float cost = v.magnitude + (i == now ? 0 : 1.6f);
            if (Vector3.Dot(v, Facing(i) * Vector3.back) < 0) cost += 10;
            if (cost < value) { value = cost; best = i; }
        }
        return best;
    }

    // ---------- everyone ----------
    void LateUpdate() {
        var g = Game.I;
        if (!g || !g.IsSpawned) { ring.enabled = tongue.enabled = false; return; }
        if (g.IsServer) Think(g);
        var s = g.clinger.Value; float t = (float)(g.Now - s.since), dt = Time.deltaTime;
        float sunk = s.phase == Down ? Mathf.SmoothStep(0, 1, t / Dive) : s.phase == Up ? 1 - Mathf.SmoothStep(0, 1, t / Dive) : 0;
        transform.SetPositionAndRotation(Spot(s.den) + Vector3.down * 18 * sunk, Facing(s.den));

        var prey = Nearest(transform.position);
        var look = s.phase >= Windup ? s.aim : prey ? Chest(prey) : transform.TransformPoint(home) + transform.rotation * Mouth * 5;
        var steer = Quaternion.FromToRotation(transform.rotation * Mouth, (look - transform.TransformPoint(home)).normalized) * transform.rotation;
        head.rotation = Quaternion.Slerp(head.rotation, Quaternion.RotateTowards(transform.rotation, steer, 90), 1 - Mathf.Exp(-dt * 7));
        var mouth = head.rotation * Mouth;
        head.localPosition = home + Vector3.up * (.065f * Mathf.Sin(Time.time * 2.9f)); head.localScale = Vector3.one;

        ring.enabled = s.phase == Windup || (s.phase == Strike && t < HitAt); tongue.enabled = s.phase == Strike;
        if (ring.enabled) {
            float k = s.phase == Windup ? Mathf.Clamp01(t / Warning) : 1;
            head.position -= mouth * (.24f * k); head.localScale = Vector3.one * (1 + .1f * k);
            var centre = Physics.Raycast(s.aim, Vector3.down, out var floor, 5, ~(1 << 2), QueryTriggerInteraction.Ignore) ? floor.point + Vector3.up * .12f : s.aim + Vector3.down * 1.3f;
            for (int i = 0; i < 48; i++) ring.SetPosition(i, centre + Quaternion.Euler(0, i * 7.5f, 0) * Vector3.forward * HitRadius);
            ring.widthMultiplier = .12f + .06f * Mathf.Sin(t * 23);
        }
        if (tongue.enabled) {
            float reach = Mathf.Clamp01(t / HitAt) * (1 - Mathf.Clamp01((t - .32f) / .39f));
            head.position += mouth * (.49f * reach);
            Vector3 from = head.position + mouth * 1.05f, tip = Vector3.Lerp(from, s.aim, reach);
            for (int i = 0; i < 17; i++) { float f = i / 16f; tongue.SetPosition(i, Vector3.Lerp(from, tip, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * reach * .38f)); }
            if (!struck) Sound.At("tongue_attach", s.aim);
        }
        struck = tongue.enabled;
    }
    // true while the ring is on the ground around you
    public static bool Aiming(Player p) {
        var g = Game.I; if (!g || g.clinger.Value.phase != Windup || !Prey(p)) return false;
        return Vector3.Distance(Chest(p), g.clinger.Value.aim) < HitRadius + .3f;
    }
}
