using System;
using System.Collections.Generic;
using UnityEngine;

// Hands-on lessons inside a solo match. The player is the host, so it may set server state directly.
public partial class Player {
    class Lesson { public string keys, text; public Action start, keep; public Func<bool> done; }
    List<Lesson> lessons; int lesson = -1; float lessonAt, nextAt, retryAt; bool saw; int mark; long bagMark; Vector3 origin;
    Player partner; GUIStyle coachStyle;

    void Add(string keys, string text, Func<bool> done, Action start = null, Action keep = null) =>
        lessons.Add(new Lesson { keys = keys, text = text, done = done, start = start, keep = keep });

    void TutorialTick() {
        var g = Game.I;
        if (!GameMode.Tutorial || !IsServer || !g.running.Value) return;
        if (!partner) foreach (var p in FindObjectsOfType<Player>()) if (p.IsBot) partner = p;
        if (!partner) return;
        if (lessons == null) { BuildLessons(g); NextLesson(g); }
        var look = transform.position - partner.transform.position; look.y = 0;
        if (look.sqrMagnitude > .1f) partner.transform.rotation = Quaternion.LookRotation(look);
        if (lesson >= lessons.Count) { if (Input.GetKeyDown(KeyCode.Return)) FindObjectOfType<Boot>().Leave(null); return; }
        if (Input.GetKeyDown(KeyCode.N)) { NextLesson(g); return; }
        var now = lessons[lesson];
        if (nextAt > 0) { if (Time.time >= nextAt) NextLesson(g); return; }
        now.keep?.Invoke();
        if (Time.time > lessonAt + .5f && now.done()) { nextAt = Time.time + 1.5f; Sound.Play("flag_reached"); }
    }
    void NextLesson(Game g) {
        g.jamUntil.Value = 0; nextAt = retryAt = 0; saw = false; lessonAt = Time.time; origin = transform.position;
        if (++lesson < lessons.Count) lessons[lesson].start?.Invoke();
    }

