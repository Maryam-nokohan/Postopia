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
            for (int i = r.ReadInt32(); i > 0; i--) marks.Add(("STEAM", Vec(r)));
            var lampRoot = new GameObject("Lamps").transform; lampRoot.SetParent(root);
            for (int i = r.ReadInt32(); i > 0; i--) {
                var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(lampRoot); l.transform.position = Vec(r);
                l.type = LightType.Point; var c = Vec(r); l.color = new Color(c.x, c.y, c.z);
                l.range = r.ReadSingle(); l.intensity = r.ReadSingle();
            }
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
            if (kind == 3) {
                m.SetFloat("_Mode", 1); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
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
        var tris = meshes.Select(e => e.mesh.triangles.Length).ToArray();
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++) {
            var g = new GameObject(r.ReadString());
            int id = r.ReadInt32(); var (mesh, mats) = meshes[id];
            var pos = Vec(r); var rot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); var scale = Vec(r);
            int flags = r.ReadInt32(); bool small = r.ReadInt32() == 1;
            g.transform.SetParent(flags == 3 ? train : geo);
            g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
            if (small) { g.layer = 8; mr.shadowCastingMode = ShadowCastingMode.Off; } // hidden far away for speed
            if (flags == 1 || flags == 4) {
                if (tris[id] == 36 && mesh.vertexCount == 24) g.AddComponent<BoxCollider>();
                else g.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            if (flags == 4) StairRamp(mr.bounds); // Zones.cs removes the stairs and the old cave when the game starts
            if (flags == 5) {
                var zone = g.AddComponent<BoxCollider>(); zone.isTrigger = true;
                zone.center = mesh.bounds.center; zone.size = mesh.bounds.size + new Vector3(1.2f, .5f, 1.2f);
                g.AddComponent<LadderZone>();
            }
            if (flags == 2 || flags == 3) {
                var box = g.AddComponent<BoxCollider>(); box.isTrigger = true;
                box.center = mesh.bounds.center; box.size = mesh.bounds.size;
                g.AddComponent<Rigidbody>().isKinematic = true;
                g.AddComponent<Trap>().kind = TrapKind.Car;
                if (flags == 3) g.transform.position += Vector3.left * 124; // start at the west end of the track
            }
        }
        var m = train.gameObject.AddComponent<Mover>(); m.offset = Vector3.right * 330; m.period = 70;
    }

    // Drain stairs have 0.5 m steps, so an invisible ramp lets players walk up them.
    static void StairRamp(Bounds b) {
        var from = new Vector3(b.min.x - .6f, -32, b.center.z); var to = new Vector3(b.min.x + 37.8f, 0, b.center.z);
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

    static int shops;
    static void Vending(Vector3 p) {
        var brand = (Item)(1 + shops++ % 3);
        var t = Point("Vending " + Brands.Name(brand), p);
        var zone = t.gameObject.AddComponent<BoxCollider>(); zone.isTrigger = true; zone.center = Vector3.up; zone.size = new Vector3(3, 2, 3);
        t.gameObject.AddComponent<VendingMachine>();
        var tint = Flat(Brands.Tint(brand), 1.5f);
        Shape(PrimitiveType.Cube, "Machine", t, new Vector3(0, 1.1f, 1.2f), new Vector3(1.3f, 2.2f, .7f), tint);
        var logo = Brands.Logo(brand);
        if (logo) Shape(PrimitiveType.Quad, "Logo", t, new Vector3(0, 1.4f, .84f), new Vector3(1.1f, 1.1f, 1), new Material(Shader.Find("Sprites/Default")) { mainTexture = logo });
        var text = new GameObject("Sign").AddComponent<TextMesh>(); text.transform.SetParent(t, false); text.transform.localPosition = new Vector3(0, 2.7f, 1);
        Fx.SetFont(text); text.text = Brands.Name(brand); text.anchor = TextAnchor.MiddleCenter; text.fontSize = 60; text.characterSize = .06f;
        Shape(PrimitiveType.Cylinder, "Glow", t, Vector3.up * .03f, new Vector3(2.6f, .02f, 2.6f), tint);
    }

    static void Gameplay(List<(string name, Vector3 pos)> marks) {
        var at = marks.Where(m => m.name.StartsWith("MK_") || m.name.StartsWith("PAD_") || m.name.StartsWith("HUNTER_")).ToDictionary(m => m.name, m => m.pos);
        // half of the deliveries are now in downtown, where the cowboys are
        Vector3[] downtown = { new(-38, 1, -272), new(30, 1, -330), new(-38, 1, -384), new(16, 1, -412) };
        for (int i = 0; i < 4; i++) at["MK_Delivery_" + (i + 4)] = downtown[i];
        at["MK_UndergroundExit"] = new Vector3(108, -31, 0); // reachable on foot
        foreach (var p in new[] { new Vector3(14, 0, -266), new Vector3(0, 0, -302), new Vector3(-10, 0, -358) }) Vending(p);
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
            else if (name.StartsWith("PAD_JumpPad")) Vending(new Vector3(p.x, 0, p.z));
            else if (name.StartsWith("PAD_Geyser")) continue;
            else if (name.StartsWith("PAD_Boost")) {
                Pad(TrapKind.Boost, "Boost", p + Vector3.up * .4f, new Vector3(6, .8f, 6));
                Shape(PrimitiveType.Cube, "BoostGlow", root, p + Vector3.up * .02f, new Vector3(6, .05f, 6), Flat(new Color(0, .5f, .6f), 1));
            }
        }
        // invisible walls at the edge of the map
        foreach (int s in new[] { -1, 1 }) {
            Point("Edge", new Vector3(s * 482f, 40, 0)).gameObject.AddComponent<BoxCollider>().size = new Vector3(1, 160, 966);
            Point("Edge", new Vector3(0, 40, s * 482f)).gameObject.AddComponent<BoxCollider>().size = new Vector3(966, 160, 1);
        }
    }

    static Light Sun(Light l, Color c, float intensity, Vector3 forward, bool shadows) {
        l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.transform.rotation = Quaternion.LookRotation(forward);
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    static void Look(List<(string name, Vector3 pos)> marks) {
        var sun = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (!sun) sun = new GameObject("Directional Light").AddComponent<Light>();
        Sun(sun, new Color(1, .77f, .57f), 1.1f, new Vector3(.8f, -.5f, .3f), true);
        var fill = new GameObject("SkyFill").AddComponent<Light>(); fill.transform.SetParent(root);
        Sun(fill, new Color(.63f, .58f, 1), .6f, new Vector3(-.6f, -.6f, -.5f), false);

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

        root.gameObject.AddComponent<PortalFx>();
        var fx = root.gameObject.AddComponent<ZapFx>();
        fx.shader = Shader.Find("Hidden/ZapCity/Bloom");
        if (Camera.main) {
            Camera.main.transform.position = new Vector3(0, 90, -170);
            Camera.main.transform.rotation = Quaternion.Euler(22, 0, 0);
            Camera.main.farClipPlane = 1000;
        }
    }
}
