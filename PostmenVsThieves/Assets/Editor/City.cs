using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
// Zap City: rebuilds the Blender city (mar_city.blend) from Assets/ZapCity/Data/city.zcity.
public static class City {
    const string Base = "Assets/ZapCity/", Gen = Base + "Generated/";
    static readonly string[] OldRoots = { "Downtown", "UpperTown", "Underground", "LowerCity", "CyberDecor", "City" };
    static Transform root;
    static readonly Dictionary<string, Material> extra = new();

    [MenuItem("PvT/Install Zap City")]
    static void Install() {
        if (!EditorUtility.DisplayDialog("Zap City", "Replace the old city in Game.unity with the new one?\nPlayer and Game prefabs are kept.", "Replace", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        Build();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Zap City", "Done. Press Play, then Host.", "OK");
    }

    public static void Build() {
        foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (OldRoots.Contains(g.name)) Object.DestroyImmediate(g);
        PlayerSettings.colorSpace = ColorSpace.Linear;
        extra.Clear();
        AssetDatabase.DeleteAsset(Base + "Generated");
        AssetDatabase.CreateFolder("Assets/ZapCity", "Generated");
        root = new GameObject("City").transform;
        var marks = new List<(string name, Vector3 pos)>();
        using (var r = new BinaryReader(File.OpenRead(Base + "Data/city.zcity"))) {
            var mats = ReadMaterials(r);
            var meshes = ReadMeshes(r, mats);
            ReadObjects(r, meshes);
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) marks.Add((r.ReadString(), Vec(r)));
        }
        Gameplay(marks);
        Look(marks);
        AssetDatabase.SaveAssets();
    }

    static Vector3 Vec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    static Color Rgb(Vector3 v) => new(v.x, v.y, v.z, 1);

    static List<Material> ReadMaterials(BinaryReader r) {
        var list = new List<Material>();
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++) {
            string name = r.ReadString(); int kind = r.ReadInt32(); string tex = r.ReadString();
            var col = Rgb(Vec(r)); float metal = r.ReadSingle(), smooth = r.ReadSingle(); var emit = Vec(r) * .8f;
            var shader = Shader.Find(kind == 1 ? "ZapCity/Wall" : kind == 2 ? "ZapCity/Wet" : "Standard");
            var m = new Material(shader) { name = name, color = col, enableInstancing = true };
            var t = tex == "" ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Art/" + tex + ".png");
            if (t) m.mainTexture = t;
            if (kind == 0) {
                m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth);
                if (emit.sqrMagnitude > 0) {
                    m.EnableKeyword("_EMISSION"); m.SetVector("_EmissionColor", emit);
                    if (t && name == "glyph") m.SetTexture("_EmissionMap", t);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
            AssetDatabase.CreateAsset(m, Gen + name + ".mat");
            list.Add(m);
        }
        return list;
    }

    static List<(Mesh mesh, Material[] mats)> ReadMeshes(BinaryReader r, List<Material> mats) {
        var list = new List<(Mesh, Material[])>();
        string path = Gen + "CityMeshes.asset"; bool first = true;
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++) {
            var mesh = new Mesh { name = r.ReadString() };
            int count = r.ReadInt32();
            var p = new Vector3[count]; var nor = new Vector3[count]; var uv = new Vector2[count];
            for (int v = 0; v < count; v++) { p[v] = Vec(r); nor[v] = Vec(r); uv[v] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
            if (count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = p; mesh.normals = nor; mesh.uv = uv;
            int subs = r.ReadInt32(); mesh.subMeshCount = subs;
            var used = new Material[subs];
            for (int s = 0; s < subs; s++) {
                used[s] = mats[r.ReadInt32()];
                var tri = new int[r.ReadInt32()];
                for (int k = 0; k < tri.Length; k++) tri[k] = r.ReadInt32();
                mesh.SetTriangles(tri, s);
            }
            mesh.RecalculateBounds();
            if (first) { AssetDatabase.CreateAsset(mesh, path); first = false; }
            else AssetDatabase.AddObjectToAsset(mesh, path);
            list.Add((mesh, used));
        }
        return list;
    }

    static void ReadObjects(BinaryReader r, List<(Mesh mesh, Material[] mats)> meshes) {
        var train = new GameObject("Train").transform; train.SetParent(root);
        var geo = new GameObject("Geometry").transform; geo.SetParent(root);
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++) {
            var g = new GameObject(r.ReadString());
            var (mesh, mats) = meshes[r.ReadInt32()];
            var pos = Vec(r); var rot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); var scale = Vec(r);
            int flags = r.ReadInt32();
            g.transform.SetParent(flags == 3 ? train : geo);
            g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (flags == 1 || flags == 4) { g.AddComponent<MeshCollider>().sharedMesh = mesh; g.isStatic = true; }
            if (flags == 4) StairRamp(g.GetComponent<Renderer>().bounds);
            if (flags == 2 || flags == 3) {
                var box = g.AddComponent<BoxCollider>(); box.isTrigger = true;
                box.center = mesh.bounds.center; box.size = mesh.bounds.size;
                g.AddComponent<Rigidbody>().isKinematic = true;
                g.AddComponent<Trap>().kind = TrapKind.Car;
                if (flags == 3) g.transform.position += Vector3.left * 134.5f; // start at the west end of the track
            }
        }
        var m = train.gameObject.AddComponent<Mover>(); m.offset = Vector3.right * 330; m.period = 70;
    }

