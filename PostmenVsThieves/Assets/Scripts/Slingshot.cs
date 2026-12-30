using System;
using System.Collections.Generic;
using UnityEngine;
// The thief's slingshot: code-built art, and the grab -> draw -> release -> reload motion of both hands.
[DefaultExecutionOrder(205)] // after HandAnim (200) has posed the arms
public class Slingshot : MonoBehaviour {
    const float Release = .36f, Grab = 1.02f, Loaded = 1.7f;
    // wrist places in metres from the eyes: right, up, forward. Tune these if the hands sit wrong on your model.
    static readonly Vector3 LeftRest = new(-.1f, -.18f, .45f), LeftAim = new(-.08f, -.15f, .5f);
    static readonly (float t, Vector3 r)[] RightKeys = {
        (0, new(.05f, -.2f, .37f)), (.28f, new(.13f, -.15f, .25f)), (Release, new(.13f, -.15f, .25f)),
        (.52f, new(.19f, -.14f, .22f)), (.9f, new(.27f, -.37f, .32f)), (1.15f, new(.22f, -.33f, .4f)),
        (Loaded, new(.05f, -.2f, .37f)) };

    Transform owner, frame, fork, pouch, stone, bandL, bandR, tipL, tipR;
    HandAnim hands; bool firstPerson, remote; float startAt = -100; Action<Vector3> onRelease;
    readonly List<(Transform bone, Quaternion rest)> bent = new();
    public Vector3 Muzzle => pouch.position;
    float introRelease = -1;
    public void AimForIntro(float seconds) { introRelease = Time.time + seconds; startAt = introRelease - Release; }
    float T => Time.time < introRelease ? Mathf.Lerp(0, Release, Mathf.Clamp01(1 - (introRelease - Time.time) / 1.55f)) : Time.time - startAt;

    public static Slingshot Create(GameObject root, Transform owner, Transform frame, bool firstPerson) {
        var s = root.AddComponent<Slingshot>();
        s.owner = owner; s.frame = frame; s.firstPerson = firstPerson; s.remote = !firstPerson;
        s.Build();
        return s;
    }

    // false means the hands can't animate right now, so the caller should throw at once
    public bool Fire(Action<Vector3> release) {
        if (!isActiveAndEnabled || !hands || hands.Busy) return false;
        startAt = Time.time; onRelease = release;
        return true;
    }
    // what other players see: the frog takes the slingshot out, lets fly, and puts it away
    public void PlayRemote() {
        gameObject.SetActive(true);
        startAt = Time.time - Release + .08f; onRelease = null;
    }

    void OnDisable() { Unbend(); onRelease = null; startAt = -100; }

