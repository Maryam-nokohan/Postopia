using UnityEngine;
// Simple HUD, minimap and full map (M).
public partial class Player {
    Camera map; GlitchFx glitch; GUIStyle text;
    void SetupView() {
        var far = new float[32]; far[8] = 130;
        cam.layerCullDistances = far; cam.layerCullSpherical = true;
        glitch = cam.gameObject.AddComponent<GlitchFx>();
    }
    void WarpFx() { if (glitch) glitch.warp = 1; }
    string GoalMark => IsPostman ? (carrying.Value ? "Delivery_" + Game.I.target.Value : "PostOffice") : carrying.Value ? "Garage" : null;
    Vector3 GoalPos {
        get {
            if (transform.position.y < -5) return Game.Mark("UndergroundExit");
            if (GoalMark != null) return Game.Mark(GoalMark);
            if (FindLoose(out var drop)) return drop;
            var best = Game.Mark("PostOffice"); float near = float.MaxValue; // nearest postman you can actually attack
            foreach (var p in FindObjectsOfType<Player>()) {
                if (!p.IsPostman || !p.carrying.Value || p.Safe) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < near) { near = d; best = p.transform.position; }
            }
            return best;
        }
    }
    string Goal => transform.position.y < -5 ? "Find the exit" : IsPostman ? (carrying.Value ? $"Deliver {ParcelName(parcel.Value)}  (+{DeliveryPoints(parcel.Value)})" : "Pick up a package at the Post Office")
        : carrying.Value ? "Run to your Garage" : "Stone a postman, then tongue the package";
    void OnDisable() { if (map) { Destroy(map.gameObject); CloseMapAll(); } OnDisableHazards(); }

    static void Fill(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
    void Card(Rect r, string s, Color accent, int size) {
        Fill(r, new Color(.05f, .03f, .1f, .82f)); Fill(new Rect(r.x, r.y, 6, r.height), accent);
        text ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        text.fontSize = size; text.normal.textColor = Color.white; GUI.Label(r, s, text);
    }
    void Dot(Vector3 world, Color c) {
        var p = map.WorldToScreenPoint(world);
        if (!map.pixelRect.Contains(p)) return;
        float s = Screen.height / 1080f;
        Fill(new Rect(p.x / s - 9, (Screen.height - p.y) / s - 9, 18, 18), Color.black);
        Fill(new Rect(p.x / s - 6, (Screen.height - p.y) / s - 6, 12, 12), c);
    }
    // opponents you can see: everyone on the small map, otherwise the carrier or traced thieves
    bool Spotted(Player p) => p.IsPostman != IsPostman && (Arena.Small || p.carrying.Value || (Tracking && !p.IsPostman));
    // a label over an opponent, pinned to the screen edge when they are out of view
    void Marker(Player p, float W, float H) {
        var v = cam.WorldToViewportPoint(p.transform.position + Vector3.up * 1.4f);
        if (v.z < 0) { v.x = v.x > .5f ? 0 : 1; v.y = .5f; }
        var r = new Rect(Mathf.Clamp(v.x * W - 80, 10, W - 170), Mathf.Clamp((1 - v.y) * H - 20, 230, H - 280), 160, 36);
        string who = p.carrying.Value ? "PACKAGE" : p.IsPostman ? "POSTMAN" : "THIEF";
        Card(r, $"{who}  {Vector3.Distance(transform.position, p.transform.position):0} m", p.carrying.Value ? Color.yellow : Color.red, 18);
    }
    // package prompts, safety timer and rush hour
    void TheftHud(float mid, float H) {
        var g = Game.I;
        if (!g.running.Value) return;
        if (g.Rush) Card(new Rect(mid - 150, 92, 300, 40), "RUSH HOUR  x2", new Color(1, .5f, .1f), 24);
        if (Safe) Card(new Rect(mid - 200, H - 190, 400, 46), $"UNTOUCHABLE  {safeUntilTime.Value - g.Now:0} s", new Color(.25f, .9f, .5f), 24);
        if (IsPostman && streak.Value > 0) Card(new Rect(18, H - 300, 250, 52), $"STREAK x{streak.Value}", new Color(1, .82f, .2f), 22);
        if (Dizzy) {
            Box(new Rect(0, 0, mid * 2, H), new Color(.6f, .3f, 1, .45f + Mathf.Sin(Time.time * 8) * .15f), 0, 22);
            Words(new Rect(mid - 200, H / 2 - 190, 400, 60), "DIZZY!", 46, new Color(1, .85f, .2f));
        }
        if (Incoming()) Words(new Rect(mid - 350, H / 2 - 120, 700, 80), "DODGE!  JUMP!", 64, new Color(1, .35f, .3f));
        if (FindLoose(out var drop)) Card(new Rect(mid - 230, 140, 460, 34), $"PACKAGE LOOSE  {Vector3.Distance(transform.position, drop):0} m  -  GRAB IT!", new Color(.6f, 1, .1f), 20);
        if (carrying.Value) return;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.IsPostman == IsPostman || !p.carrying.Value) continue;
            var to = p.transform.position - transform.position;
            if (!IsPostman && CanTongue(p) && to.magnitude <= TongueRange && Vector3.Angle(Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up)) < TongueAim)
                Card(new Rect(mid - 230, H / 2 + 100, 460, 60), "E: TONGUE GRAB!", new Color(1, .35f, .55f), 30);
            else if (IsPostman && !p.Safe && to.magnitude <= 11)
                Card(new Rect(mid - 230, H / 2 + 100, 460, 60), "AIM + E: PECK!", new Color(1, .82f, .2f), 30);
        }
    }
    void OnGUI() {
        var g = Game.I;
        if (!IsLocal || !g || !cam) return;
        if (paused) { PauseGui(); return; }
        float s = Screen.height / 1080f, W = Screen.width / s, H = 1080, mid = W / 2;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        if (intro) { mapOpen = false; Card(new Rect(mid - 340, H - 130, 680, 60), $"Deliver the {Brands.Drink}... the thieves are ready!", Brands.Tint(Item.None), 26); return; }
        Color team = IsPostman ? new Color(.25f, .65f, 1) : new Color(1, .3f, .35f);
        if (struggle.Value) { StruggleHud(W, H); return; }
        if (InTongueFight) { TongueHud(W, H); return; }
        if (mapOpen) { DrawFullMap(); return; }
        if (!Jammed) { Dot(GoalPos, Color.green); Dot(transform.position, Color.white); }
        Player closest = null; // label only the nearest carrier, so the screen stays clean
        if (!Jammed) foreach (var p in FindObjectsOfType<Player>()) if (Spotted(p)) {
            Dot(p.transform.position, Color.red);
            if (p.carrying.Value && (!closest || Vector3.Distance(transform.position, p.transform.position) < Vector3.Distance(transform.position, closest.transform.position))) closest = p;
        }
        if (Vision) VisionHud(mid, W, H);
        else if (closest) Marker(closest, W, H);
        if (!Jammed && FindLoose(out var lost)) Dot(lost, Color.yellow);
        if (!Jammed && g.portalOn.Value) Dot(g.portalPos.Value, Color.magenta);
        if (flag.HasValue && !Jammed) {
            Dot(flag.Value, Color.yellow);
            var next = route.Count > 1 ? route[1] : flag.Value;
            var way = next - transform.position; way.y = 0;
            Card(new Rect(18, 100, 430, 58), $"FLAG: {flagName}  {Flat(flag.Value - transform.position):0} m\n{routeHint}", Color.yellow, 18);
            var keep = GUI.matrix; GUIUtility.RotateAroundPivot(Vector3.SignedAngle(transform.forward, way, Vector3.up), new Vector2(mid + 140, 140) * s);
            for (int i = 0; i < 10; i++) Fill(new Rect(mid + 140 - i * 2.2f, 120 + i * 2.2f, i * 4.4f + 2, 3), Color.yellow);
            Fill(new Rect(mid + 135, 142, 10, 18), Color.yellow);
            GUI.matrix = keep;
        }

        double left = g.running.Value ? System.Math.Max(0, g.endTime.Value - g.Now) : 0;
        Card(new Rect(mid - 250, 14, 160, 60), $"POST  {g.postScore.Value}", new Color(.25f, .65f, 1), 28);
        Card(new Rect(mid - 82, 14, 164, 70), $"{(int)left / 60}:{(int)left % 60:00}", Color.white, 36);
        Card(new Rect(mid + 90, 14, 160, 60), $"THIEF  {g.thiefScore.Value}", new Color(1, .3f, .35f), 28);
        if (!Jammed) {
        Card(new Rect(18, 18, 430, 74), $"{Goal}\n{Vector3.Distance(transform.position, GoalPos):0} m", team, 20);
        // arrow to the goal
        var to = GoalPos - transform.position; to.y = 0;
        float angle = Vector3.SignedAngle(transform.forward, to, Vector3.up);
        var old = GUI.matrix; GUIUtility.RotateAroundPivot(angle, new Vector2(mid, 140) * s);
        for (int i = 0; i < 12; i++) Fill(new Rect(mid - i * 2.5f, 116 + i * 2.5f, i * 5 + 2, 3), Color.green);
        Fill(new Rect(mid - 6, 144, 12, 20), Color.green);
        GUI.matrix = old;
        }
        GadgetHud(mid, H);
        TheftHud(mid, H);
        StruggleResult(W);

        if (Time.time < msgUntil) Card(new Rect(mid - 340, 180, 680, 54), msg, Color.yellow, 24);
        int things = 0; foreach (var i in Owned()) things += Count(i);
        string hand = (IsPostman ? "" : Time.time >= stoneReady ? "SLINGSHOT: CLICK\n" : $"Reloading {stoneReady - Time.time:0}\n") + $"TAB: inventory ({things})";
        var card = new Rect(mid - 210, H - 130, 420, 100);
        Card(card, hand, Brands.Tint(Item.None), 22);
        var logo = carrying.Value && parcel.Value != (int)Parcel.Chips ? Brands.Logo(Item.None) : null;
        if (logo) GUI.DrawTexture(new Rect(card.xMax + 12, card.y, 100, 100), logo, ScaleMode.ScaleToFit);
        Card(new Rect(18, H - 90, 250, 60), IsPostman ? "E: PECK LUNGE   G: throw" : "E: tongue   G: throw", team, 18);
        if (!g.running.Value) {
            int a = g.postScore.Value, b = g.thiefScore.Value;
            string result = g.endTime.Value == 0 ? "WAITING FOR PLAYERS" : a > b ? "POSTMEN WIN" : b > a ? "THIEVES WIN" : "DRAW";
            Card(new Rect(mid - 300, H / 2 - 120, 600, 90), result, team, 40);
            Card(new Rect(mid - 300, H / 2 - 22, 600, 70), (IsServer ? "ENTER: play again    ESC: lobby" : "Waiting for the host    ESC: menu") + (brandUses > 0 ? $"\nGadgets you used: {brandUses}" : ""), team, 20);
        }
        Fill(new Rect(mid - 2, H / 2 - 9, 4, 18), Color.white); Fill(new Rect(mid - 9, H / 2 - 2, 18, 4), Color.white);
        BagHud(mid, H);
    }
}
