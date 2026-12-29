using UnityEngine;

// Comic / manga screen effects. Visual only.
public partial class Player {
    int lastHacked; float nextHackCheck, boostAt = -10, hackAt = -10;
    float goneAt = -10;
    bool cxBoosting, cxHacking;
    PvTSpeedBlur speedBlur;
    static Material cxMat;
    static GUIStyle cxStyle;

    static readonly Color Cyan = new(.15f, .9f, 1), Pink = new(1, .1f, .5f), Gold = new(1, .85f, .1f),
                          Ink = new(.05f, .02f, .1f), Acid = new(.4f, 1, .5f);

    // Lite settings: raise these for more punch
    static readonly float Amount = .35f, TextScale = .6f; static readonly bool Extras = false;

    static float Rnd(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1);
    static Vector2 Dir(float a) => new(Mathf.Cos(a), Mathf.Sin(a));
    static Color Fade(Color c, float a) { c.a *= a; return c; }

    // ---------- shapes (drawn in the same W x H space as your HUD) ----------
    static void CxBegin(float W, float H) {
        if (!cxMat) {
            cxMat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            cxMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            cxMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            cxMat.SetInt("_Cull", 0);
            cxMat.SetInt("_ZWrite", 0);
        }
        cxMat.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, W, H, 0);
        GL.Begin(GL.TRIANGLES);
    }
    static void CxEnd() { GL.End(); GL.PopMatrix(); }
    static void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) { GL.Color(col); GL.Vertex(a); GL.Vertex(b); GL.Vertex(c); }
    static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }
    static void Stroke(Vector2 a, Vector2 b, float w, Color col) {
        var n = new Vector2(a.y - b.y, b.x - a.x).normalized * w / 2;
        Quad(a + n, b + n, b - n, a - n, col);
    }
    static void Star(Vector2 c, float rx, float ry, int points, int seed, Color col) {
        Vector2 P(int i) {
            float a = i * Mathf.PI / points, k = i % 2 == 0 ? 1 + Rnd(seed + i) * .3f : .68f;
            return c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry) * k;
        }
        for (int i = 0; i < points * 2; i++) Tri(c, P(i), P((i + 1) % (points * 2)), col);
    }
    // manga focus lines: sharp wedges from the screen border toward the centre
    static void FocusLines(float W, float H, int count, Color col, int frame) {
        count = Mathf.RoundToInt(count * Amount); col.a *= .65f;
        var mid = new Vector2(W / 2, H / 2);
        float far = mid.magnitude * 1.05f;
        for (int i = 0; i < count; i++) {
            int s = frame * 131 + i * 7;
            float a = (i + Rnd(s)) / count * Mathf.PI * 2;
            var d = Dir(a); var side = new Vector2(-d.y, d.x) * (4 + Rnd(s + 1) * 16);
            Tri(mid + d * far + side, mid + d * far - side, mid + d * far * (.42f + Rnd(s + 2) * .3f), col);
        }
    }
    // halftone dots, large in the corners and vanishing toward the middle
    static void Halftone(float W, float H, Color col) {
        if (!Extras) return;
        for (int y = 0; y * 26 <= H; y++)
            for (int x = 0; x * 26 <= W; x++) {
                var p = new Vector2(x * 26 + (y % 2) * 13, y * 26);
                float d = new Vector2(p.x / W * 2 - 1, p.y / H * 2 - 1).magnitude;
                float r = Mathf.Clamp01((d - .95f) / .45f) * 11;
                if (r < 1) continue;
                for (int k = 0; k < 6; k++) Tri(p, p + Dir(k * 1.047f) * r, p + Dir((k + 1) * 1.047f) * r, col);
            }
    }
    static void Bolt(Vector2 from, Vector2 to, int seed, Color col) {
        var prev = from;
        for (int i = 1; i <= 7; i++) {
            var next = Vector2.Lerp(from, to, i / 7f) + new Vector2(Rnd(seed + i) - .5f, Rnd(seed + i + 9) - .5f) * 110;
            Stroke(prev, next, 16 - i * 1.6f, Ink); Stroke(prev, next, 9 - i, col);
            prev = next;
        }
    }

    // big tilted lettering with a thick ink outline and a colour shadow
    static void Shout(Vector2 at, string text, float size, Color fill, Color shadow, float tilt) {
        cxStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic, wordWrap = false, clipping = TextClipping.Overflow };
        size *= TextScale;
        cxStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(tilt, at);
        var r = new Rect(at.x - 600, at.y - size, 1200, size * 2);
        void Draw(float dx, float dy, Color c) {
            cxStyle.normal.textColor = c;
            GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, cxStyle);
        }
        float o = Mathf.Max(3, size * .07f);
        Draw(o * 2.2f, o * 2.2f, shadow);
        for (int i = 0; i < 12; i++) Draw(Mathf.Cos(i * .524f) * o, Mathf.Sin(i * .524f) * o, Ink);
        Draw(0, 0, fill);
        GUI.matrix = m;
    }
    // overshoot "pop" for anything that just appeared
    static float Pop(float age) => age < .12f ? Mathf.Lerp(.3f, 1.35f, age / .12f) : Mathf.Lerp(1.35f, 1, (age - .12f) / .15f);

    // ---------- drawn by PvTFxOverlay below, on top of your HUD ----------
    public static Player LocalForFx() {
        foreach (var p in FindObjectsByType<Player>(FindObjectsSortMode.None)) if (p.IsSpawned && p.IsLocal) return p;
        return null;
    }
    public void DrawFx() {
        var g = Game.I;
        if (!g || !IsSpawned || !g.running.Value) return;
        var old = GUI.matrix;
        float k = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
        FxHud(Screen.width / k, 1080);
        GUI.matrix = old;
    }
    void FxHud(float W, float H) {
        var g = Game.I; float mid = W / 2;
        if (g.running.Value) SpeedLines(W, H);

        bool boost = Fast && g.running.Value;
        if (boost && !cxBoosting) boostAt = Time.time;
        cxBoosting = boost;
        if (boost) BoostScreen(W, H);

        if (Shielded) Edge(W, H, new Color(1, .45f, .8f, .6f));
        if (stickyUntil.Value > g.Now) {
            Edge(W, H, new Color(.3f, .9f, .4f, .85f));
            for (int i = 0; i < 14; i++) Box(new Rect(Mathf.Repeat(i * 397, W), H - 60 - Mathf.Repeat(i * 71, 130), 60 + i % 4 * 25, 40 + i % 3 * 20), new Color(.3f, .9f, .5f, .55f), 40);
            Shout(new Vector2(mid, H / 2 + 190), "SPLAT!", 70, Acid, Ink, -6);
        }

        bool hack = Jammed;
        if (hack && !cxHacking) hackAt = Time.time;
        cxHacking = hack;
        if (hack) HackedScreen(W, H);

        if (!IsPostman && g.running.Value) WatchHacks();
        if (Time.time - goneAt < 3.5f) HackGone(W, H, Time.time - goneAt);

        if (Time.time < flashUntilFx) { var c = flashColour; c.a = (flashUntilFx - Time.time) * 1.6f; Edge(W, H, c); }
        if (Time.time < bigUntil && !boost)
            Shout(new Vector2(mid, H / 2 - 220), big, 60 * Pop(1.8f - (bigUntil - Time.time)), flashColour, Ink, -4);
    }

    void BoostScreen(float W, float H) {
        float age = Time.time - boostAt;
        float left = (float)System.Math.Max(0, fastUntil.Value - Game.I.Now);
        if (cam) {
            if (!speedBlur && !cam.TryGetComponent(out speedBlur)) speedBlur = cam.gameObject.AddComponent<PvTSpeedBlur>();
            speedBlur.until = Time.time + .1f;
        }
        int frame = (int)(Time.time * 14); // stepped, like hand-drawn animation
        if (Event.current.type == EventType.Repaint) {
            CxBegin(W, H);
            Halftone(W, H, Fade(Cyan, .75f));
            FocusLines(W, H, 70, new Color(1, 1, 1, .9f), frame);
            FocusLines(W, H, 36, Fade(Cyan, .85f), frame + 50);
            FocusLines(W, H, 22, Fade(Ink, .8f), frame + 99);
            if (Extras && age < .18f) Quad(Vector2.zero, new(W, 0), new(W, H), new(0, H), new Color(1, 1, 1, 1 - age / .18f));
            float x = W / 2 - 220, y = H - 225;
            Quad(new(x - 14, y - 8), new(x + 470, y - 8), new(x + 442, y + 34), new(x - 42, y + 34), Ink);
            for (int i = 0; i < 16; i++)
                if (i < left / 8 * 16) Quad(new(x + i * 28 + 14, y), new(x + i * 28 + 36, y), new(x + i * 28 + 22, y + 26), new(x + i * 28, y + 26), i % 2 == 0 ? Cyan : Color.white);
            if (Extras && age < 1.2f) Star(new(W * .25f, H * .32f), 210 * Pop(age), 120 * Pop(age), 14, 3, Gold);
            CxEnd();
        }
        if (Extras && age < 1.2f) Shout(new(W * .25f, H * .32f), "ZOOOM!!", 82 * Pop(age), Color.white, Pink, -14);
        Shout(new(W / 2, H - 265), $"OVERDRIVE  {left:0.0}", 40, Gold, Pink, -3);
    }

    void HackedScreen(float W, float H) {
        float age = Time.time - hackAt;
        int frame = (int)(Time.time * 10);
        var centre = new Vector2(W / 2, H * .28f);
        if (Event.current.type == EventType.Repaint) {
            CxBegin(W, H);
            Halftone(W, H, Fade(Pink, .85f));
            // paint splats in the corners
            for (int i = 0; Extras && i < 4; i++) {
                var p = new Vector2(i % 2 * W, i / 2 * H);
                Star(p, 200, 170, 13, i * 40 + frame % 3, Fade(Ink, .9f));
                Star(p, 150, 125, 11, i * 70 + frame % 3, Fade(Pink, .9f));
            }
            if (Extras) Bolt(new(0, H * .2f), new(W * .34f, H * .48f), frame, Cyan);
            if (Extras) Bolt(new(W, H * .75f), new(W * .68f, H * .52f), frame + 30, Pink);
            for (int i = 0; i < (age < 1.2f ? 8 : 2); i++) { // torn glitch strips
                float x = Rnd(frame * 17 + i) * W, y = Rnd(frame * 31 + i) * H, w = 80 + Rnd(i + frame) * 320, h = 4 + Rnd(i * 3 + frame) * 22;
                Quad(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), Fade(i % 2 == 0 ? Pink : Cyan, .7f));
            }
            if (age < 2.2f) {
                Star(centre, 340 * Pop(age), 85 * Pop(age), 22, frame % 2, Ink);
                Star(centre, 310 * Pop(age), 70 * Pop(age), 22, frame % 2, Pink);
            }
            var map = new Vector2(W - 134, 132);
            Star(map, 135, 135, 18, 5, Ink);
            Stroke(map + new Vector2(-80, -80), map + new Vector2(80, 80), 18, Pink);
            Stroke(map + new Vector2(80, -80), map + new Vector2(-80, 80), 18, Pink);
            CxEnd();
        }
        Shout(new(W - 134, 132), "NO SIGNAL", 34, Color.white, Cyan, -10);
        Shout(new(220, 55), $"??? {Scramble(8)}", 34, Cyan, Pink, 2);
        if (age < 2.2f) {
            float j = age < 1 ? Mathf.Sin(Time.time * 70) * 9 : 0;
            Shout(centre + new Vector2(j, 0), "SYSTEM HACKED!", 78 * Pop(age), Color.white, Cyan, -5);
            if (Extras) Shout(new(W * .78f, H * .62f), "BZZZT!", 70, Gold, Pink, 14);
        } else {
            Shout(centre, laptopOut ? "REBOOTING..." : "HOLD [Q] TO UN-HACK!", 46 + Mathf.Sin(Time.time * 9) * 4, Gold, Pink, -3);
        }
        if (!laptopOut) return;
        float done = Mathf.Clamp01(laptopTime / (OpenTime + HackTime));
        if (Event.current.type == EventType.Repaint) {
            CxBegin(W, H);
            Quad(new(30, 250), new(440, 270), new(425, 600), new(20, 580), Ink);
            Quad(new(45, 535), new(45 + 360 * done, 537), new(40 + 360 * done, 565), new(40, 563), Acid);
            CxEnd();
        }
        string[] cmds = { "trace thief.phone", "bypass firewall", "decrypt map", "reboot gps", "kill jammer.exe", "patch postnet" };
        for (int i = 0; i < 6; i++) Words(new Rect(40, 280 + i * 38, 380, 32), $"> {cmds[((int)(Time.time * 6) + i) % cmds.Length]}", 22, Acid);
        Shout(new(230, 620), $"{done * 100:0}%", 48, Acid, Ink, -4);
    }

    void WatchHacks() {
        if (Time.time < nextHackCheck) return;
        nextHackCheck = Time.time + .2f;
        int now = 0;
        foreach (var p in FindObjectsByType<Player>(FindObjectsSortMode.None)) if (p.IsPostman && p.hacked.Value) now++;
        if (now < lastHacked) goneAt = Time.time;
        lastHacked = now;
    }

    // thieves: a full comic panel, a sketched laptop getting slashed
    void HackGone(float W, float H, float t) {
        var c = new Vector2(W / 2, H * .42f);
        float k = Pop(t) * .65f;
        if (Event.current.type == EventType.Repaint) {
            CxBegin(W, H);
            Halftone(W, H, Fade(Gold, .8f));
            FocusLines(W, H, 60, Fade(Ink, .85f), (int)(Time.time * 8));
            Star(c, 440 * k, 270 * k, 20, 11, Ink);
            Star(c, 410 * k, 245 * k, 20, 11, Gold);
            float w = 190 * k, h = 140 * k;
            Quad(c + new Vector2(-w, -h), c + new Vector2(w, -h - 12), c + new Vector2(w - 8, h), c + new Vector2(-w + 10, h - 6), Color.white);
            float[][] s = {
                new float[] { -80,-80, 80,-76, 76,30, -82,34, -80,-80 },
                new float[] { -82,34, -118,72, 116,70, 76,30 },
                new float[] { -44,-48, -18,-24 }, new float[] { -18,-48, -44,-24 },
                new float[] { 18,-48, 44,-24 }, new float[] { 44,-48, 18,-24 },
                new float[] { -34,12, -14,-4, 4,10, 22,-4, 36,10 },
                new float[] { -170,-115, 172,100 }, new float[] { 168,-125, -175,105 },
            };
            float drawn = Mathf.Max(0, t - .2f) * 9;
            for (int i = 0; i < s.Length && i < drawn; i++) {
                float reveal = Mathf.Clamp01(drawn - i) * (s[i].Length / 2 - 1);
                for (int n = 0; n < reveal; n++) {
                    var a = c + new Vector2(s[i][n * 2], s[i][n * 2 + 1]) * .65f;
                    var b = c + new Vector2(s[i][n * 2 + 2], s[i][n * 2 + 3]) * .65f;
                    Stroke(a, Vector2.Lerp(a, b, reveal - n), i >= 7 ? 22 : 7, i >= 7 ? Pink : Ink);
                }
            }
            CxEnd();
        }
        if (Extras && t > .9f) Shout(new(c.x + 260, c.y - 190), "SNAP!", 74 * Pop(t - .9f), Color.white, Pink, 16);
        if (t > 1.1f) Shout(new(c.x, c.y + 150), "YOUR HACK IS GONE!", 66 * Pop(t - 1.1f), Color.white, Pink, -5);
    }
}

// Creates itself when the game starts; nothing to add in the scene.
public class PvTFxOverlay : MonoBehaviour {
    Player me; float nextFind;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("Screen Effects", typeof(PvTFxOverlay)));

    void Update() {
        if (!me && Time.unscaledTime > nextFind) { nextFind = Time.unscaledTime + .5f; me = Player.LocalForFx(); }
    }
    void OnGUI() {
        GUI.depth = -10; // above the HUD
        if (me) me.DrawFx();
    }
}