    void Update() {
        Unbend(); // before the animation clips run, so finger bends never pile up
        if (!hands) {
            hands = owner.GetComponentInChildren<HandAnim>();
            if (hands && firstPerson) foreach (var part in GetComponentsInChildren<Transform>(true)) part.gameObject.layer = hands.LeftHand ? hands.LeftHand.gameObject.layer : 0;
        }
        if (!hands) return;
        float t = T;
        float aim = t < Loaded ? Mathf.SmoothStep(0, 1, Mathf.Min(t / .25f, (Loaded - t) / .8f)) : 0;
        var left = Vector3.Lerp(LeftRest, LeftAim, aim);
        if (t > Release && t < Release + .25f) left.z += Mathf.Sin((t - Release) / .25f * Mathf.PI) * .035f; // kick
        var right = RightKeys[0].r;
        for (int i = 0; i < RightKeys.Length - 1; i++)
            if (t >= RightKeys[i].t && t < RightKeys[i + 1].t)
                right = Vector3.Lerp(RightKeys[i].r, RightKeys[i + 1].r, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RightKeys[i].t, RightKeys[i + 1].t, t)));
        if (t >= Loaded) right.y += Mathf.Sin(Time.time * 2.4f) * .004f;
        hands.Drive(right, left);
    }

    void LateUpdate() {
        float t = T;
        if (remote && t >= .9f) { gameObject.SetActive(false); return; }
        var f = frame.rotation;
        var lh = hands ? hands.LeftHand : null; var rh = hands ? hands.RightHand : null;
        var grip = lh ? PalmPoint(lh, .85f) + f * new Vector3(.022f, 0, 0) : transform.position;
        fork.SetPositionAndRotation(grip, f * Quaternion.Euler(12, 0, -8));
        var pinch = rh ? PalmPoint(rh, 1.15f) : grip + f * new Vector3(.1f, -.02f, -.08f);

        // the pouch stays in the fingers until release, snaps past the fork, and is picked up again
        var mid = (tipL.position + tipR.position) / 2;
        var slack = mid + f * new Vector3(0, -.07f, -.03f);
        Vector3 at;
        bool inHand = t < Release || t >= Loaded;
        if (inHand) at = pinch;
        else if (t < 1.3f) {
            float u = t - Release;
            at = slack + (mid + f * Vector3.forward * .09f - slack) * (Mathf.Exp(-9 * u) * Mathf.Cos(38 * u));
            if (u < .05f) at = Vector3.Lerp(pinch, at, u / .05f);
        } else at = Vector3.Lerp(slack, pinch, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.3f, Loaded, t)));
        pouch.position = at;
        var pull = mid - at;
        pouch.rotation = pull.sqrMagnitude > .0001f ? Quaternion.LookRotation(pull, f * Vector3.up) : f;
        Band(bandL, tipL.position, pouch.TransformPoint(-.027f, 0, 0));
        Band(bandR, tipR.position, pouch.TransformPoint(.027f, 0, 0));

        stone.gameObject.SetActive(t < Release || t >= Grab);
        stone.position = t >= Grab && t < Loaded ? pinch : pouch.TransformPoint(0, 0, .012f);

        if (lh) Curl(lh, grip + f * new Vector3(.02f, 0, 0), 38);
        if (rh) {
            bool open = t > Release && t < Grab - .1f;
            if (!open) Curl(rh, pinch, 30);
        }

        if (onRelease != null && t >= Release) { var go = onRelease; onRelease = null; go(tipL.position * .5f + tipR.position * .5f); }
    }

    Vector3 PalmPoint(Transform hand, float along) {
        foreach (Transform c in hand)
            if (c.name.EndsWith("Middle1") || c.name.EndsWith("Index1")) return Vector3.LerpUnclamped(hand.position, c.position, along);
        return hand.position + frame.forward * .08f * along;
    }

    // bend every finger joint toward the thing being held
    void Curl(Transform hand, Vector3 to, float degrees) {
        foreach (var bone in hand.GetComponentsInChildren<Transform>()) {
            if (bone == hand || bone.childCount == 0) continue;
            var n = bone.name;
            if (!(n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Pinky"))) continue;
            bent.Add((bone, bone.localRotation));
            var bend = Quaternion.FromToRotation(bone.GetChild(0).position - bone.position, to - bone.position);
            bone.rotation = Quaternion.RotateTowards(Quaternion.identity, bend, degrees) * bone.rotation;
        }
    }
    void Unbend() {
        foreach (var b in bent) if (b.bone) b.bone.localRotation = b.rest;
        bent.Clear();
    }

    // ---------- art ----------
    static void Band(Transform band, Vector3 a, Vector3 b) {
        var d = b - a; float len = d.magnitude;
        band.position = a; if (len > .001f) band.rotation = Quaternion.LookRotation(d);
        float thick = Mathf.Lerp(.0085f, .005f, Mathf.InverseLerp(.08f, .28f, len)); // rubber thins as it stretches
        band.localScale = new Vector3(thick, thick * .55f, len);
    }

    void Build() {
        var wood = Mat("Wood", new Color(.36f, .18f, .07f), new Color(.72f, .46f, .22f), (x, y) => Mathf.PerlinNoise(x * 14, y * 2.5f) * .75f + Mathf.PerlinNoise(x * 60, y * 7) * .25f, .35f);
        var twine = Mat("Twine", new Color(.45f, .34f, .18f), new Color(.93f, .8f, .52f), (x, y) => Mathf.PerlinNoise(x * 30, y * 90), .1f);
        var leather = Mat("Leather", new Color(.2f, .09f, .04f), new Color(.48f, .25f, .12f), (x, y) => Mathf.PerlinNoise(x * 22, y * 22), .25f);
        var rubber = Mat("Rubber", new Color(.6f, .05f, .04f), new Color(.9f, .16f, .09f), (x, y) => Mathf.PerlinNoise(x * 8, y * 8), .55f);

        fork = Empty("Fork", transform);
        Part("Handle", fork, Tube(new[] { V(0, -.085f, 0), V(.003f, -.04f, 0), V(-.002f, .01f, 0), V(0, .045f, 0) }, .018f, .016f), wood);
        foreach (int s in new[] { -1, 1 }) {
            var arm = new[] { V(0, .032f, 0), V(s * .03f, .065f, 0), V(s * .052f, .105f, -.002f), V(s * .058f, .15f, 0) };
            Part("Arm", fork, Tube(arm, .0145f, .0095f), wood);
            Part("Lashing", fork, Tube(Coil(V(s * .056f, .128f, 0), V(s * .0575f, .147f, 0), .0118f, 5), .0028f, .0028f), twine);
            var tip = Empty("Tip", fork); tip.localPosition = V(s * .058f, .141f, -.012f);
            if (s < 0) tipL = tip; else tipR = tip;
        }
        Part("Grip", fork, Tube(Coil(V(0, -.065f, 0), V(0, -.008f, 0), .0185f, 9), .0038f, .0038f), leather);
        Part("Knot", fork, Tube(Coil(V(0, .024f, 0), V(0, .044f, 0), .0172f, 3), .0032f, .0032f), twine);

        pouch = Empty("Pouch", transform);
        var cup = new Vector3[9];
        for (int i = 0; i < 9; i++) { float a = (i / 8f - .5f) * 2.2f; cup[i] = V(Mathf.Sin(a) * .03f, 0, (Mathf.Cos(a) - 1) * -.022f - .014f); }
        var leatherCup = Part("Leather", pouch, Tube(cup, .007f, .007f), leather);
        leatherCup.localScale = V(1, 2.4f, 1);

        var strip = Tube(new[] { V(0, 0, 0), V(0, 0, .5f), V(0, 0, 1) }, .5f, .5f);
        bandL = Part("BandL", transform, strip, rubber); bandR = Part("BandR", transform, strip, rubber);
        stone = MakeStone(transform, .042f).transform;
    }

    public static GameObject MakeStone(Transform parent, float size) {
        var rock = Mat("Rock", new Color(.27f, .28f, .3f), new Color(.72f, .71f, .66f), (x, y) => Mathf.PerlinNoise(x * 9, y * 9) * .7f + Mathf.PerlinNoise(x * 45, y * 45) * .3f, .15f);
        var t = Part("Stone", parent, Rock(), rock);
        t.localScale = Vector3.one * size;
        return t.gameObject;
    }

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static Transform Empty(string name, Transform parent) {
        var t = new GameObject(name).transform; t.SetParent(parent, false); return t;
    }
    static Transform Part(string name, Transform parent, Mesh mesh, Material mat) {
        var t = Empty(name, parent); t.gameObject.layer = parent ? parent.gameObject.layer : 0;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return t;
    }

    static readonly Dictionary<string, Material> mats = new();
    static Material Mat(string name, Color dark, Color light, Func<float, float, float> tone, float gloss) {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var tex = new Texture2D(128, 128);
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            tex.SetPixel(x, y, Color.Lerp(dark, light, Mathf.InverseLerp(.25f, .75f, tone(x / 128f, y / 128f))));
        tex.Apply();
        m = new Material(Shader.Find("Standard")) { name = name, mainTexture = tex };
        m.SetFloat("_Glossiness", gloss);
        // a little self light, so it still reads in the night city
        m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * .2f);
        return mats[name] = m;
    }

    static Vector3[] Coil(Vector3 a, Vector3 b, float radius, int turns) {
        var p = new Vector3[turns * 12 + 1];
        var q = Quaternion.FromToRotation(Vector3.up, b - a);
        for (int i = 0; i < p.Length; i++) {
            float k = i / (p.Length - 1f), w = k * turns * Mathf.PI * 2;
            p[i] = Vector3.Lerp(a, b, k) + q * new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * radius;
        }
        return p;
    }

    // a round tube along the points, closed at both ends
    static Mesh Tube(Vector3[] p, float r0, float r1) {
        const int sides = 10;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        var normal = Vector3.zero;
        for (int i = 0; i < p.Length; i++) {
            var dir = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
            normal = i == 0 ? Vector3.Cross(dir, Mathf.Abs(dir.z) < .9f ? Vector3.forward : Vector3.up).normalized : Vector3.ProjectOnPlane(normal, dir).normalized;
            var side = Vector3.Cross(dir, normal);
            float k = i / (p.Length - 1f), r = Mathf.Lerp(r0, r1, k);
            for (int s = 0; s <= sides; s++) {
                float a = s * Mathf.PI * 2 / sides;
                v.Add(p[i] + (normal * Mathf.Cos(a) + side * Mathf.Sin(a)) * r);
                uv.Add(new Vector2(s / (float)sides, k));
            }
        }
        for (int i = 0; i < p.Length - 1; i++) for (int s = 0; s < sides; s++) {
            int a = i * (sides + 1) + s, b = a + sides + 1;
            tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
        }
        foreach (int end in new[] { 0, p.Length - 1 }) {
            int c = v.Count, row = end * (sides + 1);
            v.Add(p[end]); uv.Add(new Vector2(.5f, .5f));
            for (int s = 0; s < sides; s++)
                tri.AddRange(end == 0 ? new[] { c, row + s + 1, row + s } : new[] { c, row + s, row + s + 1 });
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh rockMesh;
    static Mesh Rock() { // a lumpy, flat-faceted pebble, one unit across
        if (rockMesh) return rockMesh;
        const int rows = 7, cols = 10;
        Vector3 P(int y, int x) {
            float a = y * Mathf.PI / rows, b = (x % cols) * Mathf.PI * 2 / cols;
            var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
            float lump = .4f + .28f * Mathf.PerlinNoise(d.x * 2.1f + 3 + d.y, d.z * 2.1f + 7 - d.y);
            return Vector3.Scale(d * lump, new Vector3(1.1f, .85f, 1));
        }
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c) {
            foreach (var q in new[] { a, b, c }) { tri.Add(v.Count); v.Add(q); uv.Add(new Vector2(q.x + q.z * .5f + .5f, q.y + q.z * .5f + .5f)); }
        }
        for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) {
            Vector3 a = P(y, x), b = P(y, x + 1), c = P(y + 1, x), d = P(y + 1, x + 1);
            if (y > 0) Face(a, b, c);
            if (y < rows - 1) Face(b, d, c);
        }
        rockMesh = new Mesh();
        rockMesh.SetVertices(v); rockMesh.SetUVs(0, uv); rockMesh.SetTriangles(tri, 0); rockMesh.RecalculateNormals(); rockMesh.RecalculateBounds();
        return rockMesh;
    }
}
