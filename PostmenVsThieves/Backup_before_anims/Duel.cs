using Unity.Netcode;
using UnityEngine;
// Stone, then tongue: a thief dizzies the carrier with a stone and lashes their package.
// The carrier punches the tongue (timing bar) before it reels the package in. All state lives on the victim.
public partial class Player {
    // ---------- tuning ----------
    const float TongueRange = 9, TongueAim = 30;   // metres, degrees
    const float ReelTime = 4.5f, ReelTap = .025f;  // seconds to steal; extra reel per E tap
    const int PunchesNeeded = 3;
    const float PunchZone = .15f, PunchSpeed = 1.3f;
    const float EscapeSafe = 15, ThiefHeadStart = 5, DizzyImmunity = 6;

    public NetworkVariable<long> tonguedBy = new(-1), licking = new(-1);
    public NetworkVariable<float> reel = new();
    public NetworkVariable<int> punches = new();
    public NetworkVariable<double> tongueStart = new(), safeUntilTime = new(); // safe: no stone, tongue or peck

    double noStunUntil, tongueReady, lastTap, lastPunch;   // server
    float punchLock, punchAnim, botNext; bool tongueView; LineRenderer tongue; Transform fist;

    public bool Safe => Game.I && safeUntilTime.Value > Game.I.Now;
    bool InTongueFight => tonguedBy.Value >= 0 || licking.Value >= 0;
    static Player ById(long id) {
        if (id < 0) return null;
        foreach (var p in FindObjectsOfType<Player>()) if ((long)p.NetworkObjectId == id) return p;
        return null;
    }
    float PunchMarker => Mathf.PingPong((float)(Game.I.Now - tongueStart.Value) * PunchSpeed, 1);

    // ---------- server ----------
    bool CanTongue(Player victim) => victim.carrying.Value && victim.Dizzy && !victim.Safe && !victim.Shielded && !loose.Value
        && !victim.struggle.Value && !victim.InTongueFight;

