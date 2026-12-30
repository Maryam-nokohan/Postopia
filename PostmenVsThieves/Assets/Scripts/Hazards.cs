using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
// Dizzy stars and downtown cowboys. The server decides; every player draws.
public partial class Player {
    public NetworkVariable<bool> posse = new();
    public NetworkVariable<Vector3> cow0 = new(), cow1 = new(), cow2 = new();
    public NetworkVariable<int> cowStunned = new();
    const float DowntownEdge = -232, CowboySpeed = 10;
    readonly double[] stunUntil = new double[3]; double safeUntil, warnUntil;
    Transform[] cowboys; Transform stars; static Camera localCam;
    NetworkVariable<Vector3> Cow(int i) => i == 0 ? cow0 : i == 1 ? cow1 : cow2;

    static bool Blocked(Vector3 from, Vector3 dir) => Physics.SphereCast(from, .35f, dir, out var h, 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !h.collider.GetComponentInParent<Player>();
    static Vector3 Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 2, Vector3.down, out var h, 6, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point : p;

    // the direction nearest to "dir" where a cowboy fits without going into a wall or an object
    static Vector3 OpenSide(Vector3 from, Vector3 dir, float reach) {
        foreach (float turn in new[] { 0f, 30, -30, 60, -60, 90, -90, 135, -135, 180 }) {
            var d = Quaternion.Euler(0, turn, 0) * dir;
            if (!Physics.SphereCast(from + Vector3.down * .3f, .35f, d, out _, reach, ~(1 << 2), QueryTriggerInteraction.Ignore)) return d;
        }
        return dir;
    }

    void ServerTick(Game g) {
        GadgetServerTick(g);
        GumTick(g);
        PeckServerTick(g);
        // a tug-of-war freezes everything else, for the stork and for the thief
        if (snatching.Value >= 0) { SnatchServerTick(g); return; }
        if (snatchedBy.Value >= 0) {
            var stork = ById(snatchedBy.Value);
            if (!stork || stork.snatching.Value != (long)NetworkObjectId) snatchedBy.Value = -1;
            return;
        }
        // cowboys wait until a tongue fight is over
        if (tonguedBy.Value >= 0) { TongueServerTick(g); return; }
        if (licking.Value >= 0) {
            var victim = ById(licking.Value);
            if (!victim || victim.tonguedBy.Value != (long)NetworkObjectId) licking.Value = -1;
            return;
        }
        bool hunted = g.running.Value && carrying.Value && (struggle.Value || transform.position.z < DowntownEdge) && transform.position.y > -5;
        if (!hunted) { CancelStruggle(); posse.Value = false; if (!g.running.Value) { warnUntil = 0; dizzyUntil.Value = stickyUntil.Value = fastUntil.Value = 0; item.Value = 0; } return; }
        if (struggle.Value) { StruggleServerTick(g); return; }
        if (!posse.Value) {
            if (g.Now < warnUntil) return;
            posse.Value = true; safeUntil = g.Now + 2;
            for (int i = 0; i < 3; i++) {
                stunUntil[i] = 0;
                var at = transform.position;
                for (int tries = 0; tries < 12; tries++) { // somewhere open, about 18 m away
                    var d = Quaternion.Euler(0, i * 120 + tries * 30, 0) * Vector3.forward;
                    var c = Ground(transform.position + d * 18);
                    if (!Physics.CheckSphere(c + Vector3.up, .5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { at = c; break; }
                    at = Ground(transform.position + d * 6);
                }
                Cow(i).Value = at;
            }
            TellClientRpc("AMBUSH! Cowboys want your package. Run!");
        }
        // vending machines are safe spots: cowboys can't take the drink there, or for 3 s after you leave
        foreach (var shop in FindObjectsOfType<VendingMachine>())
            if (Vector3.Distance(transform.position, shop.transform.position) < 6) safeUntil = g.Now + 3;
        int mask = 0;
        for (int i = 0; i < 3; i++) {
            var p = Cow(i).Value;
            if (g.Now < stunUntil[i]) { mask |= 1 << i; continue; }
            var to = transform.position - p; to.y = 0;
            // caught: no instant theft any more, you get to fight for it
            if (to.magnitude < 1.3f && Mathf.Abs(transform.position.y - p.y - 1) < 1.5f && g.Now > safeUntil && !Shielded) {
                StartStruggle(g, i); cowStunned.Value = mask; return;
            }
            float v = CowboySpeed;
            foreach (var blob in gum) if (Vector3.Distance(p, blob.at) < 1.2f) v *= .25f;
            foreach (float turn in new[] { 0f, 40, -40, 80, -80, 130, -130 }) {
                var d = Quaternion.Euler(0, turn, 0) * to.normalized;
                if (Blocked(p + Vector3.up, d)) continue;
                p = Ground(p + d * v * Time.deltaTime); break;
            }
            Cow(i).Value = p;
        }
        cowStunned.Value = mask;
    }
    void StunCowboys(Vector3 from, Vector3 aim) {
        for (int i = 0; i < 3; i++) {
            var to = Cow(i).Value - from; to.y = 0;
            if (posse.Value && to.magnitude < 9 && Vector3.Angle(aim, to) < 55) stunUntil[i] = Game.I.Now + 5;
        }
    }
    void Posse() {
        if (cowboys == null) {
            cowboys = new Transform[3];
            for (int i = 0; i < 3; i++) cowboys[i] = Fx.Cowboy();
        }
        for (int i = 0; i < 3; i++) {
            var c = cowboys[i];
            if (!c.gameObject.activeSelf && posse.Value) c.position = Cow(i).Value;
            c.gameObject.SetActive(posse.Value);
            if (!posse.Value) continue;
            var look = transform.position - c.position; look.y = 0;
            bool stunned = (cowStunned.Value & (1 << i)) != 0;
            var was = c.position;
            c.position = Vector3.Lerp(c.position, Cow(i).Value, 12 * Time.deltaTime);
            if (struggle.Value && i == thiefIndex.Value && look != Vector3.zero) { // leans back and yanks
                var anim = c.GetComponent<ThiefAnim>();
                if (anim && anim.CanStruggle) {
                    // placed from where you are on this screen, so he keeps up when you strafe or jump
                    var away = Cow(i).Value - transform.position; away.y = 0;
                    if (away.sqrMagnitude < .01f) away = -look;
                    float reach = IsLocal ? CowboyReach : 1.1f; // onlookers see him closer, so both pairs of hands meet the box
                    var spot = transform.position + OpenSide(transform.position, away.normalized, reach) * reach;
                    float height = Mathf.Max(0, transform.position.y - 1 - Ground(transform.position).y - .12f);
                    var next = Vector3.Lerp(was, spot, 1 - Mathf.Exp(-25 * Time.deltaTime));
                    next.y = Ground(spot).y + height;
                    c.position = next;
                    var face = transform.position - next; face.y = 0;
                    if (face != Vector3.zero) c.rotation = Quaternion.LookRotation(face);
                    anim.Struggle(height);
                }
                else c.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(-10 + Mathf.Sin(Time.time * 14) * 7, 0, Mathf.Sin(Time.time * 9) * 5);
                continue;
            }
            if (look != Vector3.zero) c.rotation = stunned ? Quaternion.Euler(0, Time.time * 400, 0) : Quaternion.LookRotation(look) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 10 + i) * 6);
        }
    }
    void Stars() {
        if (!stars) {
            stars = new GameObject("DizzyStars").transform; stars.SetParent(transform, false);
            for (int i = 0; i < 5; i++) Fx.Star(stars);
        }
        stars.gameObject.SetActive(Dizzy && !IsLocal); // your own are shown on the HUD, not across your view
        if (!Dizzy || IsLocal) return;
        // lower and further out for yourself, so the stars pass through your view
        stars.localPosition = Vector3.up * (IsLocal ? .9f : 1.3f);
        for (int i = 0; i < 5; i++) {
            float a = Time.time * 4 + i * Mathf.PI * .4f;
            var s = stars.GetChild(i);
            s.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a * 2) * .12f, Mathf.Sin(a)) * (IsLocal ? .9f : .6f);
            s.rotation = Quaternion.LookRotation(localCam ? s.position - localCam.transform.position : Vector3.forward) * Quaternion.Euler(0, 0, Time.time * 200);
        }
    }
    void OnDisableHazards() { if (cowboys != null) foreach (var c in cowboys) if (c) Destroy(c.gameObject); }
}
