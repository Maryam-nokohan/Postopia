using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
// Sticky gum: a thief spits it onto the street in front of them. It holds the first POSTMAN who steps on it;
// thieves walk straight over. Postmen can see it, jump over it, or cross it with Shield Gum.
public partial class Player {
    // ---------- tuning ----------
    const float GumThrow = 4, GumFlight = .4f;         // metres; seconds in the air
    const float GumRadius = 1.3f, GumHeight = .5f;     // feet higher than this are jumping over it
    const float GumTime = 4;                           // seconds stuck
    public static readonly Color GumPink = new(1, .3f, .68f);

    struct Patch { public int id; public Vector3 from, at; public double armed; public Player thief; }
    static readonly List<Patch> gum = new();                         // server
    static readonly Dictionary<int, GameObject> blobs = new();       // every computer
    static int nextGum;
    GumFeet gumFeet;

    bool Stuck => Game.I && stickyUntil.Value > Game.I.Now;

    // ---------- server ----------
    void ThrowGum(Game g) {
        var ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (ahead == Vector3.zero) ahead = Vector3.forward; // on a wall, looking straight up
        Vector3 from = transform.position + Vector3.up * .5f, to = from + ahead * GumThrow;
        if (Physics.Linecast(from, to, out var wall, ~(1 << 2), QueryTriggerInteraction.Ignore)) to = wall.point - ahead * .9f;
        var p = new Patch { id = ++nextGum, from = from, at = Ground(to), armed = g.Now + GumFlight, thief = this };
        gum.Add(p); Gesture(Act.Throw); GumClientRpc(p.id, p.from, p.at);
    }
    void GumTick(Game g) {
        if (!g.running.Value) { ClearGum(); return; }
        if (!IsPostman || Stuck || Shielded) return;
        var feet = transform.position + Vector3.down;
        for (int i = 0; i < gum.Count; i++) {
            var to = feet - gum[i].at;
            if (g.Now < gum[i].armed || Mathf.Abs(to.y) > GumHeight || new Vector2(to.x, to.z).magnitude > GumRadius) continue;
            stickyUntil.Value = g.Now + GumTime;
            TellClientRpc("Yuck! Stuck in sticky gum!");
            g.Note(2, this, $"{storyName} walked straight into sticky gum", Stat.None);
            if (gum[i].thief) gum[i].thief.TellClientRpc("Your gum caught a postman!");
            GumGoneClientRpc(gum[i].id, true); gum.RemoveAt(i);
            return;
        }
    }
    void ClearGum() {
        foreach (var p in gum) GumGoneClientRpc(p.id, false);
        gum.Clear();
    }
    // someone who joins during a match has to see the gum that is already there
    IEnumerator SendGum() {
        yield return new WaitForSeconds(.5f);
        var only = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } } };
        foreach (var p in gum) GumClientRpc(p.id, p.at, p.at, only);
    }

    // ---------- everyone ----------
    [ClientRpc] void GumClientRpc(int id, Vector3 from, Vector3 at, ClientRpcParams to = default) {
        if (blobs.TryGetValue(id, out var old) && old) return;
        blobs[id] = GumPatch.Make(id, from, at, GumFlight);
    }
    [ClientRpc] void GumGoneClientRpc(int id, bool caught) {
        if (blobs.TryGetValue(id, out var b) && b) {
            if (caught) Fx.Burst(b.transform.position + Vector3.up * .2f, GumPink, 40);
            Destroy(b);
        }
        blobs.Remove(id);
    }
    void GumVisual() {
        if (Stuck == (bool)gumFeet) return;
        if (Stuck) gumFeet = GumFeet.Make(transform);
        else Destroy(gumFeet.gameObject);
    }
    static void ForgetGum() { // the player at this computer left the match
        foreach (var o in blobs.Values) if (o) Destroy(o);
        blobs.Clear(); gum.Clear();
    }
}

