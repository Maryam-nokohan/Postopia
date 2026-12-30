using UnityEngine;

// Sketch neon HUD: cards, goal arrow, TAB wheel and the delivery celebration.
public partial class Player {
    float tabAt, helpUntil, partyAt = -10; int wheelHover = -1; string partyTitle, partyPoints, partyNote;
    GoalMarker marker;
    static Font sketchFont;
    static float HudWidth => Screen.width / (Screen.height / 1080f);

    void TextStyle(int size) {
        if (!sketchFont) { // only ask for a font this computer has: a missing one logs a warning for every text, every frame
            var have = Font.GetOSInstalledFontNames();
            string pick = System.Array.Find(new[] { "Ink Free", "Segoe Print", "Comic Sans MS" }, n => System.Array.IndexOf(have, n) >= 0) ?? "Arial";
            sketchFont = Font.CreateDynamicFontFromOSFont(pick, 32);
        }
        text ??= new GUIStyle(GUI.skin.label) { font = sketchFont, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        text.fontSize = size;
    }

    // ---------- hand drawn lines ----------
    static void SketchLine(Vector2 a, Vector2 b, Color c, float width, int seed) {
        int boil = (int)(Time.time * 7) % 3;
        int steps = Mathf.Max(1, (int)(Vector2.Distance(a, b) / 34));
        Vector2 last = a;
        for (int i = 1; i <= steps; i++) {
            int k = seed * 31 + i * 7 + boil * 101;
            var p = Vector2.Lerp(a, b, (float)i / steps) + new Vector2(Rnd(k) - .5f, Rnd(k + 1) - .5f) * 3.5f;
            Stroke(last, p, width * 3.5f, Fade(c, .18f));
            Stroke(last, p, width, c);
            last = p;
        }
    }
    // a filled shape with a double neon outline
    static void SketchShape(Vector2[] p, Color fill, Color line, int seed) {
        for (int i = 1; i < p.Length - 1; i++) Tri(p[0], p[i], p[i + 1], fill);
        for (int i = 0; i < p.Length; i++) {
            SketchLine(p[i], p[(i + 1) % p.Length], line, 3, seed + i);
            SketchLine(p[i], p[(i + 1) % p.Length], Fade(line, .5f), 1.2f, seed + i + 50);
        }
    }
    static Vector2[] Circle(Vector2 c, float r, int sides = 28) {
        var p = new Vector2[sides];
        for (int i = 0; i < sides; i++) p[i] = c + Dir(i * Mathf.PI * 2 / sides) * r;
        return p;
    }
    static bool Painting => Event.current.type == EventType.Repaint;

    void Card(Rect r, string s, Color accent, int size) {
        if (Painting) {
            const float k = 14;
            CxBegin(HudWidth, 1080);
            SketchShape(new Vector2[] { new(r.x + k, r.y), new(r.xMax, r.y), new(r.xMax, r.yMax - k), new(r.xMax - k, r.yMax), new(r.x, r.yMax), new(r.x, r.y + k) },
                new Color(.05f, .02f, .13f, .82f), accent, (int)(r.x + r.y));
            CxEnd();
        }
        Words(r, s, size, Color.white);
    }

    void NeonArrow(Vector2 c, float angle, float W, float H) {
        if (!Painting) return;
        var turn = Quaternion.Euler(0, 0, angle);
        Vector2 P(float x, float y) => c + (Vector2)(turn * new Vector3(x, y));
        CxBegin(W, H);
        for (int i = 0; i < 2; i++) {
            float y = i * 17 - 16; var col = i == 0 ? Cyan : Pink;
            SketchLine(P(-24, y + 17), P(0, y - 4), col, 5, i + 3);
            SketchLine(P(0, y - 4), P(24, y + 17), col, 5, i + 9);
        }
        CxEnd();
    }

    // round button for the inventory; the ring around the crosshair is the sling reloading
    void TabBadge(float W, float H) {
        var c = new Vector2(W / 2, H - 78);
        int things = 0; foreach (var i in Owned()) things += Count(i);
        if (Painting) {
            CxBegin(W, H);
            SketchShape(Circle(c, 44), new Color(.05f, .02f, .13f, .85f), things > 0 ? Cyan : new Color(.4f, .35f, .6f), 4);
            if (things > 0) SketchShape(Circle(c + new Vector2(36, -32), 17, 16), Pink, Color.white, 8);
            float wait = stoneReady - Time.time;
            if (!IsPostman && wait > 0)
                for (int i = 0; i < 16; i++)
                    if (i > wait * 4) Stroke(new Vector2(W / 2, H / 2) + Dir(i * .3927f) * 20, new Vector2(W / 2, H / 2) + Dir(i * .3927f + .25f) * 20, 4, Gold);
            CxEnd();
        }
        Words(new Rect(c.x - 44, c.y - 22, 88, 44), "TAB", 26, Color.white);
        if (things > 0) Words(new Rect(c.x + 14, c.y - 54, 44, 44), things.ToString(), 21, Color.white);
    }

    void BagHud(float mid, float H) {
        if (!bagOpen) return;
        var list = Owned(); int n = list.Count;
        var c = new Vector2(mid, H / 2);
        var e = Event.current;
        var m = e.mousePosition - c;
        float step = Mathf.PI * 2 / Mathf.Max(1, n), start = -Mathf.PI / 2;
        wheelHover = n > 0 && m.magnitude > 90 && m.magnitude < 420
            ? (int)(Mathf.Repeat(Mathf.Atan2(m.y, m.x) - start + step / 2, Mathf.PI * 2) / step) % n : -1;
        float open = Mathf.SmoothStep(.6f, 1, (Time.time - tabAt) * 8);
        if (Painting) {
            CxBegin(HudWidth, H);
            Quad(Vector2.zero, new(HudWidth, 0), new(HudWidth, H), new(0, H), new Color(.02f, 0, .08f, .55f));
            for (int i = 0; i < n; i++) {
                bool on = i == wheelHover;
                float from = start - step / 2 + i * step + .025f, to = from + step - .05f, inR = 95 * open, outR = (on ? 310 : 285) * open;
                var tint = Brands.Tint(list[i]);
                const int parts = 14;
                for (int k = 0; k < parts; k++) {
                    var a = Dir(Mathf.Lerp(from, to, (float)k / parts)); var b = Dir(Mathf.Lerp(from, to, (k + 1f) / parts));
                    Quad(c + a * inR, c + a * outR, c + b * outR, c + b * inR, on ? Color.Lerp(new Color(.08f, .03f, .18f, .95f), tint, .4f) : new Color(.06f, .02f, .15f, .9f));
                    SketchLine(c + a * outR, c + b * outR, on ? Color.white : tint, on ? 6 : 3, i * 20 + k);
                    SketchLine(c + a * inR, c + b * inR, tint, 2, i * 20 + k + 9);
                }
                SketchLine(c + Dir(from) * inR, c + Dir(from) * outR, tint, 3, i + 70);
                SketchLine(c + Dir(to) * inR, c + Dir(to) * outR, tint, 3, i + 80);
            }
            SketchShape(Circle(c, 80 * open), new Color(.05f, .02f, .13f, .95f), Cyan, 90);
            CxEnd();
        }
        for (int i = 0; i < n; i++) {
            var at = c + Dir(start + i * step) * 195 * open;
            Words(new Rect(at.x - 90, at.y - 28, 180, 34), Brands.Name(list[i]), 22, i == wheelHover ? Gold : Color.white);
            Words(new Rect(at.x - 90, at.y + 6, 180, 28), $"x{Count(list[i])}   [{i + 1}]", 18, Color.white);
        }
        Words(new Rect(c.x - 75, c.y - 40, 150, 80), n == 0 ? "empty" : wheelHover >= 0 ? "USE" : "cancel", 26, wheelHover >= 0 ? Gold : Color.white);
        if (wheelHover >= 0) Words(new Rect(c.x - 350, c.y + 325, 700, 70), Brands.Hint(list[wheelHover]), 24, Color.white);
        if (e.type == EventType.MouseDown && e.button == 0) {
            e.Use();
            if (wheelHover >= 0) UseFromBag(list[wheelHover]); else SetBag(false);
        }
    }

    // ---------- delivery celebration ----------
    bool Celebrate(string s) {
        bool delivered = s.StartsWith("DELIVERED"), stashed = s.StartsWith("Stashed");
        if (!delivered && !stashed) return false;
        var points = System.Text.RegularExpressions.Regex.Match(s, @"\+(\d+)");
        var streakText = System.Text.RegularExpressions.Regex.Match(s, @"Streak x(\d+)");
        partyTitle = delivered ? "DELIVERED!" : "STASHED!";
        partyPoints = "+" + points.Groups[1].Value;
        partyNote = streakText.Success && streakText.Groups[1].Value != "1" ? "STREAK x" + streakText.Groups[1].Value : "";
        partyAt = Time.time; msgUntil = 0;
        myRuns++; myPoints += int.TryParse(points.Groups[1].Value, out int got) ? got : 0;
        if (marker) marker.Burst();
        return true;
    }
    void CelebrateHud(float W, float H) {
        float age = Time.time - partyAt;
        if (age > 2.4f) return;
        var c = new Vector2(W / 2, H * .3f);
        float pop = age < .25f ? Mathf.Lerp(.3f, 1.15f, age / .25f) : Mathf.Lerp(1.15f, 1, (age - .25f) * 6);
        float fade = Mathf.Clamp01((2.4f - age) * 2.5f);
        if (Painting) {
            CxBegin(W, H);
            for (int i = 0; i < 46; i++) { // neon confetti
                var d = Dir(i * 2.39996f);
                var p = c + d * (260 + Rnd(i) * 420) * (1 - Mathf.Exp(-age * 4)) + Vector2.up * age * age * 90;
                var col = i % 3 == 0 ? Cyan : i % 3 == 1 ? Pink : Gold;
                SketchLine(p, p + d * (14 + Rnd(i + 5) * 26), Fade(col, fade), 5, i);
            }
            SketchShape(new Vector2[] { c + new Vector2(-300, -62) * pop, c + new Vector2(318, -82) * pop, c + new Vector2(296, 68) * pop, c + new Vector2(-322, 82) * pop },
                new Color(.05f, .02f, .13f, .9f * fade), Fade(partyTitle[0] == 'D' ? Cyan : Pink, fade), 11);
            CxEnd();
        }
        Words(new Rect(c.x - 350, c.y - 65, 700, 130), partyTitle, (int)(84 * pop), Fade(Color.white, fade));
        Words(new Rect(c.x - 200, c.y + 85, 400, 90), partyPoints, (int)(62 * pop), Fade(Gold, fade));
        if (partyNote != "") Words(new Rect(c.x - 250, c.y + 165, 500, 50), partyNote, 32, Fade(Pink, fade));
    }

    // ---------- the marker on your goal; it exists only on your own screen ----------
    void GoalArt() {
        if (!marker) { marker = new GameObject("GoalMarker").AddComponent<GoalMarker>(); marker.owner = this; }
        string name = Zones.Exit(transform.position) ?? GoalMark;
        bool show = name != null && Game.I.running.Value && !intro && !Jammed;
        Color color = name == "Garage" ? new Color(1, .25f, .45f) : name == "PostOffice" ? new Color(.25f, .65f, 1)
            : name == Zones.Exit(transform.position) ? new Color(.75f, .4f, 1) : new Color(.2f, 1, .65f);
        var at = show ? Globe.Near(transform.position, Game.Mark(name)) : Vector3.zero;
        marker.Set(show, at, color);
    }
}