    // open ground a few metres in front of you, never behind a wall
    Vector3 Ahead(float d) {
        var dir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (Physics.Raycast(transform.position, dir, out var wall, d, ~(1 << 2), QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.5f, wall.distance - 1);
        return Ground(transform.position + dir * d);
    }
    void Fresh(Player p) {
        p.carrying.Value = false; p.loose.Value = false; p.safeUntilTime.Value = 0;
        p.dizzyUntil.Value = 0; p.noStunUntil = p.snatchReady = p.tongueReady = p.lungeReady = 0;
    }
    void Give(Player p) { p.TakePackage((int)Parcel.Drink, false); p.safeUntilTime.Value = 0; }
    void Bring(float d) { partner.Teleport(Ahead(d)); }
    void Travel(string to) { Teleport(Game.Mark(to)); portalLock = Time.time + 3; WarpFx(); }

    // drops you a few steps in front of your own team's nearest machine
    void VisitMachine() {
        Fresh(this); Fresh(partner); credits.Value = Mathf.Max(credits.Value, 30);
        var home = Game.Mark(IsPostman ? "PostOffice" : "Garage");
        ClawStation best = null;
        foreach (var s in ClawStation.All)
            if (s && s.body && s.gameObject.activeInHierarchy && MyMachine(s) && Zones.Town(s.body.position)
                && (!best || Vector3.Distance(home, s.body.position) < Vector3.Distance(home, best.body.position))) best = s;
        if (!best) return;
        for (int i = 0; i < 8; i++) { // the first side with open ground and a clear view of the machine
            var at = Ground(best.body.position + Quaternion.Euler(0, i * 45, 0) * -best.body.forward * 3.5f);
            var eye = at + Vector3.up * 1.2f;
            if (Physics.CheckSphere(eye, .5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Linecast(eye, best.body.position + Vector3.up * 1.2f, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(best.body)) continue;
            Teleport(at); portalLock = Time.time + 3;
            var look = best.body.position - at; look.y = 0; transform.rotation = Quaternion.LookRotation(look);
            return;
        }
    }

    // puts you beside the nearest tall wall around your home, half facing it
    void VisitWall() {
        Travel(IsPostman ? "PostOffice" : "Garage");
        RaycastHit best = default; bool found = false;
        for (int i = 0; i < 16; i++) {
            var dir = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward;
            if (FindWall(dir, 40, out var h) && h.distance > 2 && Physics.Raycast(transform.position + Vector3.up * 2, dir, h.distance + .5f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && (!found || h.distance < best.distance)) { best = h; found = true; }
        }
        if (!found) return;
        var n = Vector3.ProjectOnPlane(best.normal, Vector3.up).normalized;
        Teleport(Ground(best.point + n));
        transform.rotation = Quaternion.LookRotation((Vector3.Cross(Vector3.up, n) - n * .5f).normalized);
    }

    void BuildLessons(Game g) {
        lessons = new();
        bool Moved() => Vector3.Distance(origin, transform.position) > 6;
        Add("look:LOOK|wasd:WALK", "First things first, rookie. Move the MOUSE to look around, and walk with W A S D.", Moved);
        Add("SPACE:JUMP", "Now hop! Press SPACE to jump.", () => Input.GetKeyDown(KeyCode.Space));
        if (IsPostman) {
            Add("wasd:WALK", "Follow the arrow to the POST OFFICE. Just walk in to pick up a package.", () => carrying.Value, () => Fresh(this));
            Add("M:OPEN MAP|lmb:SET FLAG", "Press M to open your map, then LEFT CLICK any place to plant a flag.", () => flag.HasValue, () => ClearFlag());
            Add("M:CLOSE MAP|wasd:WALK", "Close the map with M, then carry the box to DELIVER HERE.", () => g.deliveries.Value > mark,
                () => { mark = g.deliveries.Value; if (!carrying.Value) PickUp(); });
            Add("E:PECK|wasd:GRAB BOX", "A frog stole a box! Face it and press E to PECK. Then run over the loose box.", () => saw && carrying.Value,
                () => { Fresh(this); Fresh(partner); Bring(6); Give(partner); },
                () => { saw |= partner.loose.Value; if (!carrying.Value && !partner.carrying.Value && !partner.loose.Value) { saw = false; Bring(6); Give(partner); } });
            Add("R:SNATCH|E:TAP FAST", "Get close, face the frog and press R. TAP E fast, then grab the floating box!", () => carrying.Value && !InSnatch,
                () => { Fresh(this); Fresh(partner); Bring(3.5f); Give(partner); },
                () => { if (!InSnatch && !carrying.Value && !partner.carrying.Value && !partner.loose.Value) Give(partner); });
            Add("rmb:FLAP", "Stone incoming! RIGHT CLICK just before it hits and your wings send it back.", () => partner.Dizzy,
                () => { Fresh(this); Fresh(partner); Bring(14); retryAt = Time.time + 2; },
                () => {
                    if (Time.time < retryAt || partner.Dizzy) return;
                    retryAt = Time.time + 4; safeUntilTime.Value = 0;
                    if (Vector3.Distance(transform.position, partner.transform.position) > 20) Bring(14);
                    var from = partner.transform.position + Vector3.up * .7f;
                    partner.StoneServerRpc(from, (transform.position + Vector3.up * .4f - from).normalized);
                });
            Add("E:BUY", "This is your CLAW MACHINE (10 credits). Walk up to it and press E to buy a gadget with your credits.",
                () => Array.Exists(ClawStation.All, s => s.buyer == NetworkObjectId && s.prize != Item.None), () => VisitMachine());
            Add("E:TAKE IT", "Wait for the prize to drop, then press E again to take it into your bag.", () => bag.Value != bagMark, () => bagMark = bag.Value);
            Add("TAB:HOLD|point:POINT AT DRINK|TAB:LET GO", "A boost drink for you. HOLD TAB, point at it with the mouse, then let go.", () => fastUntil.Value > g.Now, () => Change(Item.EnergyDrink, 1));
            Add("TAB:HOLD|point:POINT AT GUM|TAB:LET GO", "SHIELD GUM: chew it for 8 seconds of safety. Stones bounce off and you walk over sticky gum. HOLD TAB, point, let go.",
                () => Shielded, () => { Fresh(this); Change(Item.BubbleGum, 1); });
            Add("Q:HOLD DOWN", "A frog jammed your signal! HOLD Q until the laptop finishes un-hacking.", () => g.jamUntil.Value == 0,
                () => g.jamUntil.Value = g.Now + 600);
        } else {
            Add("look:AIM|lmb:SHOOT", "See that stork with a box? Aim at it and LEFT CLICK to fire your slingshot.", () => partner.Dizzy,
                () => { Fresh(partner); Bring(10); Give(partner); });
            Add("E:TONGUE|E:TAP TO REEL", "Get close, aim at the stork and press E. Then TAP E to reel that box in!", () => carrying.Value && !InTongueFight,
                () => { Fresh(this); Fresh(partner); Bring(7); Give(partner); },
                () => { if (!InTongueFight && !carrying.Value) { partner.safeUntilTime.Value = 0; if (!partner.carrying.Value) Give(partner); } });
            Add("wasd:RUN", "Yours now! Follow the arrow and run it home to your GARAGE.", () => g.thiefScore.Value > mark,
                () => { mark = g.thiefScore.Value; if (!carrying.Value) Give(this); },
                () => { if (!carrying.Value && g.thiefScore.Value == mark) Give(this); });
            Add("E:TAP FAST", "The stork wants it back! When the tug starts, TAP E as fast as you can.", () => saw && !InSnatch && carrying.Value,
                () => { Fresh(this); Fresh(partner); retryAt = Time.time + 2; },
                () => {
                    saw |= InSnatch;
                    if (InSnatch || Time.time < retryAt || (saw && carrying.Value)) return; // won: no rematch
                    retryAt = Time.time + 6; saw = false; loose.Value = false; Fresh(partner); Give(this); Bring(3);
                    partner.TrySnatch(transform.position - partner.transform.position);
                });
            Add("E:BUY", "This is your SHADY STASH vending machine (15 credits). Walk up to it and press E to buy a gadget with your credits.",
                () => Array.Exists(ClawStation.All, s => s.buyer == NetworkObjectId && s.prize != Item.None), () => VisitMachine());
            Add("E:TAKE IT", "Wait for the prize to drop, then press E again to take it into your bag.", () => bag.Value != bagMark, () => bagMark = bag.Value);
            Add("TAB:HOLD|point:POINT AT CHIPS|TAB:LET GO", "Smoke bomb chips! HOLD TAB, point at them with the mouse, then let go.", () => item.Value == (int)Item.Chips,
                () => { Fresh(this); Change(Item.Chips, 1); });
            Add("TAB:HOLD|point:POINT AT PHONE|TAB:LET GO", "Now the jammer phone. HOLD TAB, point at it, let go, and watch them get lost.", () => g.jamUntil.Value > g.Now,
                () => { g.deliveries.Value = 3; g.phoneReady.Value = 0; Change(Item.Phone, 1); });
            Add("TAB:HOLD|point:POINT AT GUM|TAB:LET GO", "STICKY GUM! Face the stork from a few steps away, then HOLD TAB, point at the gum, let go. It glues postmen down.",
                () => partner.stickyUntil.Value > g.Now,
                () => { Fresh(this); Fresh(partner); partner.stickyUntil.Value = 0; Bring(4); Change(Item.StickyGum, 1); retryAt = Time.time + 6; },
                () => { // missed: another piece
                    if (Time.time < retryAt || item.Value != 0 || Count(Item.StickyGum) > 0) return;
                    retryAt = Time.time + 6; Change(Item.StickyGum, 1);
                });
        }
        Add("TAB:HOLD|point:POINT AT SHOES|TAB:LET GO", "MAGNETIC SHOES! HOLD TAB, point at them, let go. One pair lasts 40 seconds. Get more from your machine.",
            () => ShoesOn, () => { Fresh(this); if (!ShoesOn) Change(Item.Shoes, 1); });
        Add("SPACE:JUMP|wasd:RUN", "Jump next to the wall, then hold W and run along it! SPACE leaps off. The clock on your shoes keeps ticking.",
            () => onWall && ran > 1.5f, () => { shoesUntil.Value = g.Now + ShoeTime; ResetShoes(); VisitWall(); },
            () => { if (!ShoesOn) shoesUntil.Value = g.Now + ShoeTime; });
        Add("A:LEFT|SPACE:JUMP|D:RIGHT", "DOWNTOWN! When a cowboy grabs on, press the key that lights up: A, SPACE or D.",
            () => (saw && !struggle.Value) || Zones.Town(transform.position),
            () => { Fresh(this); Travel("Delivery_4"); Give(this); }, () => saw |= struggle.Value);
        Add("wasd:WALK", "Now get out of downtown. Walk into the glowing EXIT portal.", () => Zones.Town(transform.position),
            () => { if (!Zones.Downtown(transform.position)) Travel("Delivery_4"); });
        Add("wasd:MOVE|SPACE:JUMP", "The Sink! Keep moving so the monster misses, stay on the roofs, reach the EXIT.", () => Zones.Town(transform.position),
            () => { Fresh(this); Travel("UndergroundSpawn"); });
        Add("wasd:RUN", "A GOLDEN PARCEL, 6 points! Run and grab it before anyone else does.", () => carrying.Value && parcel.Value == (int)Parcel.Golden,
            () => { Fresh(this); g.PlaceGolden(Ahead(8) + Vector3.up); });
    }

    // a senpai with a speech bubble, then pictures of exactly what to press
    void TutorialHud(float W) {
        if (!GameMode.Tutorial || lessons == null) return;
        coachStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
        bool over = lesson >= lessons.Count, nice = !over && nextAt > 0;
        Color team = IsPostman ? PostArt.Blue : PostArt.Pink;
        float x = W - 540;
        PostArt.Portrait(new Rect(x + 330, 262 + Mathf.Sin(Time.time * (nice ? 12 : 2.5f)) * (nice ? 7 : 3), 190, 166), !IsPostman);
        var name = new Rect(x, 366, 300, 50);
        PostArt.Fill(name, team); PostArt.Outline(name, 4);
        PostArt.Text(name, IsPostman ? "STORK SENPAI" : "FROG SENPAI", 30, Color.white);
        if (!over) PostArt.Text(new Rect(x, 328, 300, 30), $"LESSON {lesson + 1} / {lessons.Count}", 24, PostArt.Tape);

        var bubble = new Rect(x, 444, 520, 176);
        for (int i = 0; i < 6; i++) PostArt.Fill(new Rect(x + 405 + i * 4, 420 + i * 5, 6 + i * 7, 6), PostArt.Paper); // tail
        PostArt.Fill(bubble, PostArt.Paper); PostArt.Outline(bubble);
        string say = over ? "You are ready for the city, rookie. Make me proud!" : nice ? "NICE ONE! On to the next." : lessons[lesson].text;
        int shown = Mathf.Clamp((int)((Time.time - (nice ? nextAt - 1.5f : lessonAt)) * 70), 0, say.Length); // typed out
        coachStyle.fontSize = 25; coachStyle.normal.textColor = PostArt.Ink;
        GUI.Label(new Rect(bubble.x + 22, bubble.y + 18, bubble.width - 40, bubble.height - 24), over ? say : say.Substring(0, shown), coachStyle);

        var tray = new Rect(x, 632, 520, 150);
        Fill(tray, new Color(.05f, .02f, .13f, .9f));
        Fill(new Rect(tray.x, tray.y, tray.width, 6), team);
        if (!nice) DrawKeys(over ? "ENTER:BACK TO MENU" : lessons[lesson].keys, tray);
        PostArt.Text(new Rect(x, 788, 520, 28), over ? "" : "N: skip lesson     F10: menu", 20, Color.white);
    }
    static float IconWidth(string k) => k == "wasd" ? 150 : k == "look" || k == "point" || k == "lmb" || k == "rmb" ? 80 : k.Length > 1 ? 130 : 66;
    void DrawKeys(string spec, Rect tray) {
        var groups = spec.Split('|');
        float cell = tray.width / groups.Length;
        for (int i = 0; i < groups.Length; i++) {
            var part = groups[i].Split(':');
            string k = part[0]; float mid = tray.x + cell * (i + .5f), y = tray.y + 20, w = IconWidth(k);
            if (k == "wasd") {
                Cap(new Rect(mid - 22, y, 44, 40), "W");
                Cap(new Rect(mid - 72, y + 46, 44, 40), "A"); Cap(new Rect(mid - 22, y + 46, 44, 40), "S"); Cap(new Rect(mid + 28, y + 46, 44, 40), "D");
            } else if (k == "lmb" || k == "rmb" || k == "look" || k == "point") Mouse(mid, y, k);
            else Cap(new Rect(mid - w / 2, y + 14, w, 62), k);
            PostArt.Text(new Rect(mid - cell / 2, tray.yMax - 34, cell, 28), part[1], groups.Length > 2 ? 19 : 23, PostArt.Tape);
        }
    }
    static void Cap(Rect r, string label) {
        float glow = (Mathf.Sin(Time.time * 6) + 1) * 2; // pulses so the eye finds it
        PostArt.Fill(new Rect(r.x - glow, r.y - glow, r.width + glow * 2, r.height + glow * 2), PostArt.Tape);
        PostArt.Fill(r, PostArt.Ink);
        PostArt.Fill(new Rect(r.x + 4, r.y + 3, r.width - 8, r.height - 10), PostArt.Paper);
        PostArt.Text(new Rect(r.x, r.y - 3, r.width, r.height), label, r.height > 50 ? 32 : 26, PostArt.Ink);
    }
    // a mouse with the button to press lit up, or arrows when you only move it
    static void Mouse(float mid, float y, string kind) {
        PostArt.Fill(new Rect(mid - 31, y, 62, 88), PostArt.Ink);
        PostArt.Fill(new Rect(mid - 27, y + 4, 54, 80), PostArt.Paper);
        var lit = Mathf.Repeat(Time.time, .7f) < .45f ? PostArt.Pink : PostArt.Tape;
        if (kind == "lmb") PostArt.Fill(new Rect(mid - 27, y + 4, 26, 34), lit);
        if (kind == "rmb") PostArt.Fill(new Rect(mid + 1, y + 4, 26, 34), lit);
        PostArt.Fill(new Rect(mid - 2, y + 4, 4, 36), PostArt.Ink);
        PostArt.Fill(new Rect(mid - 27, y + 38, 54, 4), PostArt.Ink);
        if (kind == "look" || kind == "point") {
            float slide = Mathf.Sin(Time.time * 4) * 5;
            PostArt.Text(new Rect(mid - 80 - slide, y + 24, 44, 40), "\u25c0", 30, PostArt.Tape);
            PostArt.Text(new Rect(mid + 36 + slide, y + 24, 44, 40), "\u25b6", 30, PostArt.Tape);
        }
    }
}
