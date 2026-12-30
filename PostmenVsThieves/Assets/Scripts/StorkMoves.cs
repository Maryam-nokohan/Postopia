using System.Collections;
using Unity.Netcode;
using UnityEngine;
// The stork's answers to the frog: Wing Flap (right click), Beak Snip (peck a tongue), Neck Snatch (R).
public partial class Player {
    // ---------- tuning ----------
    const float StoneSpeed = 24, StoneMinFlight = .55f, StoneMaxFlight = 1;  // slow enough to react to
    const float FlapWindow = .6f, FlapMissCooldown = 5, FlapHitCooldown = 1.2f, DeflectDizzy = 3, LagGraceStone = .12f;
    const float SnipReach = 2.2f;
    const float SnatchRange = 4, SnatchStand = 1.2f, SnatchAim = 45, SnatchTime = 3, SnatchReady = 1.2f, StorkPull = .11f, FrogPull = .08f, SnatchTapGap = .11f, SnatchCooldown = 5, SnatchBreak = 12;

    public NetworkVariable<double> flapReadyAt = new(), tugEnd = new();
    public NetworkVariable<long> snatching = new(-1), snatchedBy = new(-1); // set on the stork / on the thief
    public NetworkVariable<float> tugBar = new();                               // on the stork: 1 = stork wins

    double flapAt = -9, snatchReady, lastTug;      // server
    float stoneLandsAt, botTugAt, botSnatchAt; 
    bool flapPressed, snatchPressed;
    bool tugWon; float tugResultUntil, tapFlash; // owner: what the tug-of-war screen shows

    public bool InSnatch => snatching.Value >= 0 || snatchedBy.Value >= 0;
    public bool NeckOut => snatching.Value >= 0;
    public bool Busy => InTongueFight || struggle.Value;

    // ---------- wing flap ----------
    [ServerRpc] void FlapServerRpc() => TryFlap();
    void TryFlap() {
        var g = Game.I;
        if (!IsPostman || !g.running.Value || Dizzy || Busy || g.Now < flapReadyAt.Value) return;
        flapAt = g.Now; flapReadyAt.Value = g.Now + FlapMissCooldown; // shortened if it hits a stone
        Gesture(Act.Flap); FlapClientRpc();
    }
    [ClientRpc] void FlapClientRpc() {
        Sfx.Flap(transform.position);
    }
    [ClientRpc] void StoneComingClientRpc(float flight) { if (IsLocal) stoneLandsAt = Time.time + flight; }

    // server, runs on the thrower: the stone arrives a moment after it leaves
    IEnumerator StoneLands(Player hit, float flight) {
        var g = Game.I;
        yield return new WaitForSeconds(flight);
        double impact = g ? g.Now : 0;
        yield return new WaitForSeconds(LagGraceStone); // a late key press from a slow connection still counts
        if (!g || !g.running.Value || !hit || hit.InTongueFight || hit.Shielded) yield break;
        if (hit.IsBot && Random.value < .3f) hit.TryFlap();
        if (hit.flapAt >= impact - FlapWindow) { Deflect(g, hit); yield break; }
        if (hit.Safe) { TellClientRpc("They just escaped. Stones bounce off for now!"); yield break; }
        if (g.Now < hit.noStunUntil) { TellClientRpc("Too soon! They're shaking off the last one."); yield break; }
        hit.dizzyUntil.Value = g.Now + 4; hit.noStunUntil = g.Now + 4 + DizzyImmunity;
        hit.BonkClientRpc(); hit.TellClientRpc("BONK! You're dizzy!");
        TellClientRpc(hit.carrying.Value ? "Direct hit! Get close and press E!" : "Direct hit!");
    }
    void Deflect(Game g, Player stork) {
        stork.flapReadyAt.Value = g.Now + FlapHitCooldown;
        stork.TellClientRpc("WING FLAP! Stone sent back!"); TellClientRpc("Your own stone is coming back!");
        ReturnedStoneClientRpc(stork.transform.position + Vector3.up * .8f, transform.position + Vector3.up * .8f, .4f);
        StartCoroutine(Boomerang(g, stork));
    }
    IEnumerator Boomerang(Game g, Player stork) {
        yield return new WaitForSeconds(.4f);
        if (!g || !g.running.Value || Safe || Shielded || InTongueFight) yield break;
        dizzyUntil.Value = g.Now + DeflectDizzy; BonkClientRpc();
        if (stork) g.Note(3, stork, $"{stork.storyName} batted a stone back into {storyName}'s face", Stat.Save);
        g.Note(0, this, null, Stat.Bonked);
    }
    [ClientRpc] void ReturnedStoneClientRpc(Vector3 a, Vector3 b, float seconds) => Fx.Stone(a, b, seconds);
    [ClientRpc] void BonkClientRpc() { Sfx.Bonk(transform.position); Fx.Burst(transform.position + Vector3.up, new Color(1, .85f, .2f), 14); }

