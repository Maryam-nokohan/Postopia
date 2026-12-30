using System.Collections;
using Unity.Netcode;
using UnityEngine;
// Package Struggle: a downtown cowboy grabs your drink and you fight him for it.
// The server runs the rules; the owner sends key presses and draws the UI.
public partial class Player {
    // ---------- tuning ----------
    const float ReadyTime = 1.2f;   // "get ready" before the first key
    const float CueTime = 1.2f;     // seconds to press each key
    const float CueGap = .25f;      // pause between keys
    const float LagGrace = .25f;    // extra time for slow connections
    const float FightTime = 10;     // longest fight; after it, the side that is ahead wins
    const float GoodPull = .13f, BadPull = .12f, CowboyDrain = .035f;
    const float SafeAfterWin = 20;  // no new ambush for this long

    public NetworkVariable<bool> struggle = new();
    public NetworkVariable<float> grip = new(.5f);       // 0 = cowboy has it, 1 = you keep it
    public NetworkVariable<int> cue = new(-1);           // number * 3 + key (0 left, 1 jump, 2 right)
    public NetworkVariable<double> cueEnd = new(), fightEnd = new();
    public NetworkVariable<int> thiefIndex = new();

    double nextCueAt; int cueNumber;                     // server
    bool struggling, cueSeen, lastGood, resultWon;       // owner
    int answered = -1; float shownGrip, flashUntil, resultUntil;
    GameObject tug; Vector3 tugCenter;
    Vector3 yank; float yankReady;       // owner: the dodge you make while pulling
    const float YankSpeed = 9, StruggleWalk = .5f, CowboyReach = 1.4f;

    // ---------- server ----------
    void StartStruggle(Game g, int cowboy) {
        thiefIndex.Value = cowboy; grip.Value = .5f; cue.Value = -1;
        nextCueAt = g.Now + ReadyTime; fightEnd.Value = g.Now + ReadyTime + FightTime;
        struggle.Value = true;
    }
    void CancelStruggle() { if (struggle.Value) { struggle.Value = false; cue.Value = -1; } }

    void StruggleServerTick(Game g) {
        // a chip smoke that was already on its way knocks him off
        if (g.Now < stunUntil[thiefIndex.Value]) { EndStruggle(g, true); return; }
        // he hangs on, so he is dragged wherever you move
        var away = Cow(thiefIndex.Value).Value - transform.position; away.y = 0;
        if (away.sqrMagnitude > .01f) Cow(thiefIndex.Value).Value = Ground(transform.position + OpenSide(transform.position, away.normalized, CowboyReach) * CowboyReach);
        if (cue.Value < 0 && g.Now < nextCueAt) return;
        if (cue.Value < 0) {
            cue.Value = ++cueNumber * 3 + Random.Range(0, 3);
            cueEnd.Value = g.Now + CueTime;
        } else if (g.Now > cueEnd.Value + LagGrace) Pull(g, false);
        if (!struggle.Value) return; // that pull ended it
        grip.Value = Mathf.Clamp01(grip.Value - CowboyDrain * Time.deltaTime);
        if (grip.Value <= 0) EndStruggle(g, false);
        else if (g.Now > fightEnd.Value) EndStruggle(g, grip.Value >= .5f);
    }
    void Pull(Game g, bool good) {
        grip.Value = Mathf.Clamp01(grip.Value + (good ? GoodPull : -BadPull));
        cue.Value = -1; nextCueAt = g.Now + CueGap;
        PullClientRpc(good);
        if (grip.Value >= .999f) EndStruggle(g, true);
        else if (grip.Value <= .001f) EndStruggle(g, false);
    }
    [ServerRpc] void PressServerRpc(int forCue, int key) {
        var g = Game.I;
        if (!struggle.Value || forCue < 0 || forCue != cue.Value) return; // too late: already judged
        Pull(g, key == forCue % 3);
    }
    void EndStruggle(Game g, bool won) {
        struggle.Value = false; cue.Value = -1; posse.Value = false;
        warnUntil = g.Now + (won ? SafeAfterWin : 3);
        if (!won) {
            g.Note(2, this, $"A street thief robbed {storyName}", Stat.None);
            if (parcel.Value == (int)Parcel.Golden) g.PlaceGolden(Cow(thiefIndex.Value).Value + Vector3.up); // he drops the gold
            carrying.Value = false; streak.Value = 0;
        }
        EscapeClientRpc(Cow(0).Value, Cow(1).Value, Cow(2).Value, thiefIndex.Value, won);
    }

