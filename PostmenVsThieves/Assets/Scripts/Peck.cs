using Unity.Netcode;
using UnityEngine;
// Getting the package back: the stork lunges with its beak, the thief jumps or side-steps.
// A hit pops the package into the air and ANYONE can grab it.
public partial class Player {
    // ---------- tuning ----------
    const float LungeWindup = .3f, LungeDash = .35f, LungeSpeed = 32, LungeCooldown = 2.5f;
    const float PeckRadius = 2.4f, PeckHeight = 1.4f;          // jumping over the beak dodges it
    const float PopFlight = .9f, PopDistance = 5, LooseLife = 10, DropperLock = 3, GrabRadius = 1.9f;

    public NetworkVariable<double> lungeStart = new(), looseTime = new(), stumbleUntil = new();
    public NetworkVariable<Vector3> lungeDir = new(), looseFrom = new(), looseTo = new();
    public NetworkVariable<bool> loose = new();                // I dropped a package and it is still lying around
    public NetworkVariable<int> looseParcel = new();

    bool lungeHit = true; double lungeReady;                   // server
    GameObject looseProp; LineRenderer looseBeam; int looseShown = -1;

    public float LungeAge => !Game.I || lungeStart.Value <= 0 ? 99 : (float)(Game.I.Now - lungeStart.Value);
    public bool Lunging => LungeAge < LungeWindup + LungeDash;
    bool Stumbling => Game.I && stumbleUntil.Value > Game.I.Now;

    // called by the mover (human or bot): the lunge takes over walking
    void LungeSteer(ref Vector3 dir, ref float v) {
        if (Stumbling) v *= .4f;
        float age = LungeAge;
        if (age < LungeWindup) v *= .3f;
        else if (age < LungeWindup + LungeDash) { dir = lungeDir.Value; v = LungeSpeed; }
    }

    [ServerRpc] void LungeServerRpc(Vector3 aim) => Lunge(aim);
    void Lunge(Vector3 aim) {
        var g = Game.I;
        if (IsPostman && !carrying.Value && g.running.Value && g.Now < lungeReady && !Lunging) TellClientRpc($"Peck ready in {System.Math.Ceiling(lungeReady - g.Now):0} s");
        if (!IsPostman || carrying.Value || !g.running.Value || Dizzy || Stumbling || InTongueFight || struggle.Value || g.Now < lungeReady) return;
        aim = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
        if (aim == Vector3.zero) return;
        lungeDir.Value = aim; lungeStart.Value = g.Now; lungeReady = g.Now + LungeCooldown; lungeHit = false;
        LungeClientRpc();
    }
    [ClientRpc] void LungeClientRpc() { Sound.At("lunge", transform.position); Fx.Ring(transform.position + Vector3.down * .7f, new Color(1, .8f, .2f), 3, .35f); }

