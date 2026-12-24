using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
// Run after "Build Game Scene". Adds looks only: no colliders, no gameplay changes.
public static class CyberArt {
    static readonly Color Pink = new(1, .1f, .6f), Cyan = new(0, .9f, 1), Lime = new(.6f, 1, .1f), Amber = new(1, .65f, .05f), Violet = new(.55f, .2f, 1);
    static readonly Color[] Neon = { Pink, Cyan, Lime, Amber, Violet };
    static Transform decor;
    static Material[] glow;

    [MenuItem("PvT/Apply Cyberpunk Art")]
    static void Apply() {
        if (!GameObject.Find("Downtown")) { EditorUtility.DisplayDialog("Art", "Open Game.unity first.", "OK"); return; }
        Directory.CreateDirectory("Assets/Art");
        var old = GameObject.Find("CyberDecor"); if (old) Object.DestroyImmediate(old);
        decor = new GameObject("CyberDecor").transform;
        glow = Neon.Select(c => Mat(c * .4f, null, c * 1.6f, .5f)).ToArray();
        var facades = Enumerable.Range(0, 5).Select(Windows).ToArray();
        var asphalt = Download("Asphalt012"); var paving = Download("PavingStones070"); var concrete = Download("Concrete034"); var metal = Download("Metal032");
        int n = 0;
        foreach (var r in Object.FindObjectsOfType<MeshRenderer>()) {
            var g = r.gameObject; var s = g.transform.localScale; var p = g.transform.position;
            switch (g.name) {
                case "Building": case "Penthouse": case "Terrace": case "StackedHouse": case "ClockTower":
                    int style = n % 5;
                    var m = Mat(Color.HSVToRGB(.62f + style * .07f, .45f, .35f), facades[style], Color.white, .4f);
                    m.SetTexture("_EmissionMap", facades[style]);
                    m.mainTextureScale = new Vector2(Mathf.Max(1, Mathf.Round(s.x / 8)), Mathf.Max(1, Mathf.Round(s.y / 8)));
                    r.sharedMaterial = m;
                    Dress(n++, p + Vector3.up * s.y / 2, s); break;
                case "Road": r.sharedMaterial = Ground(asphalt, new Color(.35f, .35f, .45f), 2, s.z / 4, .75f); break;
                case "Sidewalk": r.sharedMaterial = Ground(paving, new Color(.55f, .5f, .65f), 1, s.z / 2, .5f); break;
                case "Ground": r.sharedMaterial = Ground(concrete, new Color(.25f, .24f, .32f), s.x / 6, s.z / 6, .6f); break;
                case "Container": case "PipeBlock": case "CraneArm": r.sharedMaterial = Ground(metal, Color.HSVToRGB(n++ * .17f % 1, .6f, .6f), 2, 1, .6f); break;
                case "Lane": r.sharedMaterial = glow[1]; break;
                case "AdSlot_Plaza": case "AdSlot_Sky": r.sharedMaterial = glow[0];
                    Can(p + Vector3.up * (s.y / 2 + 3), 3); Word(p + new Vector3(0, s.y / 2 + .8f, -s.z / 2 - .1f), .5f, glow[2]); break;
                case "Car": // headlights and underglow ride along with the car
                    foreach (int side in new[] { -1, 1 }) Cube(new Vector3(side * .51f, 0, 0), new Vector3(.03f, .15f, .7f), glow[side > 0 ? 3 : 0], g.transform);
                    Cube(new Vector3(0, -.52f, 0), new Vector3(.9f, .05f, .9f), glow[4], g.transform); break;
            }
        }
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetColor("_SkyTint", new Color(.5f, .2f, .8f)); sky.SetFloat("_Exposure", .25f); sky.SetFloat("_SunSize", 0);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.3f, .22f, .45f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 40; RenderSettings.fogEndDistance = 260;
        RenderSettings.fogColor = new Color(.13f, .07f, .24f);
        foreach (var l in Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional)) { l.color = new Color(.55f, .6f, 1); l.intensity = .5f; }
        Vector3[] lamps = { new(-30, 5, -30), new(30, 5, 30), new(0, 5, 0), new(-30, 5, 30), new(30, 5, -30), new(-46, 4, -15), new(45, 4, 48), new(-170, -14, 0), new(150, -2, 0), new(0, 18, 165) };
        for (int i = 0; i < lamps.Length; i++) {
            var l = new GameObject("NeonLight").AddComponent<Light>(); l.transform.SetParent(decor); l.transform.position = lamps[i];
            l.color = Neon[i % 5]; l.range = 24; l.intensity = 2;
        }
        EditorSceneManager.MarkSceneDirty(decor.gameObject.scene);
        EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
    }

    // every roof gets a different gag
    static void Dress(int n, Vector3 top, Vector3 s) {
        var neon = glow[n % 5];
        Cube(top + new Vector3(0, .1f, -s.z / 2), new Vector3(s.x, .2f, .2f), neon);
        Cube(top + new Vector3(s.x / 2, -s.y / 2, -s.z / 2), new Vector3(.2f, s.y, .2f), neon);
        switch (n % 4) {
            case 0: Can(top + Vector3.up * 1.6f, 1.6f); break;
            case 1: Word(top + new Vector3(0, 1, -s.z / 2), .35f, glow[(n + 2) % 5]); break;
            case 2: Cube(top + Vector3.up * 2, new Vector3(.15f, 4, .15f), glow[4]); Cube(top + Vector3.up * 4.2f, Vector3.one * .5f, glow[0]); break;
            default: Shape(PrimitiveType.Sphere, top + Vector3.up * 1.5f, Vector3.one * 2.5f, glow[(n + 1) % 5]); break;
        }
    }
    static void Can(Vector3 p, float size) {
        Shape(PrimitiveType.Cylinder, p, new Vector3(size, size, size), glow[2]);
        Shape(PrimitiveType.Cylinder, p, new Vector3(size * 1.03f, size * .3f, size * 1.03f), glow[0]);
        Shape(PrimitiveType.Cylinder, p + Vector3.up * size, new Vector3(size * .85f, size * .05f, size * .85f), glow[1]);
    }
    // "ZAP", our made-up drink, spelled in 3x5 neon blocks
    static void Word(Vector3 centre, float px, Material m) {
        string[] letters = { "111001010100111", "010101111101101", "110101110100100" };
        for (int l = 0; l < 3; l++)
            for (int i = 0; i < 15; i++)
                if (letters[l][i] == '1') Cube(centre + new Vector3((l * 4 + i % 3 - 5) * px, (4 - i / 3) * px, 0), Vector3.one * px * .9f, m);
    }
    static void Cube(Vector3 p, Vector3 s, Material m, Transform parent = null) => Shape(PrimitiveType.Cube, p, s, m, parent);
    static void Shape(PrimitiveType t, Vector3 p, Vector3 s, Material m, Transform parent = null) {
        var g = GameObject.CreatePrimitive(t); Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent ? parent : decor, false); g.transform.localPosition = p; g.transform.localScale = s;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }
    static Material Mat(Color c, Texture2D tex, Color emit, float gloss) {
        var m = new Material(Shader.Find("Standard")) { color = c, mainTexture = tex };
        m.SetFloat("_Glossiness", gloss);
        if (emit != Color.black) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit); }
        return m;
    }
    static Material Ground(Texture2D tex, Color tint, float x, float y, float gloss) {
        var m = Mat(tint, tex, Color.black, gloss); m.mainTextureScale = new Vector2(x, y); return m;
    }
    // five window styles: grid, ribbons, slits, checkers, scattered
    static Texture2D Windows(int style) {
        var t = new Texture2D(64, 64) { filterMode = FilterMode.Point };
        var rng = new System.Random(style + 3);
        var lit = Enumerable.Range(0, 64).Select(_ => rng.Next(100) < 45 ? Neon[(style + rng.Next(2)) % 5] * .9f : new Color(.04f, .04f, .09f)).ToArray();
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) {
                int cx = x % 8, cy = y % 8, id = y / 8 * 8 + x / 8;
                bool w = style == 0 ? cx > 1 && cx < 6 && cy > 1 && cy < 6 : style == 1 ? cy > 2 && cy < 5 : style == 2 ? cx == 3 && cy > 0
                    : style == 3 ? (x / 8 + y / 8) % 2 == 0 && cx > 0 && cy > 0 : cx > 2 && cy > 3;
                if (style == 1) id = y / 8 * 8 + x / 32;
                t.SetPixel(x, y, w ? lit[id] : Color.black);
            }
        var path = $"Assets/Art/windows{style}.asset";
        AssetDatabase.DeleteAsset(path); t.Apply(); AssetDatabase.CreateAsset(t, path); return t;
    }
    // CC0 textures from ambientCG; if the download fails the surface stays plain
    static Texture2D Download(string id) {
        var path = $"Assets/Art/{id}.jpg";
        if (!File.Exists(path)) {
            using var req = UnityWebRequest.Get($"https://ambientcg.com/get?file={id}_1K-JPG.zip");
            req.timeout = 60; var op = req.SendWebRequest();
            while (!op.isDone) System.Threading.Thread.Sleep(50);
            try {
                using var zip = new ZipArchive(new MemoryStream(req.downloadHandler.data));
                using var from = zip.Entries.First(e => e.Name.EndsWith("_Color.jpg")).Open();
                using var to = File.Create(path); from.CopyTo(to);
            } catch (System.Exception e) { Debug.LogWarning($"Texture {id} not downloaded: {e.Message}"); return null; }
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