    // ---------- beak snip: called while a stork is lunging ----------
    bool TrySnip(Game g) {
        foreach (var victim in FindObjectsOfType<Player>()) {
            if (victim == this || !victim.IsPostman || victim.tonguedBy.Value < 0) continue;
            var thief = ById(victim.tonguedBy.Value);
            if (!thief) continue;
            // distance from my beak to the nearest point of the tongue
            Vector3 a = thief.transform.position, ab = victim.transform.position - a;
            float k = Mathf.Clamp01(Vector3.Dot(transform.position - a, ab) / Mathf.Max(.01f, ab.sqrMagnitude));
            var gap = transform.position - (a + ab * k);
            if (Mathf.Abs(gap.y) > 2) continue;
            gap.y = 0;
            if (gap.magnitude > SnipReach) continue;
            victim.EndTongue(thief);
            thief.dizzyUntil.Value = g.Now + 2; thief.tongueReady = g.Now + 6;
            victim.safeUntilTime.Value = g.Now + 3;
            SnipClientRpc(a + ab * k + Vector3.up * .4f);
            victim.TellClientRpc($"{storyName} SNIPPED the tongue! Run!"); thief.TellClientRpc("SNIP! A beak cut your tongue.");
            TellClientRpc("SNIP! You saved the parcel.");
            g.Note(5, this, $"{storyName} snipped {thief.storyName}'s tongue and saved {victim.storyName}", Stat.Save);
            return true;
        }
        return false;
    }
    [ClientRpc] void SnipClientRpc(Vector3 at) { Sfx.Snip(at); Fx.Burst(at, new Color(1, .35f, .6f), 40); Fx.Ring(at, new Color(1, .82f, .2f), 4, .4f); }