    void TryTongue(Vector3 dir) {
        var g = Game.I;
        if (IsPostman || carrying.Value || !g.running.Value || InTongueFight || struggle.Value) return;
        if (Dizzy) { TellClientRpc("You're too dizzy to use your tongue!"); return; }
        if (g.Now < tongueReady) { TellClientRpc("Your tongue is still sore..."); return; }
        Player victim = null; float best = TongueAim; string why = "No postman with a package in front of you.";
        foreach (var p in FindObjectsOfType<Player>()) {
            if (!p.IsPostman || !p.carrying.Value) continue;
            var to = World.Delta(transform.position, p.transform.position);
            float angle = Vector3.Angle(Vector3.ProjectOnPlane(dir, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up));
            if (angle >= best) continue;
            if (p.Safe) why = "They just escaped. Untouchable for now!";
            else if (!p.Dizzy) why = "Stun them with a stone first!";
            else if (to.magnitude > TongueRange) why = $"Too far for your tongue ({to.magnitude:0} m).";
            else if (CanTongue(p) && !Physics.Linecast(transform.position + Vector3.up * .5f, World.Near(transform.position, p.transform.position) + Vector3.up * .5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { victim = p; best = angle; }
        }
        if (!victim) { TellClientRpc(why); return; }
        StartTongue(g, victim);
    }
    void StartTongue(Game g, Player victim) {
        victim.tonguedBy.Value = (long)NetworkObjectId; licking.Value = (long)victim.NetworkObjectId;
        victim.reel.Value = 0; victim.punches.Value = 0; victim.tongueStart.Value = g.Now; victim.dizzyUntil.Value = 0;
    }
    // runs on the victim
    void TongueServerTick(Game g) {
        var thief = ById(tonguedBy.Value);
        if (!thief || !g.running.Value || !carrying.Value) { EndTongue(thief); return; }
        reel.Value = Mathf.Clamp01(reel.Value + Time.deltaTime / ReelTime);
        if (reel.Value >= 1) Stolen(g, thief);
        else if (punches.Value >= PunchesNeeded) Escaped(g, thief);
    }
    void EndTongue(Player thief) {
        tonguedBy.Value = -1;
        if (thief) thief.licking.Value = -1;
    }
    void Stolen(Game g, Player thief) {
        EndTongue(thief);
        thief.TakePackage(parcel.Value, false); carrying.Value = false; deliveryStreak.Value = 0;
        thief.safeUntilTime.Value = g.Now + ThiefHeadStart; thief.fastUntil.Value = g.Now + 3; thief.credits.Value += 15;
        dizzyUntil.Value = g.Now + 2; noStunUntil = g.Now + DizzyImmunity;
        TellClientRpc("SLURP! It's gone. Chase them and press E to PECK!");
        thief.TellClientRpc($"GOT IT! Run to your Garage. {ThiefHeadStart} s head start.");
    }
    void Escaped(Game g, Player thief) {
        EndTongue(thief);
        safeUntilTime.Value = g.Now + EscapeSafe; fastUntil.Value = g.Now + 4;
        thief.dizzyUntil.Value = g.Now + 3; thief.tongueReady = g.Now + EscapeSafe;
        TellClientRpc($"POW! Tongue smashed. You're untouchable for {EscapeSafe} s. RUN!");
        thief.TellClientRpc("OUCH! They punched your tongue and got away.");
    }
    [ServerRpc] void TongueServerRpc(Vector3 dir) => TryTongue(dir);
    [ServerRpc] void ReelServerRpc() => Tap();
    void Tap() {
        var victim = ById(licking.Value);
        if (!victim || Game.I.Now - lastTap < .2) return;
        lastTap = Game.I.Now; victim.reel.Value = Mathf.Clamp01(victim.reel.Value + ReelTap);
    }
    // the client judges its own timing, so lag never turns a good punch into a miss
    [ServerRpc] void PunchServerRpc(bool hit) => Punch(hit);
    void Punch(bool hit) {
        if (tonguedBy.Value < 0 || !hit || Game.I.Now - lastPunch < .35) return;
        lastPunch = Game.I.Now; punches.Value++;
    }
    public void ResetTheft() {
        tonguedBy.Value = licking.Value = -1; safeUntilTime.Value = 0; deliveryStreak.Value = 0;
        noStunUntil = tongueReady = passReady = lungeReady = 0;
        loose.Value = false; lungeStart.Value = stumbleUntil.Value = 0; lungeHit = true;
    }

    // ---------- bots ----------
    void BotTongue(Game g) {
        route.Clear();
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime);
        if (Time.time < botNext) return;
        if (licking.Value >= 0) { botNext = Time.time + .4f; Tap(); }
        else { botNext = Time.time + Random.Range(.7f, 1.1f); Punch(Random.value < .75f); }
    }

    // ---------- everyone sees the tongue ----------
    void TongueVisual() {
        var thief = ById(tonguedBy.Value);
        if (!thief) { if (tongue) tongue.enabled = false; return; }
        if (!tongue) {
            tongue = new GameObject("Tongue").AddComponent<LineRenderer>();
            tongue.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            tongue.positionCount = 12; tongue.numCapVertices = 6;
            tongue.startColor = new Color(.85f, .2f, .4f); tongue.endColor = new Color(1, .45f, .6f);
        }
        tongue.enabled = true;
        // in your own view the ends sit in front of your camera
        var a = thief.IsLocal && thief.cam ? thief.cam.transform.TransformPoint(0, -.22f, .35f) : thief.transform.position + Vector3.up * .55f;
        var b = IsLocal && cam ? cam.transform.TransformPoint(0, -.13f, .75f) : transform.position + transform.forward * .55f + Vector3.up * .25f;
        a = World.Near(World.Eye, a); b = World.Near(a, b); // both ends on the same side of an edge
        float shot = Mathf.Clamp01((float)(Game.I.Now - tongueStart.Value) / .18f);
        for (int i = 0; i < 12; i++) {
            float k = i / 11f * shot;
            tongue.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * .18f * reel.Value
                + Vector3.right * Mathf.Sin(Time.time * 25 + i) * .015f);
        }
        tongue.startWidth = IsLocal || thief.IsLocal ? .06f : .12f; tongue.endWidth = tongue.startWidth * 1.6f;
    }

