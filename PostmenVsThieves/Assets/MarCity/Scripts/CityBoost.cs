using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
// Starts by itself on Play. Nothing in the scene or the saved assets is changed.
// 1) merges the city into big chunks, 2) makes people solid, 3) culls lamps, 4) adds atmosphere.
public class CityBoost : MonoBehaviour {
    const int Small = 8;
    class Lamp { public Light light; public float power; }
    class Neon { public Material m; public Vector4 glow; public float phase; }
    readonly List<Lamp> lamps = new();
    readonly List<Neon> neons = new();
    readonly Dictionary<Material, Material> copies = new();
    readonly Dictionary<(int, int, bool, int, Material, ShadowCastingMode), List<CombineInstance>> groups = new();
    ReflectionProbe probe; Camera view, tuned; Camera[] cameras = new Camera[8];
    Transform air; ParticleSystem dust, leaves, embers, fireworks;
    Material softMat, leafMat; Vector3 probeAt = Vector3.one * 99999; float nextCheck, nextFirework = 5;

    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Boot; SceneManager.sceneLoaded += Boot; }
    static void Boot(Scene scene, LoadSceneMode mode) { if (mode != LoadSceneMode.Single) return; if (GameObject.Find("City")) new GameObject("CityBoost").AddComponent<CityBoost>(); }

    void Start() {
        var city = GameObject.Find("City").transform;
        softMat = Sprite(false); leafMat = Sprite(true);
        var geometry = city.Find("Geometry");
        if (geometry) Build(geometry);
        var lampRoot = city.Find("Lamps");
        if (lampRoot) foreach (var l in lampRoot.GetComponentsInChildren<Light>()) lamps.Add(new Lamp { light = l, power = l.intensity });
        Quality(); Atmosphere();
    }

    // ---------- chunks, solid people, contact shadows ----------
    void Build(Transform geometry) {
        var blobs = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (var mr in geometry.GetComponentsInChildren<MeshRenderer>()) {
            var filter = mr.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh || mr.GetComponentInParent<Rigidbody>() || mr.GetComponentInParent<Mover>() || mr.GetComponentInParent<Blink>()) continue;
            var mesh = filter.sharedMesh; var b = mr.bounds; string n = mr.name;
            bool person = n.StartsWith("Citizen"), bot = n.StartsWith("PatrolBot"), dog = n.StartsWith("Dog");
            if (person || bot || dog) {
                var solid = new GameObject("Solid") { layer = 2 }; // layer 2: blocks players, ignored by raycasts
                solid.transform.SetParent(transform); solid.transform.position = b.center;
                var c = solid.AddComponent<CapsuleCollider>(); c.radius = person ? .3f : .4f; c.height = Mathf.Max(b.size.y, .8f);
                var key = new Vector2Int(Mathf.FloorToInt(b.center.x / 64), Mathf.FloorToInt(b.center.z / 64));
                if (!blobs.TryGetValue(key, out var list)) blobs[key] = list = new List<Vector3>();
                list.Add(new Vector3(b.center.x, b.min.y + .03f, b.center.z));
            }
            bool small = mr.gameObject.layer == Small;
            float size = small ? 64 : 128;
            var p = mr.transform.position;
            var mats = mr.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++) {
                if (!mats[s]) continue;
                var shadows = mats[s].name == "light_shaft" ? ShadowCastingMode.Off : mr.shadowCastingMode;
                var key = (Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.z / size), p.y < -5, mr.gameObject.layer, Copy(mats[s]), shadows);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = mr.transform.localToWorldMatrix });
            }
            mr.enabled = false; // the collider stays
        }
        foreach (var g in groups) {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(g.Value.ToArray(), true, true);
            mesh.UploadMeshData(true);
            Chunk(mesh, g.Key.Item5, g.Key.Item4, g.Key.Item6);
        }
        groups.Clear();
        var shadow = new Material(softMat) { color = new Color(0, 0, 0, .65f) };
        foreach (var list in blobs.Values) {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            foreach (var at in list) {
                int i = v.Count; const float r = .65f;
                v.Add(at + new Vector3(-r, 0, -r)); v.Add(at + new Vector3(-r, 0, r)); v.Add(at + new Vector3(r, 0, r)); v.Add(at + new Vector3(r, 0, -r));
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                for (int k = 0; k < 4; k++) col.Add(Color.white);
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(tri, 0);
            Chunk(mesh, shadow, Small, ShadowCastingMode.Off);
        }
    }
    void Chunk(Mesh mesh, Material m, int layer, ShadowCastingMode shadows) {
        var o = new GameObject("Chunk") { layer = layer }; o.transform.SetParent(transform, false);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = shadows;
    }
    class Look {
        readonly Vector4 c1, c2; readonly float lo, hi, scale, pattern, grime, metal, smooth, depth, glow;
        public Look(Vector4 c1, Vector4 c2, float lo, float hi, float scale, float pattern, float grime, float metal, float smooth, float depth, float glow = 0) {
            this.c1 = c1; this.c2 = c2; this.lo = lo; this.hi = hi; this.scale = scale; this.pattern = pattern;
            this.grime = grime; this.metal = metal; this.smooth = smooth; this.depth = depth; this.glow = glow;
        }
        public void Apply(Material m, Shader shader) {
            m.shader = shader;
            m.SetVector("_C1", c1); m.SetVector("_C2", c2); // SetVector keeps Blender's linear colors as they are
            m.SetFloat("_Lo", lo); m.SetFloat("_Hi", hi); m.SetFloat("_Scale", scale); m.SetFloat("_Pattern", pattern);
            m.SetFloat("_Grime", grime); m.SetFloat("_Metal", metal); m.SetFloat("_Smooth", smooth); m.SetFloat("_Depth", depth);
            m.SetFloat("_Glow", glow);
        }
    }
    // colors and scales copied from the materials in mar_city_downtown_v2.blend
    static readonly Dictionary<string, Look> Surfaces = new() {
        { "dt_brick", new Look(new Vector4(0.198f, 0.038f, 0.030f), new Vector4(0.092f, 0.019f, 0.041f), 0.44f, 0.56f, .5f, 1, 1, 0, .15f, .08f) },
        { "dt_brick_teal", new Look(new Vector4(0.023f, 0.101f, 0.096f), new Vector4(0.010f, 0.041f, 0.058f), 0.44f, 0.56f, .5f, 1, 1, 0, .15f, .08f) },
        { "dt_plaster", new Look(new Vector4(0.259f, 0.184f, 0.117f), new Vector4(0.101f, 0.078f, 0.096f), 0.44f, 0.56f, .35f, 0, 1, 0, .1f, .08f) },
        { "dt_timber", new Look(new Vector4(0.038f, 0.013f, 0.006f), new Vector4(0.011f, 0.004f, 0.002f), 0.44f, 0.56f, 3, 0, 1, 0, .2f, .08f) },
        { "dt_cobble", new Look(new Vector4(0.066f, 0.048f, 0.066f), new Vector4(0.015f, 0.012f, 0.021f), 0.44f, 0.56f, 1.6f, 0, 1, 0, .55f, .22f) },
        { "dt_slate", new Look(new Vector4(0.019f, 0.013f, 0.048f), new Vector4(0.041f, 0.021f, 0.070f), 0.44f, 0.56f, .9f, 0, 1, .2f, .45f, .15f) },
        { "dt_copper", new Look(new Vector4(0.399f, 0.106f, 0.028f), new Vector4(0.046f, 0.267f, 0.220f), 0.44f, 0.56f, .45f, 0, 1, .85f, .58f, .08f) },
        { "dt_brass", new Look(new Vector4(0.586f, 0.330f, 0.062f), new Vector4(0.198f, 0.101f, 0.019f), 0.44f, 0.56f, .8f, 0, 1, 1, .7f, .08f) },
        { "cave_rock", new Look(new Vector4(0.029f, 0.021f, 0.038f), new Vector4(0.094f, 0.066f, 0.062f), 0.42f, 0.60f, .12f, 0, 0, 0, .08f, 1.4f) },
        { "cave_floor", new Look(new Vector4(0.017f, 0.012f, 0.021f), new Vector4(0.058f, 0.036f, 0.023f), 0.42f, 0.60f, .35f, 0, 0, 0, .3f, .25f) },
        { "rust", new Look(new Vector4(0.259f, 0.066f, 0.015f), new Vector4(0.066f, 0.055f, 0.062f), 0.42f, 0.60f, .8f, 2, 0, .65f, .38f, .02f) },
        { "rust_red", new Look(new Vector4(.198f, .023f, .012f), new Vector4(.330f, .145f, .030f), .42f, .60f, .8f, 2, 0, .55f, .3f, .02f) },
        { "rust_teal", new Look(new Vector4(.024f, .101f, .111f), new Vector4(.259f, .066f, .015f), .42f, .60f, .8f, 2, 0, .6f, .4f, .02f) },
        { "corrugated", new Look(new Vector4(.195f, .102f, .133f), new Vector4(.195f, .102f, .133f), .44f, .56f, 1.6f, 2, 0, .9f, .55f, .02f) },
        { "old_wood", new Look(new Vector4(0.066f, 0.025f, 0.010f), new Vector4(0.023f, 0.009f, 0.006f), 0.42f, 0.60f, 3, 0, 0, 0, .15f, .04f) },
        { "old_iron", new Look(new Vector4(0.038f, 0.030f, 0.038f), new Vector4(0.145f, 0.041f, 0.013f), 0.42f, 0.60f, 1.5f, 0, 0, .9f, .55f, .05f) },
        { "tarp", new Look(new Vector4(0.145f, 0.024f, 0.078f), new Vector4(0.038f, 0.101f, 0.190f), 0.42f, 0.60f, .4f, 0, 0, 0, .1f, .1f) },
        { "pipe_blue", new Look(new Vector4(0.009f, 0.038f, 0.145f), new Vector4(0.145f, 0.041f, 0.013f), 0.42f, 0.60f, .5f, 0, 0, .8f, .6f, .05f) },
        { "old_window", new Look(new Vector4(1, .56f, .145f), new Vector4(.359f, .078f, .009f), .42f, .60f, 2, 0, 0, 0, .2f, .1f, 1.3f) },
    };

    // a private copy of each material, so glass, concrete and metal can be tuned without touching your files
    public Material Copy(Material source) {
        if (copies.TryGetValue(source, out var m)) return m;
        m = copies[source] = new Material(source) { enableInstancing = true };
        string n = source.name;
        if (n == "light_shaft") { // these were solid cones: draw them as see-through beams of light
            var beam = Resources.Load<Shader>("ZapBeam");
            if (beam) { m.shader = beam; m.color = new Color(1, .65f, .3f, .22f); return m; }
        }
        if (Surfaces.TryGetValue(n, out var look)) { // brick, plaster, rock... that were Blender nodes, not image files
            var proc = Resources.Load<Shader>("ZapProc");
            if (proc) { look.Apply(m, proc); return m; }
        }
        if (n.StartsWith("walk_")) { // sidewalks get the detailed ground shader too, but less wet
            m.shader = Shader.Find("ZapCity/Wet"); m.SetFloat("_Wet", .45f); return m;
        }
        if (m.IsKeywordEnabled("_EMISSION")) m.SetVector("_EmissionColor", m.GetVector("_EmissionColor") * .6f); // less glare
        if (m.shader.name == "Standard") {
            if (n.Contains("glass")) Surface(m, .9f, .94f);
            else if (n.Contains("metal") || n == "tin" || n.Contains("iron") || n.Contains("brass") || n.Contains("copper")) Surface(m, .85f, .62f);
            else if (n.Contains("corrugated") || n.Contains("rust") || n.Contains("pipe")) Surface(m, .55f, .4f);
            else if (n.Contains("concrete") || n.Contains("plaster") || n.Contains("brick")) Surface(m, 0, .18f);
            else if (n.StartsWith("car_")) Surface(m, .5f, .85f);
        }
        if (m.IsKeywordEnabled("_EMISSION") && (n.StartsWith("neon") || n == "cyan" || n == "magenta" || n == "lantern" || n.EndsWith("_glow")))
            neons.Add(new Neon { m = m, glow = m.GetVector("_EmissionColor"), phase = neons.Count * 1.7f });
        return m;
    }
    static void Surface(Material m, float metal, float smooth) { m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth); }

    // ---------- shadows and reflections ----------
    void Quality() {
        QualitySettings.vSyncCount = 1; // even frame pacing
        QualitySettings.shadowDistance = 70;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; // ground textures stay sharp at a low angle
        Texture.SetGlobalAnisotropicFilteringLimits(8, 16);
        QualitySettings.shadowCascades = 4;
        QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
        QualitySettings.realtimeReflectionProbes = true;
        var sun = RenderSettings.sun;
        if (sun) { // lower sun, longer sunset shadows
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.87f, -.4f, .27f));
            sun.intensity = 1.05f; sun.shadowBias = .08f; sun.shadowNormalBias = .6f; // less speckled self-shadowing
            sun.shadowStrength = .65f; // shadows stay readable instead of going black
        }
        RenderSettings.ambientLight = new Color(.45f, .39f, .66f); // lifts everything that is in shade
        probe = new GameObject("Reflections").AddComponent<ReflectionProbe>(); probe.transform.SetParent(transform);
        probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.intensity = .7f; probe.resolution = 128; probe.hdr = true; probe.size = Vector3.one * 300; probe.farClipPlane = 140;
        probe.shadowDistance = 0; probe.cullingMask = ~((1 << Small) | (1 << 2) | (1 << 31));
    }

    // ---------- particles ----------
    static Material Sprite(bool leaf) {
        var t = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) {
            float u = (x - 31.5f) / 31.5f, v = (y - 31.5f) / 31.5f;
            float a = leaf ? Mathf.Clamp01((.55f * (1 - u * u) - Mathf.Abs(v)) * 12) : Mathf.Clamp01(1 - Mathf.Sqrt(u * u + v * v));
            t.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        t.Apply();
        return new Material(Shader.Find("Sprites/Default")) { mainTexture = t };
    }
    ParticleSystem Cloud(string name, Material m, Color a, Color b, float size, float life, float rate, Vector3 box, Vector3 wind, float turbulence) {
        var ps = new GameObject(name).AddComponent<ParticleSystem>(); ps.transform.SetParent(air, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.startColor = new ParticleSystem.MinMaxGradient(a, b); main.startLifetime = life; main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 500; main.prewarm = true;
        var emission = ps.emission; emission.rateOverTime = rate;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = box;
        var move = ps.velocityOverLifetime; move.enabled = true; move.space = ParticleSystemSimulationSpace.World;
        move.x = wind.x; move.y = wind.y; move.z = wind.z;
        var noise = ps.noise; noise.enabled = turbulence > 0; noise.strength = turbulence; noise.frequency = .3f;
        var spin = ps.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-2, 2);
        var fade = ps.colorOverLifetime; fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(1, .8f), new GradientAlphaKey(0, 1) });
        fade.color = g;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        ps.Play();
        return ps;
    }
    void Atmosphere() {
        air = new GameObject("Air").transform; air.SetParent(transform);
        dust = Cloud("Dust", softMat, new Color(1, .75f, .55f, .35f), new Color(.8f, .6f, 1, .2f), .07f, 7, 40, new Vector3(30, 7, 30), new Vector3(.25f, .03f, .1f), .25f);
        leaves = Cloud("Leaves", leafMat, new Color(.9f, .45f, .1f), new Color(.55f, .6f, .15f), .22f, 9, 9, new Vector3(34, 6, 34), new Vector3(1.3f, -.35f, .5f), .8f);
        embers = Cloud("Fireflies", softMat, new Color(1, .85f, .3f), new Color(.3f, 1, .9f), .09f, 6, 8, new Vector3(36, 4, 36), new Vector3(0, .15f, 0), .9f);
        fireworks = Cloud("Fireworks", softMat, Color.white, Color.white, 2.4f, 2.2f, 0, Vector3.one, Vector3.zero, 0);
        var main = fireworks.main; main.startSpeed = new ParticleSystem.MinMaxCurve(8, 22); main.gravityModifier = .35f; main.prewarm = false; main.maxParticles = 1000;
        var shape = fireworks.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 1;
        var drag = fireworks.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.2f;
    }

    // ---------- every frame ----------
    void Update() {
        float t = Time.time;
        foreach (var n in neons) {
            bool flicker = Mathf.PerlinNoise(n.phase, t * 9) > .8f && Mathf.PerlinNoise(n.phase + 40, t * .3f) > .65f;
            n.m.SetVector("_EmissionColor", n.glow * (flicker ? .4f : 1 + .1f * Mathf.Sin(t * 2 + n.phase)));
        }
        if (t >= nextCheck) { nextCheck = t + .25f; Check(); }
        if (!view) return;
        var at = view.transform.position;
        air.position = at + Vector3.up * 2;
        var leafFlow = leaves.emission; leafFlow.enabled = at.y > -5; // no falling leaves in the cave
        if (t > nextFirework && at.y > -5) {
            nextFirework = t + Random.Range(3f, 8f);
            var dir = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            fireworks.transform.position = at + dir * Random.Range(110f, 180f) + Vector3.up * Random.Range(55f, 95f);
            var main = fireworks.main; main.startColor = Color.HSVToRGB(Random.value, .75f, 1);
            fireworks.Emit(130);
        }
    }
    void Check() {
        if (cameras.Length < Camera.allCamerasCount) cameras = new Camera[Camera.allCamerasCount];
        int count = Camera.GetAllCameras(cameras);
        view = null;
        bool playing = false;
        for (int i = 0; i < count; i++) {
            var c = cameras[i]; string n = c.name;
            if (n == "MapCamera") { // the minimap drew the whole city a second time at full quality
                c.renderingPath = RenderingPath.VertexLit; c.cullingMask &= ~(1 << Small); c.useOcclusionCulling = false;
                continue;
            }
            if (n != "FPSCamera" && n != "IntroCam" && n != "Main Camera") continue;
            if (n != "Main Camera") playing = true;
            if (!view || c.depth > view.depth) view = c;
            if (n == "FPSCamera" && tuned != c) {
                tuned = c;
                var far = c.layerCullDistances; far[Small] = 160; c.layerCullDistances = far;
            }
        }
        if (!view) return;
        var at = view.transform.position;
        foreach (var l in lamps) {
            if (!l.light) continue;
            float k = playing ? Mathf.Clamp01((75 - Vector3.Distance(at, l.light.transform.position)) / 20) : 1;
            l.light.enabled = k > 0; l.light.intensity = l.power * k;
        }
        if (Vector3.Distance(at, probeAt) > 25) { probeAt = at; probe.transform.position = at + Vector3.up * 3; probe.RenderProbe(); }
    }
}
