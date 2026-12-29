using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Comic-style art for the speed boost pads: ink hexagon, neon rings, a floating bolt and rising streaks.
// Visual only; the boost trigger is unchanged. Creates itself; nothing to add in the scene.
public class BoostPadArt : MonoBehaviour {
    static readonly Color Ink = new(.05f, .02f, .12f, .92f), Cyan = new(.1f, .95f, 1), Pink = new(1, .15f, .6f),
                          Gold = new(1, .86f, .15f), White = Color.white;
    Transform outer, inner, ripple, bolt;
    readonly List<Transform> streaks = new();
    float phase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => new GameObject("Boost Pad Art Builder").AddComponent<Builder>();

    class Builder : MonoBehaviour {
        IEnumerator Start() {
            for (int i = 0; i < 6; i++) yield return null;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == "BoostGlow") r.enabled = false; // the old flat square
            int n = 0;
            foreach (var trap in FindObjectsByType<Trap>(FindObjectsSortMode.None)) {
                if (trap.kind != TrapKind.Boost) continue;
                var go = new GameObject("BoostArt");
                go.transform.position = new Vector3(trap.transform.position.x, trap.transform.position.y - .4f, trap.transform.position.z);
                go.AddComponent<BoostPadArt>().Build(n++);
            }
            Debug.Log($"Boost pad art: {n} pads");
        }
    }

    void Build(int index) {
        phase = index * .7f;
        Flat("Base", .06f, 0, Ring(0, 3.1f, 6, Ink));
        Flat("Trim", .07f, 1, Ring(2.95f, 3.25f, 6, Pink));
        outer = Flat("Outer", .08f, 2, Dashes(2.25f, 2.7f, 9, Cyan));
        inner = Flat("Inner", .09f, 3, Dashes(1.35f, 1.7f, 5, Gold));
        ripple = Flat("Ripple", .1f, 4, Ring(2.6f, 2.8f, 6, White));

        bolt = new GameObject("Bolt").transform; bolt.SetParent(transform, false);
        Part(bolt, "Shadow", 5, Bolt(1.05f, Pink)).localPosition = new Vector3(.16f, -.14f, .04f);
        Part(bolt, "Outline", 6, Bolt(1.08f, Ink)).localPosition = new Vector3(0, 0, .02f);
        Part(bolt, "Fill", 7, Bolt(.85f, Gold));
        Part(bolt, "Shine", 8, Bolt(.4f, White)).localPosition = new Vector3(-.04f, .1f, -.02f);

        for (int i = 0; i < 14; i++) {
            var s = Part(transform, "Streak", 4, Needle(i % 3 == 0 ? White : i % 3 == 1 ? Cyan : Pink));
            float a = i * 2.39996f, radius = 1.4f + i % 4 * .4f;
            s.localPosition = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
            s.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90, 0);
            streaks.Add(s);
        }
    }

    void Update() {
        float t = Time.time + phase;
        outer.localRotation = Quaternion.Euler(0, t * 70, 0);
        inner.localRotation = Quaternion.Euler(0, -t * 130, 0);
        float k = Mathf.Repeat(t * 1.3f, 1);
        ripple.localScale = Vector3.one * Mathf.Lerp(.25f, 1.15f, k);
        bolt.localPosition = Vector3.up * (2.2f + Mathf.Sin(t * 3) * .2f);
        var cam = Camera.main;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;
        if (cam) {
            var look = bolt.position - cam.transform.position; look.y = 0;
            if (look.sqrMagnitude > .01f) bolt.rotation = Quaternion.LookRotation(look);
        }
        bolt.localScale = Vector3.one * (1 + .1f * Mathf.Max(0, Mathf.Sin(t * 8)));
        for (int i = 0; i < streaks.Count; i++) {
            float u = Mathf.Repeat(t * (.8f + i % 3 * .25f) + i * .37f, 1);
            var p = streaks[i].localPosition; p.y = u * 2.6f; streaks[i].localPosition = p;
            streaks[i].localScale = new Vector3(1, Mathf.Sin(u * Mathf.PI), 1);
        }
    }

    // ---------- mesh helpers ----------
    Transform Flat(string name, float height, int order, Mesh mesh) {
        var t = Part(transform, name, order, mesh);
        t.localPosition = Vector3.up * height;
        return t;
    }
    static readonly Dictionary<int, Material> mats = new();
    static Transform Part(Transform parent, string name, int order, Mesh mesh) {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (!mats.TryGetValue(order, out var m) || !m) mats[order] = m = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3000 + order };
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        return go.transform;
    }
    static Mesh Make(List<Vector3> v, List<int> tri, Color color) {
        var mesh = new Mesh();
        mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
        var colors = new Color[v.Count];
        for (int i = 0; i < colors.Length; i++) colors[i] = color;
        mesh.colors = colors; mesh.RecalculateBounds();
        return mesh;
    }
    static void Arc(List<Vector3> v, List<int> tri, float inR, float outR, float from, float to) {
        int i = v.Count;
        Vector3 P(float a, float r) => new(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        v.Add(P(from, inR)); v.Add(P(from, outR)); v.Add(P(to, outR)); v.Add(P(to, inR));
        tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }
    static Mesh Ring(float inR, float outR, int sides, Color color) {
        var v = new List<Vector3>(); var tri = new List<int>();
        for (int s = 0; s < sides; s++) Arc(v, tri, inR, outR, s * Mathf.PI * 2 / sides, (s + 1) * Mathf.PI * 2 / sides);
        return Make(v, tri, color);
    }
    static Mesh Dashes(float inR, float outR, int count, Color color) {
        var v = new List<Vector3>(); var tri = new List<int>();
        for (int s = 0; s < count; s++) Arc(v, tri, inR, outR, s * Mathf.PI * 2 / count, (s + .6f) * Mathf.PI * 2 / count);
        return Make(v, tri, color);
    }
    static Mesh Bolt(float size, Color color) {
        var v = new List<Vector3> { new(.2f, 1), new(-.55f, -.08f), new(-.08f, -.08f), new(-.22f, -1), new(.55f, .2f), new(.08f, .2f) };
        for (int i = 0; i < v.Count; i++) v[i] *= size;
        return Make(v, new List<int> { 0, 2, 1, 0, 5, 2, 2, 4, 3, 2, 5, 4 }, color);
    }
    static Mesh Needle(Color color) => Make(
        new List<Vector3> { new(-.07f, .45f), new(0, 1.3f), new(.07f, .45f), new(0, 0) },
        new List<int> { 0, 1, 2, 0, 2, 3 }, color);
}
