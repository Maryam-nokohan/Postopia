using UnityEngine;
// The Postopia poster look for in-game screens: cream paper, rough ink, yellow highlighter, halftone.
public static class PostArt {
    public const float W = 1672, H = 941; // same canvas as the main menu
    public static readonly Color Ink = new Color32(17, 16, 24, 255), Paper = new Color32(255, 244, 226, 255),
        Tape = new Color32(249, 248, 10, 255), Blue = new Color32(21, 84, 206, 255), Pink = new Color32(243, 36, 99, 255),
        Box = new Color32(196, 126, 62, 255);
    static Texture2D poster, dots;
    static Font font;
    static GUIStyle style;

    static void Load() {
        if (!poster) {
            poster = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var file = Resources.Load<TextAsset>("PostopiaPoster"); if (file) poster.LoadImage(file.bytes);
        }
        if (!dots) {
            dots = new Texture2D(12, 12, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++)
                dots.SetPixel(x, y, new Color(1, 1, 1, new Vector2(x - 6, y - 6).magnitude < 2.6f ? 1 : 0));
            dots.Apply();
        }
        if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 48);
    }
    static float Noise(float n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.55f, 1);

    public static void Fill(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
    public static void Halftone(Rect r, Color c) {
        Load(); var old = GUI.color; GUI.color = c;
        GUI.DrawTextureWithTexCoords(r, dots, new Rect(0, 0, r.width / 12, r.height / 12)); GUI.color = old;
    }
    // call first: paints the whole screen, then switches to the 1672 x 941 canvas
    public static void Begin(Color wash) {
        Load();
        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), wash);
        float s = Mathf.Min(Screen.width / W, Screen.height / H);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - W * s) / 2, (Screen.height - H * s) / 2, 0), Quaternion.identity, new Vector3(s, s, 1));
    }
    // where a point in the lobby appears on the 1672 x 941 canvas
    public static Vector2 ToCanvas(Camera cam, Vector3 world) {
        var v = cam.WorldToViewportPoint(world);
        float s = Mathf.Min(Screen.width / W, Screen.height / H);
        return new Vector2((v.x * Screen.width - (Screen.width - W * s) / 2) / s, ((1 - v.y) * Screen.height - (Screen.height - H * s) / 2) / s);
    }
    static void Turned(Rect r, float degrees, System.Action draw) {
        var old = GUI.matrix; var p = (Vector3)r.center;
        GUI.matrix = old * Matrix4x4.TRS(p, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.Translate(-p);
        draw(); GUI.matrix = old;
    }
    // uneven pen strokes round a rectangle
    public static void Outline(Rect r, float thick = 5) {
        for (float x = r.x; x < r.xMax; x += 18) {
            float w = Mathf.Min(20, r.xMax - x);
            Fill(new Rect(x, r.y - Noise(x + r.y) * 3, w, thick + Noise(x) * 2), Ink);
            Fill(new Rect(x, r.yMax - thick + Noise(x + r.yMax) * 3, w, thick + Noise(x + 7) * 2), Ink);
        }
        for (float y = r.y; y < r.yMax; y += 18) {
            float h = Mathf.Min(20, r.yMax - y);
            Fill(new Rect(r.x - Noise(y + r.x) * 3, y, thick + Noise(y) * 2, h), Ink);
            Fill(new Rect(r.xMax - thick + Noise(y + r.xMax) * 3, y, thick + Noise(y + 3) * 2, h), Ink);
        }
    }
    public static void Sheet(Rect r, Color face, Color shadow) {
        Fill(new Rect(r.x + 12, r.y + 12, r.width, r.height), shadow);
        Fill(r, face); Outline(r);
    }
    public static void Sticker(Vector2 at, float degrees) {
        var r = new Rect(at.x - 65, at.y - 20, 130, 40);
        Turned(r, degrees, () => { Fill(r, new Color(1, .72f, .18f, .82f)); Halftone(r, new Color(1, 1, 1, .25f)); });
    }
    // the highlighter swipe behind PLAY on the poster
    public static void Swipe(Rect r) => Turned(r, -1.5f, () => {
        for (float y = r.y; y < r.yMax; y += 4) {
            float a = Noise(y) * 14, b = Noise(y + 31) * 18;
            Fill(new Rect(r.x + a, y, r.width - a - b, 4.5f), Tape);
        }
    });
    public static void Text(Rect r, string s, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter) {
        Load();
        style ??= new GUIStyle { wordWrap = false, clipping = TextClipping.Overflow };
        style.font = font; style.fontSize = size; style.alignment = align; style.normal.textColor = c;
        GUI.Label(r, s, style);
    }
    public static void Title(Rect r, string s) {
        Swipe(new Rect(r.x + r.width * .2f, r.yMax - 14, r.width * .6f, 16));
        Turned(r, -2.5f, () => Text(r, s, 82, Ink));
    }
    public static bool Button(Rect r, string label, int size = 40, bool marked = false, bool enabled = true) {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        Sheet(r, Paper, Ink);
        if (hover || marked) Swipe(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20));
        Text(r, hover ? label + "  \u2192" : label, size, enabled ? Ink : new Color(.1f, .1f, .15f, .35f));
        bool pressed = GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
        if (pressed) Sound.Play("ui_click");
        return pressed;
    }
    // the angry stork or the shocked frog, cut from the menu poster
    public static void Portrait(Rect r, bool thief) {
        Load();
        var p = thief ? new Rect(1202, 235, 470, 410) : new Rect(0, 215, 470, 410); // pixels, from the top left
        GUI.DrawTextureWithTexCoords(r, poster, new Rect(p.x / W, 1 - (p.y + p.height) / H, p.width / W, p.height / H));
        Outline(r, 6);
    }
    public static void Barcode(Rect r) {
        for (float x = r.x, i = 0; x < r.xMax; i++) { float w = 2 + Noise(i) * 6; if (i % 2 == 0) Fill(new Rect(x, r.y, w, r.height), Ink); x += w; }
    }
}