// The splat on the street: a wad flies over, spreads out, then lies there wobbling with a few bubbles on it.
public class GumPatch : MonoBehaviour {
    static Material shiny; static Mesh ball;
    static Material Shiny {
        get {
            if (shiny) return shiny;
            shiny = new Material(Shader.Find("Standard")) { color = Player.GumPink };
            shiny.SetFloat("_Glossiness", .88f);
            shiny.EnableKeyword("_EMISSION"); shiny.SetColor("_EmissionColor", Player.GumPink * .3f); // still readable in the dark city
            return shiny;
        }
    }
    static Mesh Ball { // borrowed from Unity's own sphere
        get {
            if (ball) return ball;
            var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); ball = o.GetComponent<MeshFilter>().sharedMesh; Destroy(o);
            return ball;
        }
    }
    static Transform Part(Transform parent, Mesh mesh, Vector3 at, Vector3 size) {
        var o = new GameObject("Gum"); o.transform.SetParent(parent, false);
        o.transform.localPosition = at; o.transform.localScale = size;
        o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterial = Shiny;
        return o.transform;
    }

    Vector3 from, at; float flight, age; Transform wad, splat; Mesh own;
    readonly List<(Transform t, float size, float phase)> bubbles = new();

    public static GameObject Make(int seed, Vector3 from, Vector3 at, float flight) {
        var p = new GameObject("StickyGum").AddComponent<GumPatch>();
        p.transform.position = at; p.from = from; p.at = at; p.flight = from == at ? 0 : flight;
        if (Physics.Raycast(at + Vector3.up, Vector3.down, out var floor, 2, ~(1 << 2), QueryTriggerInteraction.Ignore))
            p.transform.rotation = Quaternion.FromToRotation(Vector3.up, floor.normal); // lies flat on ramps
        p.Build(new System.Random(seed * 7919));
        return p.gameObject;
    }
    public static Transform Blob(Transform parent, int seed, float size) { // a small splat, for shoes
        var mesh = Splat(new System.Random(seed), size, .09f);
        var t = Part(parent, mesh, Vector3.zero, Vector3.one);
        t.gameObject.AddComponent<OwnMesh>().mesh = mesh;
        return t;
    }
    void Build(System.Random r) {
        float Next(float a, float b) => a + (float)r.NextDouble() * (b - a);
        splat = new GameObject("Splat").transform; splat.SetParent(transform, false);
        Part(splat, own = Splat(r, 1.05f, .13f), Vector3.up * .01f, Vector3.one);
        for (int i = 0; i < 6; i++) { // droplets that flew off
            float a = Next(0, Mathf.PI * 2), d = Next(1.25f, 1.6f), s = Next(.1f, .24f);
            Part(splat, Ball, new Vector3(Mathf.Cos(a) * d, .01f, Mathf.Sin(a) * d), new Vector3(s, s * .45f, s));
        }
        for (int i = 0; i < 4; i++) {
            float a = i * 1.6f + Next(0, 1), d = Next(.15f, .55f), s = Next(.16f, .34f);
            bubbles.Add((Part(splat, Ball, new Vector3(Mathf.Cos(a) * d, .11f, Mathf.Sin(a) * d), Vector3.one * s), s, Next(0, 6)));
        }
        wad = Part(transform, Ball, Vector3.zero, Vector3.one * .28f);
        Update();
    }
    // a puddle with rounded edges and fat arms, different every time
    static Mesh Splat(System.Random r, float size, float height) {
        const int Around = 72, Rings = 9;
        int arms = 7 + r.Next(3); var arm = new (float a, float len, float wide)[arms];
        for (int i = 0; i < arms; i++) arm[i] = ((i + (float)r.NextDouble() * .6f) / arms * Mathf.PI * 2, .16f + (float)r.NextDouble() * .4f, .13f + (float)r.NextDouble() * .08f);
        var v = new Vector3[1 + Around * Rings]; var tri = new List<int>();
        v[0] = Vector3.up * height;
        for (int i = 0; i < Around; i++) {
            float a = i * Mathf.PI * 2 / Around, reach = .7f;
            foreach (var m in arm) { float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, m.a * Mathf.Rad2Deg) * Mathf.Deg2Rad / m.wide; reach += m.len * Mathf.Exp(-d * d); }
            for (int k = 0; k < Rings; k++) {
                float t = Mathf.Sin((k + 1f) / Rings * Mathf.PI / 2); // more rings near the edge, where it curves
                float up = height * Mathf.Sqrt(Mathf.Max(0, 1 - t * t)) * (.8f + .2f * Mathf.Cos(t * 9));
                v[1 + i * Rings + k] = new Vector3(Mathf.Cos(a) * reach * t * size, up, Mathf.Sin(a) * reach * t * size);
            }
            int me = 1 + i * Rings, next = 1 + (i + 1) % Around * Rings;
            tri.AddRange(new[] { 0, next, me });
            for (int k = 0; k < Rings - 1; k++) tri.AddRange(new[] { me + k, next + k, me + k + 1, next + k, next + k + 1, me + k + 1 });
        }
        var mesh = new Mesh { name = "GumSplat", vertices = v }; mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
    void Update() {
        age += Time.deltaTime;
        bool flying = age < flight;
        wad.gameObject.SetActive(flying); splat.gameObject.SetActive(!flying);
        if (flying) {
            float k = age / flight;
            wad.position = Vector3.Lerp(from, at, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .7f;
            wad.localScale = new Vector3(.28f, .28f + .08f * Mathf.Sin(age * 40), .28f);
            return;
        }
        float t = age - flight; // spreads too far, then settles
        float wide = flight > 0 ? 1 - Mathf.Exp(-t * 9) * Mathf.Cos(t * 16) : 1;
        splat.localScale = new Vector3(wide, 1 + Mathf.Exp(-t * 6) * Mathf.Sin(t * 18) * .8f, wide);
        foreach (var b in bubbles) { // swells, pops, starts again
            float k = Mathf.Repeat(age * .35f + b.phase, 1);
            b.t.localScale = Vector3.one * b.size * (k < .9f ? Mathf.SmoothStep(.25f, 1, k / .9f) : Mathf.Lerp(1.25f, .25f, (k - .9f) * 10));
        }
    }
    void OnDestroy() { if (own) Destroy(own); }
}
public class OwnMesh : MonoBehaviour { public Mesh mesh; void OnDestroy() { if (mesh) Destroy(mesh); } }