    // every frame on the server, for every player
    void PeckServerTick(Game g) {
        if (loose.Value) LooseTick(g);
        if (lungeHit) return;
        float age = LungeAge;
        if (age < LungeWindup) return;
        if (TrySnip(g)) { lungeHit = true; return; }
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.IsPostman || !p.carrying.Value || p.Safe || p.InTongueFight || p.struggle.Value) continue;
            var to = p.transform.position - transform.position;
            if (Mathf.Abs(to.y) > PeckHeight) continue;
            to.y = 0;
            if (to.magnitude > PeckRadius) continue;
            lungeHit = true; p.Drop(g, lungeDir.Value);
            g.Note(3, this, $"{storyName} pecked the parcel right out of {p.storyName}'s hands", Stat.Save);
            TellClientRpc("PECK! It's loose. GRAB IT!");
            return;
        }
        if (age > LungeWindup + LungeDash + .2f) { // a little extra for slow connections
            lungeHit = true; stumbleUntil.Value = g.Now + .5f;
        }
    }
    // the thief loses the package: it flies off to one side
    void Drop(Game g, Vector3 hitDir) {
        var from = transform.position + Vector3.up;
        var side = Vector3.Cross(Vector3.up, hitDir) * (Random.value < .5f ? 1 : -1);
        var to = from;
        foreach (var d in new[] { side, -side, hitDir, -hitDir }) {
            var target = from + d * PopDistance;
            if (Physics.Linecast(from, target, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            to = target; break;
        }
        looseFrom.Value = from; looseTo.Value = Ground(to) + Vector3.up; // it hovers at chest height
        looseParcel.Value = parcel.Value; looseTime.Value = g.Now; loose.Value = true;
        carrying.Value = false; stumbleUntil.Value = g.Now + .8f;
        TellClientRpc("PECKED! Get it back!");
    }
    Vector3 LoosePos {
        get {
            float k = Mathf.Clamp01((float)(Game.I.Now - looseTime.Value) / PopFlight);
            return Vector3.Lerp(looseFrom.Value, looseTo.Value, k) + Vector3.up * Mathf.Sin(k * Mathf.PI); // a gentle drift out, not a fall
        }
    }
    void LooseTick(Game g) {
        float age = (float)(g.Now - looseTime.Value);
        if (!g.running.Value || age > LooseLife) {
            loose.Value = false;
            if (looseParcel.Value == (int)Parcel.Golden) g.PlaceGolden(looseTo.Value); // gold never disappears
            return;
        }
        if (age < .35f) return;
        var at = LoosePos;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.carrying.Value || p.Dizzy || p.InTongueFight || p.struggle.Value || (p == this && age < DropperLock)) continue;
            if (Vector3.Distance(p.transform.position, at) > GrabRadius) continue;
            bool air = age < PopFlight; // caught before it landed
            loose.Value = false;
            p.TakePackage(looseParcel.Value, air && p.IsPostman); p.Gesture(Act.Catch);
            p.safeUntilTime.Value = g.Now + 3;
            if (air) { g.Note(4, p, $"{p.storyName} caught a flying parcel out of mid-air", Stat.None); p.credits.Value += 10; p.TellClientRpc(p.IsPostman ? "AIR CATCH! +1 bonus on delivery." : "AIR CATCH! +10 credits."); }
            else p.TellClientRpc("GOT IT! Go!");
            return;
        }
    }
    // the nearest package lying around
    bool FindLoose(out Vector3 pos) {
        pos = default; float best = float.MaxValue;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (!p.loose.Value || !Zones.Same(transform.position, p.looseTo.Value)) continue;
            float d = Vector3.Distance(transform.position, p.looseTo.Value);
            if (d < best) { best = d; pos = p.looseTo.Value; }
        }
        return best < float.MaxValue;
    }
    void LooseVisual() {
        if (!loose.Value) {
            if (looseProp) Destroy(looseProp);
            if (looseBeam) Destroy(looseBeam.gameObject);
            looseShown = -1; return;
        }
        if (!looseProp || looseShown != looseParcel.Value) {
            if (looseProp) Destroy(looseProp);
            looseShown = looseParcel.Value;
            looseProp = Pv.Package(null, LoosePos, 1.2f, looseShown); // the whole box, whatever is inside
        }
        if (!looseBeam) {
            looseBeam = new GameObject("LooseBeam").AddComponent<LineRenderer>();
            looseBeam.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            looseBeam.positionCount = 2; looseBeam.startWidth = .5f; looseBeam.endWidth = .1f;
            looseBeam.startColor = new Color(.6f, 1, .1f, .8f); looseBeam.endColor = new Color(.6f, 1, .1f, 0);
        }
        var at = LoosePos;
        at += Vector3.up * (Mathf.Sin(Time.time * 3) * .2f - .2f); // bobs and turns like the golden parcel
        looseProp.transform.position = at; looseProp.transform.rotation = Quaternion.Euler(0, Time.time * 60, 0);
        looseBeam.SetPosition(0, at); looseBeam.SetPosition(1, at + Vector3.up * 9);
    }
    // is a stork about to hit me?
    bool Incoming() {
        if (IsPostman || !carrying.Value) return false;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (!p.IsPostman || !p.Lunging) continue;
            var to = transform.position - p.transform.position; to.y = 0;
            if (to.magnitude < 14 && Vector3.Angle(p.lungeDir.Value, to) < 30) return true;
        }
        return false;
    }
}