    // ---------- neck snatch ----------
    bool CanSnatch(Player t) => !t.IsPostman && t.carrying.Value && !t.Safe && !t.Busy;
    bool SnatchInReach(Player t, Vector3 aim) {
        var to = t.transform.position - transform.position;
        if (Mathf.Abs(to.y) > 3) return false;
        to.y = 0;
        return to.magnitude <= SnatchRange && Vector3.Angle(Vector3.ProjectOnPlane(aim, Vector3.up), to) <= SnatchAim
            && !Physics.Linecast(transform.position + Vector3.up * .5f, t.transform.position + Vector3.up * .5f, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }
    [ServerRpc] void SnatchServerRpc(Vector3 aim) => TrySnatch(aim);
    void TrySnatch(Vector3 aim) {
        var g = Game.I;
        if (!IsPostman || carrying.Value || !g.running.Value || Dizzy || Stumbling || Busy) return;
        if (g.Now < snatchReady) { TellClientRpc($"Neck still stiff: {snatchReady - g.Now:0} s"); return; }
        foreach (var t in FindObjectsOfType<Player>()) {
            if (!CanSnatch(t) || !SnatchInReach(t, aim)) continue;
            snatchReady = g.Now + SnatchCooldown;
            tugBar.Value = .5f; tugEnd.Value = g.Now + SnatchReady + SnatchTime;
            snatching.Value = (long)t.NetworkObjectId; t.snatchedBy.Value = (long)NetworkObjectId;
            SnatchClientRpc();
            return;
        }
        TellClientRpc("Face a thief with a parcel and get closer.");
    }
    [ClientRpc] void SnatchClientRpc() => Sfx.Stretch(transform.position);

    [ServerRpc] void TugServerRpc() => Tug();
    void Tug() {
        var g = Game.I;
        var puller = snatching.Value >= 0 ? this : ById(snatchedBy.Value);
        if (!puller || g.Now < puller.tugEnd.Value - SnatchTime) return; // still reading the instructions
        if (g.Now - lastTug < SnatchTapGap) return;
        lastTug = g.Now;
        if (snatching.Value >= 0) tugBar.Value = Mathf.Clamp01(tugBar.Value + StorkPull);
        else { var stork = ById(snatchedBy.Value); if (stork) stork.tugBar.Value = Mathf.Clamp01(stork.tugBar.Value - FrogPull); }
    }
    void SnatchServerTick(Game g) { // runs on the stork
        var thief = ById(snatching.Value);
        if (!thief || !g.running.Value || !thief.carrying.Value || Vector3.Distance(transform.position, thief.transform.position) > SnatchBreak) { EndSnatch(thief); return; }
        bool timeUp = g.Now >= tugEnd.Value;
        if (tugBar.Value < 1 && tugBar.Value > 0 && !timeUp) return;
        bool won = tugBar.Value > .5f;
        EndSnatch(thief);
        TugResultClientRpc(won); thief.TugResultClientRpc(!won);
        if (won) {
            var pull = thief.transform.position - transform.position; pull.y = 0;
            thief.Drop(g, pull.normalized); // yanked loose: it floats, and you still have to grab it
            thief.stumbleUntil.Value = g.Now + 1.2f; credits.Value += 15;
            TellClientRpc("YANKED IT LOOSE! GRAB IT!"); thief.TellClientRpc("The stork pulled it out of your hands!");
            g.Note(5, this, $"{storyName} stretched out and yanked away the {ParcelName(parcel.Value)} from {thief.storyName}", Stat.Save);
        } else {
            stumbleUntil.Value = g.Now + 1.5f; thief.safeUntilTime.Value = g.Now + 2;
            TellClientRpc("They pulled harder! You stumble."); thief.TellClientRpc("You won the tug-of-war. RUN!");
            g.Note(2, thief, $"{storyName}'s long neck lost a tug-of-war to {thief.storyName}", Stat.None);
        }
    }
    [ClientRpc] void TugResultClientRpc(bool iWon) {
        if (IsLocal) { tugWon = iWon; tugResultUntil = Time.time + 2.2f; msgUntil = 0; }
    }
    void EndSnatch(Player thief) {
        snatching.Value = -1;
        if (thief) thief.snatchedBy.Value = -1;
    }
    void ResetStork() {
        flapAt = -9; flapReadyAt.Value = 0; snatchReady = lastTug = 0; snatching.Value = snatchedBy.Value = -1; tugBar.Value = 0;
    }

    // ---------- owner ----------
    void SnatchUpdate() {
        var other = ById(snatching.Value >= 0 ? snatching.Value : snatchedBy.Value);
        usePressed = false; laptopOut = false; laptopTime = 0;
        if (laptop) laptop.gameObject.SetActive(false);
        if (mapOpen) SetMap(false);
        sling.SetActive(false);
        ShowParcel();
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime);
        if (other) {
            var to = other.transform.position - transform.position; to.y = 0;
            float ease = 1 - Mathf.Exp(-10 * Time.deltaTime);
            if (to != Vector3.zero) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), ease);
            pitch = Mathf.Lerp(pitch, 18, ease); cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
            if (snatching.Value >= 0) StepIn(to);
        }
        // both sides hammer the same key
        if (Input.GetKeyDown(KeyCode.E)) { tapFlash = Time.time + .08f; TugServerRpc(); }
    }
    // the stork hops in close, so the neck never has to stretch far
    void StepIn(Vector3 to) {
        float gap = to.magnitude - SnatchStand;
        if (gap > 0) cc.Move(to.normalized * Mathf.Min(gap, 12 * Time.deltaTime));
    }
    void BotSnatch() {
        route.Clear();
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime);
        var victim = ById(snatching.Value);
        if (victim) { var to = victim.transform.position - transform.position; to.y = 0; StepIn(to); if (to != Vector3.zero) transform.rotation = Quaternion.LookRotation(to); }
        if (Time.time < botTugAt) return;
        botTugAt = Time.time + Random.Range(.3f, .45f); Tug();
    }
    // the teammate a tongue is pulling at, and the middle of that tongue
    bool TongueToCut(out Vector3 middle) {
        middle = default;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this || !p.IsPostman || p.tonguedBy.Value < 0) continue;
            var thief = ById(p.tonguedBy.Value);
            if (!thief) continue;
            middle = (p.transform.position + thief.transform.position) / 2;
            return Vector3.Distance(transform.position, middle) < 30;
        }
        return false;
    }

    // ---------- everyone sees the neck and the struggle ----------
    void MovesVisual() {
        // the stork has its own tug animation; only the frog uses the hand one
        if (snatchedBy.Value >= 0 && Hands) Hands.Loop(Act.Tug);
    }

    // ---------- UI ----------
    void SnatchHud(float W, float H) {
        bool storkView = snatching.Value >= 0;
        var stork = storkView ? this : ById(snatchedBy.Value);
        if (!stork || !Game.I) return;
        float mid = W / 2;
        Color gold = new(1, .82f, .2f), good = new(.25f, .9f, .5f), bad = new(1, .32f, .3f), panel = new(.06f, .04f, .11f, .94f);
        double left = System.Math.Max(0, stork.tugEnd.Value - Game.I.Now);
        bool ready = left > SnatchTime;
        float mine = storkView ? stork.tugBar.Value : 1 - stork.tugBar.Value;

        // what is happening
        Box(new Rect(mid - 470, 100, 940, 150), panel, 24);
        Words(new Rect(mid - 460, 108, 920, 74), storkView ? "GRAB THE PARCEL BACK!" : "DON'T LET GO OF THE PARCEL!", 52, gold);
        Words(new Rect(mid - 460, 188, 920, 44), "Push the bar past the white line before the time runs out", 26, Color.white);

        var p = new Rect(mid - 420, H - 370, 840, 350);
        Box(p, panel, 24);

        // one big instruction with the keys to press
        string order = ready ? "GET READY TO TAP E" : "TAP E AS FAST AS YOU CAN!";
        Words(new Rect(p.x, p.y + 14, p.width, 50), order, 36, ready ? gold : Color.white);
        float pulse = ready ? 0 : (Mathf.Sin(Time.time * 18) + 1) * 4;
        bool down = Time.time < tapFlash;
        KeyCap(new Rect(mid - 70, p.y + 68, 140, 90), "E", down ? 0 : pulse, !ready, down, 56);

        // the bar: green is yours
        var bar = new Rect(p.x + 50, p.y + 212, p.width - 100, 52);
        Words(new Rect(bar.x, bar.y - 46, 260, 40), storkView ? "THIEF" : "POSTMAN", 28, bad);
        Words(new Rect(bar.xMax - 260, bar.y - 46, 260, 40), "YOU", 30, good);
        Box(bar, bad, 31);
        float x = bar.x + bar.width * mine;
        if (mine > .02f) Box(new Rect(bar.x, bar.y, Mathf.Max(62, x - bar.x), bar.height), good, 31);
        Fill(new Rect(mid - 4, bar.y - 14, 8, bar.height + 28), Color.white);
        var knob = new Rect(x - 40, bar.center.y - 40, 80, 80);
        Box(knob, Color.white, 40); Box(new Rect(knob.x + 6, knob.y + 6, 68, 68), new Color(.72f, .48f, .25f), 34);
        Words(knob, "BOX", 22, Color.white);

        // how it is going, and the clock
        string status = ready ? $"Starts in {left - SnatchTime:0.0}" : mine > .5f ? "YOU'RE WINNING - KEEP GOING!" : "YOU'RE LOSING - FASTER!";
        Words(new Rect(p.x, bar.yMax + 14, p.width, 40), status, 30, ready ? gold : mine > .5f ? good : bad);
        float time = ready ? 1 : Mathf.Clamp01((float)left / SnatchTime);
        Box(new Rect(bar.x, p.yMax - 26, bar.width, 10), new Color(1, 1, 1, .15f), 5);
        if (time > .02f) Box(new Rect(bar.x, p.yMax - 26, bar.width * time, 10), gold, 5);
    }
    void KeyCap(Rect r, string key, float grow, bool lit, bool down, int size) {
        r = new Rect(r.x - grow, r.y - grow + (down ? 8 : 0), r.width + grow * 2, r.height + grow * 2);
        Box(new Rect(r.x, r.y + 10, r.width, r.height), new Color(0, 0, 0, .7f), 20);
        Box(r, lit ? new Color(1, .82f, .2f) : new Color(.35f, .3f, .45f), 20);
        Words(r, key, size, Color.white);
    }
    void TugResult(float W) {
        if (Time.time >= tugResultUntil) return;
        float mid = W / 2;
        Color c = tugWon ? new Color(.25f, .9f, .5f) : new Color(1, .32f, .3f);
        var r = new Rect(mid - 360, 250, 720, 140);
        Box(r, new Color(.06f, .04f, .11f, .94f), 24); Box(r, c, 24, 4);
        Words(new Rect(r.x, r.y + 12, r.width, 70), tugWon ? (IsPostman ? "YOU GOT THE PARCEL!" : "YOU KEPT IT!") : "YOU LOST THE TUG!", 52, c);
        Words(new Rect(r.x, r.y + 86, r.width, 40), tugWon ? (IsPostman ? "Now deliver it!" : "Run!") : (IsPostman ? "You stumble. Try again soon." : "The stork took your parcel."), 24, Color.white);
    }
    void FlapBadge(float W, float H) {
        var c = new Vector2(W / 2 + 110, H - 78);
        float wait = (float)(flapReadyAt.Value - Game.I.Now);
        if (Painting) {
            CxBegin(W, H);
            SketchShape(Circle(c, 44), new Color(.05f, .02f, .13f, .85f), wait > 0 ? new Color(.4f, .35f, .6f) : Cyan, 12);
            CxEnd();
        }
        Words(new Rect(c.x - 44, c.y - 22, 88, 44), wait > 0 ? Mathf.CeilToInt(wait).ToString() : "FLAP", 24, wait > 0 ? Color.gray : Color.white);
    }
    // prompts for the three stork moves, and the incoming stone warning for them
    void StorkHud(float mid, float H) {
        var g = Game.I;
        if (!IsPostman || !g.running.Value) return;
        float left = stoneLandsAt - Time.time;
        if (left > -.05f) {
            bool now = left <= FlapWindow - .1f, ready = g.Now >= flapReadyAt.Value;
            Words(new Rect(mid - 400, H / 2 - 260, 800, 70), !ready ? "STONE!" : now ? "FLAP NOW!  RIGHT CLICK" : "STONE! GET READY...", 48, ready && now ? new Color(.4f, 1, .5f) : new Color(1, .5f, .3f));
            Box(new Rect(mid - 150, H / 2 - 185, Mathf.Max(10, 300 * Mathf.Clamp01(left)), 12), Color.white, 6);
        }
        FlapBadge(mid * 2, H);
        if (carrying.Value || stickyUntil.Value > g.Now) return; // "STUCK IN GUM!" uses this spot
        if (TongueToCut(out var middle) && Vector3.Distance(transform.position, middle) < 12) {
            Card(new Rect(mid - 230, H / 2 + 170, 460, 60), "AIM AT THE TONGUE + E: SNIP!", new Color(1, .35f, .6f), 26);
            return;
        }
        foreach (var t in FindObjectsOfType<Player>())
            if (CanSnatch(t) && SnatchInReach(t, cam.transform.forward)) { Card(new Rect(mid - 230, H / 2 + 170, 460, 60), "R: NECK SNATCH!", new Color(.25f, .65f, 1), 30); break; }
    }
}