    // Drain stairs have 0.5 m steps, so an invisible ramp lets players walk up them.
    static void StairRamp(Bounds b) {
        var from = new Vector3(b.min.x - .6f, -20, b.center.z); var to = new Vector3(b.min.x + 23.4f, 0, b.center.z);
        var g = new GameObject("StairRamp"); g.transform.SetParent(root);
        g.transform.rotation = Quaternion.FromToRotation(Vector3.right, to - from);
        g.transform.position = (from + to) / 2 - g.transform.up * .25f;
        g.AddComponent<BoxCollider>().size = new Vector3(Vector3.Distance(from, to), .5f, 2.9f);
    }

    static Material Flat(Color c, float glow) {
        string key = ColorUtility.ToHtmlStringRGB(c) + "_" + (int)(glow * 10);
        if (extra.TryGetValue(key, out var m)) return m;
        m = new Material(Shader.Find("Standard")) { color = c };
        if (glow > 0) { m.EnableKeyword("_EMISSION"); m.SetVector("_EmissionColor", (Vector4)c.linear * glow); }
        AssetDatabase.CreateAsset(m, Gen + "flat_" + key + ".mat");
        return extra[key] = m;
    }
    static GameObject Shape(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m) {
        var g = GameObject.CreatePrimitive(t); g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }
    static Transform Point(string n, Vector3 p) { var g = new GameObject(n); g.transform.SetParent(root); g.transform.position = p; return g.transform; }
    static void Pad(TrapKind kind, string name, Vector3 centre, Vector3 size) {
        var t = Point(name, centre);
        var box = t.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = size;
        t.gameObject.AddComponent<Trap>().kind = kind;
    }