    // ---------- every player sees the getaway ----------
    [ClientRpc] void EscapeClientRpc(Vector3 a, Vector3 b, Vector3 c, int thief, bool won) {
        var at = new[] { a, b, c };
        for (int i = 0; i < 3; i++) StartCoroutine(Vanish(at[i], transform.position, i == thief, i == thief && !won));
        if (IsLocal) { resultWon = won; resultUntil = Time.time + 3; msgUntil = 0; }
    }
    IEnumerator Vanish(Vector3 pos, Vector3 victim, bool thief, bool hasDrink) {
        var c = Fx.Cowboy();
        Destroy(c.GetComponent<Collider>());
        var look = victim - pos; look.y = 0;
        c.position = pos; if (look != Vector3.zero) c.rotation = Quaternion.LookRotation(look);
        var anim = c.GetComponent<ThiefAnim>(); if (anim) anim.alreadyInLove = true;
        c.gameObject.SetActive(true);
        if (hasDrink) Pv.Package(c, new Vector3(0, 1.05f, .65f), .6f, (int)parcel.Value); // your box, in his arms
        if (thief) {
            // hop back, showing off the drink (or empty handed)
            var back = pos - c.forward * 1.6f;
            for (float t = 0; t < .7f; t += Time.deltaTime) {
                float k = t / .7f;
                c.position = Vector3.Lerp(pos, back, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .5f;
                yield return null;
            }
            c.position = back;
            if (hasDrink) yield return new WaitForSeconds(.5f); // let you see who has it
        }
        yield return ColorBomb.Drop(c);
        yield return new WaitForSeconds(.08f);
        Destroy(c.gameObject);
    }

    // ---------- owner ----------
    [ClientRpc] void PullClientRpc(bool good) {
        var thief = cowboys != null ? cowboys[thiefIndex.Value] : null;
        if (thief && thief.TryGetComponent(out ThiefAnim anim)) anim.Pull(good);
        if (IsLocal) { lastGood = good; flashUntil = Time.time + .45f; }
    }

    void StruggleUpdate() {
        if (!struggling) BeginStruggleView();
        // both hands are busy: no gadgets or laptop, but your legs are free
        usePressed = false; laptopOut = false; laptopTime = 0;
        if (laptop) laptop.gameObject.SetActive(false);
        can.SetActive(false); sling.SetActive(false); if (heldItem) heldItem.SetActive(false);
        // A / D side-step, SPACE jumps, W / S walk
        if (cc.isGrounded && vy < 0) vy = -2;
        if (Time.time >= yankReady) {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { yank = -transform.right * YankSpeed; yankReady = Time.time + .25f; }
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { yank = transform.right * YankSpeed; yankReady = Time.time + .25f; }
        }
        if (jumpPressed && cc.isGrounded) vy = jump * .8f;
        vy -= gravity * Time.deltaTime;
        var walk = Vector3.ClampMagnitude(transform.right * stick.x + transform.forward * stick.y, 1) * speed * StruggleWalk;
        cc.Move((walk + yank + Vector3.up * vy) * Time.deltaTime + Arena.Correction(transform.position));
        yank *= Mathf.Exp(-7 * Time.deltaTime);

        // turn to face the cowboy
        var to = Cow(thiefIndex.Value).Value - transform.position; to.y = 0;
        float ease = 1 - Mathf.Exp(-10 * Time.deltaTime);
        if (to != Vector3.zero) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), ease);
        pitch = Mathf.Lerp(pitch, 18, ease); // look at his gloves, above the tug-of-war panel
        cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);

        shownGrip = Mathf.Lerp(shownGrip, grip.Value, ease);
        float shake = Time.time < flashUntil ? .035f : .012f;
        var thief = cowboys != null ? cowboys[thiefIndex.Value] : null;
        var thiefAnim = thief ? thief.GetComponent<ThiefAnim>() : null;
        if (thiefAnim && thiefAnim.CanStruggle) thiefAnim.Hold(tug.transform, tugCenter);
        else tug.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 31) * shake, -.1f + Mathf.Sin(Time.time * 23) * shake, Mathf.Lerp(.95f, .6f, shownGrip));

        int now = cue.Value;
        if (now < 0) return;
        cueSeen = true;
        if (now == answered) return; // one press per key
        int key = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) ? 0
            : Input.GetKeyDown(KeyCode.Space) ? 1
            : Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) ? 2 : -1;
        if (key < 0) return;
        answered = now; PressServerRpc(now, key);
    }
    void BeginStruggleView() {
        struggling = true; cueSeen = false; answered = -1; shownGrip = .5f; flashUntil = resultUntil = 0;
        yank = Vector3.zero;
        if (mapOpen) SetMap(false);
        // the drink; the thief's own gloves hold the far side (see ThiefAnim)
        tug = new GameObject("TugOfWar");
        Model(parcel.Value == (int)Parcel.Chips ? "Chips" : "MareDrink", tug.transform, Vector3.zero, 1);
        var b = new Bounds(); bool any = false;
        foreach (var r in tug.GetComponentsInChildren<Renderer>()) {
            if (!r.enabled) continue;
            if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
        }
        tugCenter = b.center; // measured while the box is at the origin, unrotated
        if (any) tug.transform.localScale = Vector3.one * Mathf.Min(.2f / Mathf.Max(.01f, b.size.x), .32f / Mathf.Max(.01f, b.size.y));
        tug.transform.SetParent(cam.transform, false);
        tug.transform.localPosition = new Vector3(0, -.1f, .8f);
    }
    void EndStruggleView() {
        if (!struggling) return;
        struggling = false;
        if (tug) Destroy(tug);
        if (heldItem) heldItem.SetActive(true);
    }

    // ---------- UI (drawn in the 1080-high HUD space) ----------
    static void Box(Rect r, Color c, float round = 14, float border = 0) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, border, round);
    void Words(Rect r, string s, int size, Color c) {
        TextStyle(size);
        text.normal.textColor = new Color(.05f, .02f, .12f, c.a); GUI.Label(new Rect(r.x + 3, r.y + 4, r.width, r.height), s, text);
        text.normal.textColor = c; GUI.Label(r, s, text);
    }
    // a triangle arrow: dir -1 points left, 1 points right, 0 points up
    static void Arrow(Vector2 c, int dir, float size, Color col) {
        for (int i = 0; i < size; i++) {
            float w = i + 1, along = i - size / 2;
            if (dir == 0) Fill(new Rect(c.x - w / 2, c.y + along, w, 1.5f), col);
            else Fill(new Rect(c.x - dir * along, c.y - w / 2, 1.5f, w), col);
        }
    }

    void StruggleHud(float W, float H) {
        float mid = W / 2;
        Color gold = new(1, .82f, .2f), mine = new(.25f, .9f, .5f), foe = new(1, .32f, .3f), panel = new(.06f, .04f, .11f, .92f);
        bool flash = Time.time < flashUntil;

        // cinema bars and a red or green edge after each pull
        Fill(new Rect(0, 0, W, 70), new Color(0, 0, 0, .75f)); Fill(new Rect(0, H - 40, W, 40), new Color(0, 0, 0, .75f));
        if (flash) { var edge = lastGood ? mine : foe; edge.a = (flashUntil - Time.time) * 1.6f; Box(new Rect(0, 0, W, H), edge, 0, 14); }

        Words(new Rect(mid - 450, 84, 900, 70), "PACKAGE STRUGGLE", 56, gold);
        Words(new Rect(mid - 450, 150, 900, 36), $"A cowboy grabbed your {ParcelName(parcel.Value)}. Dodge to yank it back!", 24, Color.white);

        // tug-of-war bar
        var bar = new Rect(mid - 400, H - 370, 800, 34);
        Box(new Rect(bar.x - 24, bar.y - 66, bar.width + 48, 348), panel, 24);
        Words(new Rect(bar.x, bar.y - 54, 220, 40), "COWBOY", 26, foe);
        Words(new Rect(bar.xMax - 220, bar.y - 54, 220, 40), "YOU", 26, mine);
        string shout = flash ? (lastGood ? "NICE PULL!" : "IT'S SLIPPING!") : shownGrip > .75f ? "ALMOST YOURS!" : shownGrip < .25f ? "HOLD ON!" : "";
        Words(new Rect(mid - 180, bar.y - 54, 360, 40), shout, 28, flash ? (lastGood ? mine : foe) : gold);
        float x = bar.x + bar.width * shownGrip;
        Box(bar, new Color(foe.r, foe.g, foe.b, .35f), 17);
        Box(new Rect(bar.x, bar.y, Mathf.Max(34, x - bar.x), bar.height), mine, 17);
        Fill(new Rect(mid - 2, bar.y - 6, 4, bar.height + 12), new Color(1, 1, 1, .6f));
        var knob = new Rect(x - 30, bar.center.y - 30, 60, 60);
        Box(knob, Color.white, 30); Box(new Rect(knob.x + 4, knob.y + 4, 52, 52), panel, 26);
        var logo = Brands.Logo(Item.None);
        if (logo) GUI.DrawTexture(new Rect(knob.x + 9, knob.y + 9, 42, 42), logo, ScaleMode.ScaleToFit);

        // the three keys: the lit one is the one to press
        int now = cue.Value, lit = now >= 0 && Game.I ? now % 3 : -1;
        bool sent = now >= 0 && now == answered;
        string[] names = { "LEFT", "JUMP", "RIGHT" }, keys = { "A  or  \u2190", "SPACE", "D  or  \u2192" };
        for (int i = 0; i < 3; i++) {
            bool on = i == lit;
            var r = new Rect(mid - 110 + (i - 1) * 250, bar.y + 72, 220, 150);
            if (on) { float grow = 8 + Mathf.Sin(Time.time * 14) * 3; r = new Rect(r.x - grow, r.y - grow, r.width + grow * 2, r.height + grow * 2); }
            Box(r, on ? (sent ? Color.white : gold) : new Color(1, 1, 1, .09f), 18);
            if (!on) Box(r, new Color(1, 1, 1, .25f), 18, 2);
            var ink = on ? new Color(.1f, .06f, .15f) : new Color(1, 1, 1, .45f);
            Arrow(new Vector2(r.center.x, r.y + 38), i - 1, 34, ink);
            text.normal.textColor = ink;
            text.fontSize = 34; GUI.Label(new Rect(r.x, r.y + 62, r.width, 44), names[i], text);
            text.fontSize = 20; GUI.Label(new Rect(r.x, r.y + 104, r.width, 30), keys[i], text);
            if (on) { // time left for this key
                float left = Mathf.Clamp01((float)(cueEnd.Value - Game.I.Now) / CueTime);
                Box(new Rect(r.x, r.yMax + 8, r.width, 10), new Color(1, 1, 1, .15f), 5);
                if (left > .02f) Box(new Rect(r.x, r.yMax + 8, r.width * left, 10), left > .35f ? gold : foe, 5);
            }
        }
        if (!cueSeen) {
            Box(new Rect(mid - 330, H / 2 - 150, 660, 100), panel, 20);
            Words(new Rect(mid - 320, H / 2 - 146, 640, 52), "GET READY!", 40, gold);
            Words(new Rect(mid - 320, H / 2 - 96, 640, 38), "Move LEFT, RIGHT or JUMP as it lights up", 21, Color.white);
        } else {
            double secs = System.Math.Max(0, fightEnd.Value - Game.I.Now);
            Words(new Rect(mid - 200, 188, 400, 34), $"{secs:0.0} s", 24, secs < 3 ? foe : Color.white);
        }
    }

    void StruggleResult(float W) {
        if (Time.time >= resultUntil) return;
        float mid = W / 2;
        Color c = resultWon ? new Color(.25f, .9f, .5f) : new Color(1, .32f, .3f);
        var r = new Rect(mid - 360, 250, 720, 140);
        Box(r, new Color(.06f, .04f, .11f, .92f), 24); Box(r, c, 24, 4);
        Words(new Rect(r.x, r.y + 12, r.width, 70), resultWon ? "YOU KEPT IT!" : "PACKAGE STOLEN!", 52, c);
        Words(new Rect(r.x, r.y + 86, r.width, 40), resultWon ? "The cowboy vanished in a burst of colour. Keep moving!"
            : IsPostman ? "He got away in the smoke. Go back to the Post Office." : "He got away in the smoke. Go grab another one.", 23, Color.white);
    }
}