// Gum on the shoes of a stuck postman, with strings that stretch from the street, snap and stick again.
public class GumFeet : MonoBehaviour {
    const int Strings = 7, Points = 8; const float Snap = 1.5f;
    readonly LineRenderer[] lines = new LineRenderer[Strings]; readonly Vector3[] floor = new Vector3[Strings], shoe = new Vector3[Strings];
    static Material flat;
    public static GumFeet Make(Transform player) {
        var f = new GameObject("GumFeet").AddComponent<GumFeet>();
        f.transform.SetParent(player, false); f.transform.localPosition = Vector3.down * .97f;
        foreach (int s in new[] { -1, 1 }) GumPatch.Blob(f.transform, 5 + s, .3f).localPosition = new Vector3(s * .17f, 0, .05f);
        if (!flat) flat = new Material(Shader.Find("Sprites/Default"));
        for (int i = 0; i < Strings; i++) {
            var l = f.lines[i] = new GameObject("GumString").AddComponent<LineRenderer>();
            l.transform.SetParent(f.transform, false); l.sharedMaterial = flat; l.positionCount = Points; l.numCapVertices = 3;
            l.startColor = l.endColor = Color.Lerp(Player.GumPink, Color.white, i % 3 * .15f);
            f.shoe[i] = new Vector3((i % 2 == 0 ? -.17f : .17f) + Random.Range(-.08f, .08f), Random.Range(.06f, .22f), Random.Range(-.1f, .15f));
            f.Stick(i);
        }
        return f;
    }
    void Stick(int i) {
        var out2 = Random.insideUnitCircle * .55f;
        var p = transform.position + new Vector3(out2.x, .5f, out2.y);
        floor[i] = Physics.Raycast(p, Vector3.down, out var h, 1.5f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point : p + Vector3.down * .5f;
    }
    void LateUpdate() {
        for (int i = 0; i < Strings; i++) {
            var top = transform.TransformPoint(shoe[i]);
            float length = Vector3.Distance(top, floor[i]);
            if (length > Snap * (.7f + i * .06f)) { Stick(i); length = Vector3.Distance(top, floor[i]); }
            float pulled = length / Snap; // thin in the middle when it is stretched
            lines[i].widthCurve = new AnimationCurve(new Keyframe(0, .07f), new Keyframe(.5f, Mathf.Lerp(.05f, .012f, pulled)), new Keyframe(1, .12f));
            for (int k = 0; k < Points; k++) {
                float t = k / (Points - 1f);
                lines[i].SetPosition(k, Vector3.Lerp(top, floor[i], t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * .06f * (1 - pulled));
            }
        }
    }
}