    static void Gameplay(List<(string name, Vector3 pos)> marks) {
        var at = marks.Where(m => m.name.StartsWith("MK_") || m.name.StartsWith("PAD_") || m.name.StartsWith("HUNTER_")).ToDictionary(m => m.name, m => m.pos);
        foreach (var kv in at) {
            string name = kv.Key; var p = kv.Value;
            if (name.StartsWith("MK_CarEnd")) {
                var car = GameObject.Find("CAR_" + name.Substring(name.Length - 1));
                var mv = car.AddComponent<Mover>(); mv.offset = p - car.transform.position; mv.period = 54 + 4 * (name[name.Length - 1] - '0');
            } else if (name.StartsWith("MK_")) {
                var n = name.Substring(3); var t = Point(n, p);
                Color? c = n == "PostOffice" ? Color.blue : n == "Garage" ? new Color(.7f, 0, 0) : n.StartsWith("Delivery") ? Color.green : n == "UndergroundExit" ? new Color(.5f, 0, 1) : (Color?)null;
                if (c.HasValue) Shape(PrimitiveType.Cube, "Beacon", t, Vector3.up * 5, new Vector3(.4f, 4, .4f), Flat(c.Value, 3));
            }
            else if (name.StartsWith("PAD_JumpPad")) Pad(TrapKind.JumpPad, "JumpPad", p + Vector3.up * .4f, new Vector3(3.4f, .8f, 3.4f));
            else if (name.StartsWith("PAD_Geyser")) Pad(TrapKind.Fan, "Geyser", p + Vector3.up * 10, new Vector3(6, 20, 6));
            else if (name.StartsWith("PAD_Boost")) {
                Pad(TrapKind.Boost, "Boost", p + Vector3.up * .4f, new Vector3(6, .8f, 6));
                Shape(PrimitiveType.Cube, "BoostGlow", root, p + Vector3.up * .02f, new Vector3(6, .05f, 6), Flat(new Color(0, .5f, .6f), 1));
            } else if (name.StartsWith("HUNTER_")) {
                var h = Point("Hunter", p); h.tag = "Respawn";
                Shape(PrimitiveType.Capsule, "Body", h, Vector3.zero, new Vector3(1, 1, 1), Flat(new Color(.8f, .05f, .1f), .6f));
                foreach (int s in new[] { -1, 1 }) Shape(PrimitiveType.Sphere, "Eye", h, new Vector3(s * .2f, .55f, -Mathf.Sign(p.z) * .42f), Vector3.one * .2f, Flat(Color.yellow, 4));
                var mv = h.gameObject.AddComponent<Mover>(); mv.offset = new Vector3(0, 0, -2 * p.z); mv.period = 6 + (name[name.Length - 1] - '0');
            }
        }
        // invisible walls at the edge of the map
        foreach (int s in new[] { -1, 1 }) {
            Point("Edge", new Vector3(s * 230.5f, 40, 0)).gameObject.AddComponent<BoxCollider>().size = new Vector3(1, 80, 462);
            Point("Edge", new Vector3(0, 40, s * 230.5f)).gameObject.AddComponent<BoxCollider>().size = new Vector3(462, 80, 1);
        }
    }

    static Light Sun(Light l, Color c, float intensity, Vector3 forward, bool shadows) {
        l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.transform.rotation = Quaternion.LookRotation(forward);
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    static void Look(List<(string name, Vector3 pos)> marks) {
        Vector3 Dir(string n) => marks.First(e => e.name == n).pos.normalized;
        var sun = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (!sun) sun = new GameObject("Directional Light").AddComponent<Light>();
        Sun(sun, new Color(1, .77f, .57f), 1.1f, Dir("SunsetSun"), true);
        var fill = new GameObject("SkyFill").AddComponent<Light>(); fill.transform.SetParent(root);
        Sun(fill, new Color(.63f, .58f, 1), .6f, Dir("SkyFill"), false);

        var lamps = new GameObject("Lamps").transform; lamps.SetParent(root);
        foreach (var m in marks.Where(e => e.name == "LAMP")) {
            var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(lamps); l.transform.position = m.pos;
            l.type = LightType.Point; l.color = new Color(1, .81f, .58f); l.range = 14; l.intensity = 2;
        }

        var dot = new Texture2D(64, 64);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f)));
        dot.Apply(); AssetDatabase.CreateAsset(dot, Gen + "puff.asset");
        var puff = new Material(Shader.Find("Sprites/Default")) { mainTexture = dot };
        AssetDatabase.CreateAsset(puff, Gen + "steam.mat");
        foreach (var m in marks.Where(e => e.name == "STEAM")) {
            var ps = new GameObject("Steam").AddComponent<ParticleSystem>(); ps.transform.SetParent(root); ps.transform.position = m.pos;
            ps.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var main = ps.main; main.startLifetime = 3; main.startSpeed = 1.2f; main.startSize = 2; main.startColor = new Color(.85f, .8f, 1, .18f);
            var em = ps.emission; em.rateOverTime = 4;
            var shape = ps.shape; shape.angle = 8; shape.radius = .3f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = puff;
        }

        var sky = new Material(Shader.Find("ZapCity/Sky"));
        AssetDatabase.CreateAsset(sky, Gen + "sky.mat");
        RenderSettings.skybox = sky; RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.36f, .3f, .55f);
        RenderSettings.fog = false; // ZapBloom adds the haze
        QualitySettings.shadowDistance = 90;

        var fx = root.gameObject.AddComponent<ZapFx>();
        fx.shader = Shader.Find("Hidden/ZapCity/Bloom");
        if (Camera.main) {
            Camera.main.transform.position = new Vector3(0, 90, -170);
            Camera.main.transform.rotation = Quaternion.Euler(22, 0, 0);
            Camera.main.farClipPlane = 1000;
        }
    }
}