    // ---------- owner ----------
    void TongueUpdate() {
        var victim = tonguedBy.Value >= 0 ? this : ById(licking.Value);
        var other = tonguedBy.Value >= 0 ? ById(tonguedBy.Value) : victim;
        tongueView = true; usePressed = false; laptopOut = false; laptopTime = 0; examine = 0;
        if (laptop) laptop.gameObject.SetActive(false);
        if (mapOpen) SetMap(false);
        sling.SetActive(false); if (heldItem) heldItem.SetActive(false);
        ShowParcel();
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime);
        if (other) {
            var to = World.Delta(transform.position, other.transform.position); to.y = 0;
            float ease = 1 - Mathf.Exp(-10 * Time.deltaTime);
            if (to != Vector3.zero) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), ease);
            pitch = Mathf.Lerp(pitch, 6, ease); cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
        }
        if (licking.Value >= 0) { if (Input.GetKeyDown(KeyCode.E)) ReelServerRpc(); return; }

        if (!fist) {
            fist = Fx.Block(PrimitiveType.Sphere, cam.transform, Vector3.zero, new Vector3(.12f, .1f, .13f), new Color(.95f, .95f, .9f), null).transform;
        }
        if (Time.time >= punchLock && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))) {
            bool hit = Mathf.Abs(PunchMarker - .5f) <= PunchZone;
            punchLock = Time.time + .45f; punchAnim = 1; lastGood = hit; flashUntil = Time.time + .4f;
            PunchServerRpc(hit);
        }
        punchAnim = Mathf.MoveTowards(punchAnim, 0, Time.deltaTime * 4);
        fist.gameObject.SetActive(true);
        fist.localPosition = Vector3.Lerp(new Vector3(.3f, -.25f, .45f), new Vector3(.01f, -.12f, .72f), punchAnim);
    }
    void EndTongueView() {
        if (!tongueView) return;
        tongueView = false;
        if (fist) fist.gameObject.SetActive(false);
        if (heldItem) heldItem.SetActive(true);
    }

    // ---------- UI ----------
    void TongueHud(float W, float H) {
        float mid = W / 2;
        Color gold = new(1, .82f, .2f), good = new(.25f, .9f, .5f), bad = new(1, .32f, .3f), panel = new(.06f, .04f, .11f, .92f);
        bool victimView = tonguedBy.Value >= 0;
        var victim = victimView ? this : ById(licking.Value);
        if (!victim) return;
        bool flash = victimView && Time.time < flashUntil;
        if (flash) { var edge = lastGood ? good : bad; edge.a = .7f; Box(new Rect(0, 0, W, H), edge, 0, 12); }
        Words(new Rect(mid - 450, 100, 900, 70), victimView ? "TONGUE ATTACK!" : "TONGUE GRAB!", 56, gold);
        Words(new Rect(mid - 450, 170, 900, 36), victimView ? "Punch the tongue before it takes your package" : "Tap E to reel it in faster", 26, Color.white);

        var panelRect = new Rect(mid - 420, H - 360, 840, 300);
        Box(panelRect, panel, 24);
        Words(new Rect(mid - 390, panelRect.y + 14, 780, 34), "PACKAGE SLIPPING", 22, bad);
        var reelBar = new Rect(mid - 380, panelRect.y + 54, 760, 22);
        Box(reelBar, new Color(1, 1, 1, .14f), 11);
        Box(new Rect(reelBar.x, reelBar.y, Mathf.Max(22, reelBar.width * victim.reel.Value), reelBar.height), bad, 11);

        if (victimView) {
            var bar = new Rect(mid - 380, panelRect.y + 112, 760, 56);
            Box(bar, new Color(1, 1, 1, .12f), 14);
            Box(new Rect(mid - bar.width * PunchZone, bar.y, bar.width * PunchZone * 2, bar.height), new Color(good.r, good.g, good.b, .75f), 10);
            Box(new Rect(bar.x + bar.width * PunchMarker - 8, bar.y - 10, 16, bar.height + 20), Time.time < punchLock ? Color.gray : Color.white, 8);
            Words(new Rect(mid - 390, bar.yMax + 14, 780, 36), "CLICK or SPACE when the marker is in the green", 24, Color.white);
        } else Words(new Rect(mid - 390, panelRect.y + 120, 780, 80), "E   E   E", 54, Time.time % .3f < .15f ? gold : Color.white);

        for (int i = 0; i < PunchesNeeded; i++) {
            var pip = new Rect(mid - 100 + i * 76, panelRect.yMax - 66, 48, 48);
            Box(pip, i < victim.punches.Value ? good : new Color(1, 1, 1, .14f), 24);
            Box(pip, Color.white, 24, 2);
        }
    }
}
