using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
// The town is a small loop: leave one side and you come back on the other. Downtown keeps its full size and is walled off (Zones.cs).
// Nothing saved is changed: the outer ring is switched off when the game starts.
public class Globe : MonoBehaviour {
    public const float MinX = -240, MaxX = 240, MinZ = -440, MaxZ = 240, W = MaxX - MinX, H = MaxZ - MinZ;
    public static bool On;
    Material ground;

    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Boot; SceneManager.sceneLoaded += Boot; }
    static void Boot(Scene scene, LoadSceneMode mode) { if (mode != LoadSceneMode.Single) return;
        var city = GameObject.Find("City");
        On = city;
        if (!city) return;
        var globe = new GameObject("Globe").AddComponent<Globe>();
        globe.Cut(city.transform);
    }
    static bool Outside(Vector3 c) => c.y > -5 && (c.x < MinX - .5f || c.x >= MaxX || c.z < MinZ - .5f || c.z >= MaxZ);

    void Cut(Transform city) {
        Zones.Build(city);
        foreach (Transform t in city) {
            if (t.name == "Train") continue;
            if (t.name == "Edge") t.gameObject.SetActive(false); // the old walls round the map
            else if (t.name == "Geometry") {
                foreach (Transform g in t) {
                    if (g.GetComponent<Mover>() || !g.TryGetComponent<Renderer>(out var r)) continue;
                    if (!ground && g.name.StartsWith("x_ground")) ground = r.sharedMaterial;
                    var b = r.bounds;
                    if (b.max.y < -3) continue; // the underground stays as it is
                    bool gone = b.max.x <= MinX || b.min.x >= MaxX || b.max.z <= MinZ || b.min.z >= MaxZ;
                    bool sticks = b.min.x < MinX - .05f || b.max.x > MaxX + .05f || b.min.z < MinZ - .05f || b.max.z > MaxZ + .05f;
                    // flags and ads hang from the buildings: at the edge they would be left floating
                    if (gone || (sticks && (g.name.StartsWith("D_Hang") || g.name.StartsWith("D_Ad")))) g.gameObject.SetActive(false);
                    else if (sticks) Trim(g.GetComponent<MeshFilter>()); // cut roads and ground exactly at the edge
                }
            } else if (t.name == "Lamps") {
                foreach (Transform l in t) if (Outside(l.position)) l.gameObject.SetActive(false);
            } else if (Outside(t.position)) t.gameObject.SetActive(false);
        }
        // the strip behind downtown had ground only from the ring we removed
        foreach (int s in new[] { -1, 1 }) {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "EdgeGround"; slab.transform.SetParent(transform);
            slab.transform.position = new Vector3(s * 195, -.27f, MinZ + 10);
            slab.transform.localScale = new Vector3(90, .5f, 20);
            if (ground) slab.GetComponent<Renderer>().sharedMaterial = ground;
        }
        Apron();
        Copy(city);
    }

    struct Vert { public Vector3 pos, normal, world; public Vector2 uv; }
    static Vert Mix(Vert a, Vert b, float t) => new Vert {
        pos = Vector3.Lerp(a.pos, b.pos, t), normal = Vector3.Lerp(a.normal, b.normal, t).normalized,
        world = Vector3.Lerp(a.world, b.world, t), uv = Vector2.Lerp(a.uv, b.uv, t) };

    // keeps the part of a polygon where sign * world[axis] <= limit
    static List<Vert> Slice(List<Vert> poly, int axis, float sign, float limit) {
        var result = new List<Vert>();
        for (int i = 0; i < poly.Count; i++) {
            Vert a = poly[i], b = poly[(i + 1) % poly.Count];
            float da = sign * a.world[axis] - limit, db = sign * b.world[axis] - limit;
            if (da <= 0) result.Add(a);
            if ((da <= 0) != (db <= 0)) result.Add(Mix(a, b, da / (da - db)));
        }
        return result;
    }

    // cuts a mesh exactly at the edges, so big roads and ground don't overlap their copies
    static void Trim(MeshFilter filter) {
        if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return;
        var source = filter.sharedMesh;
        var p = source.vertices; var n = source.normals; var uv = source.uv;
        var matrix = filter.transform.localToWorldMatrix;
        var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
        var subs = new List<List<int>>();
        for (int s = 0; s < source.subMeshCount; s++) {
            var tri = source.GetTriangles(s); var list = new List<int>(); subs.Add(list);
            for (int i = 0; i < tri.Length; i += 3) {
                var poly = new List<Vert>(3);
                for (int k = 0; k < 3; k++) {
                    int v = tri[i + k];
                    poly.Add(new Vert { pos = p[v], normal = n.Length > v ? n[v] : Vector3.up,
                        uv = uv.Length > v ? uv[v] : Vector2.zero, world = matrix.MultiplyPoint3x4(p[v]) });
                }
                poly = Slice(poly, 0, -1, -MinX); poly = Slice(poly, 0, 1, MaxX);
                poly = Slice(poly, 2, -1, -MinZ); poly = Slice(poly, 2, 1, MaxZ);
                int first = verts.Count;
                foreach (var v in poly) { verts.Add(v.pos); normals.Add(v.normal); uvs.Add(v.uv); }
                for (int k = 2; k < poly.Count; k++) { list.Add(first); list.Add(first + k - 1); list.Add(first + k); }
            }
        }
        var mesh = new Mesh { name = source.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
        mesh.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
        filter.sharedMesh = mesh;
    }

    // ---------- the town again past every edge, so it looks endless ----------
    // Made from the original objects, before anything merges or hides them.
    const float Margin = 450; // how far past an edge the copies reach
    readonly List<MeshRenderer> ghosts = new();

    void Copy(Transform city) {
        var groups = new Dictionary<(int, int, int, Material), List<CombineInstance>>();
        int objects = 0;
        var stations = GameObject.Find("ClawStations");
        foreach (var root in new[] { city.Find("Geometry"), stations ? stations.transform : null }) {
            if (!root) continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) { // switched-off (cut) objects are skipped
                var filter = r.GetComponent<MeshFilter>(); // signs made of text have none
                if (!r.enabled || !filter || !filter.sharedMesh || r.bounds.max.y < -3) continue;
                if (r.GetComponentInParent<Mover>() || r.GetComponentInParent<Rigidbody>() || r.GetComponentInParent<Blink>()) continue;
                var c = r.bounds.center; var mats = r.sharedMaterials; objects++;
                for (int s = 0; s < filter.sharedMesh.subMeshCount && s < mats.Length; s++) {
                    if (!mats[s]) continue;
                    var key = (Mathf.FloorToInt(c.x / 96), Mathf.FloorToInt(c.z / 96), r.gameObject.layer, mats[s]);
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = r.transform.localToWorldMatrix });
                }
            }
        }
        var centre = new Vector3((MinX + MaxX) / 2, 0, (MinZ + MaxZ) / 2);
        foreach (var g in groups) {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(g.Value.ToArray(), true, true);
            int layer = g.Key.Item3;
            float margin = layer == 8 ? 170 : Margin; // little things only close by
            var area = new Bounds(centre, new Vector3(W + margin * 2, 1000, H + margin * 2));
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++) {
                    var shift = new Vector3(x * W, 0, z * H);
                    var b = mesh.bounds; b.center += shift;
                    if ((x == 0 && z == 0) || !area.Intersects(b)) continue;
                    var o = new GameObject("Ghost") { layer = layer };
                    o.transform.SetParent(transform); o.transform.position = shift;
                    o.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var copy = o.AddComponent<MeshRenderer>();
                    copy.sharedMaterial = g.Key.Item4; copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ghosts.Add(copy);
                }
        }
        Debug.Log($"Globe: copied {objects} city objects into {ghosts.Count} pieces past the edges");
    }

    // plain ground far beyond the copies, so there is never a drop into the sky
    void Apron() {
        float cx = (MinX + MaxX) / 2, cz = (MinZ + MaxZ) / 2;
        const float Big = 2000;
        Slab(new Vector3(MinX - Big / 2, -1.1f, cz), new Vector3(Big, 1, H + Big * 2));
        Slab(new Vector3(MaxX + Big / 2, -1.1f, cz), new Vector3(Big, 1, H + Big * 2));
        Slab(new Vector3(cx, -1.1f, MinZ - Big / 2), new Vector3(W, 1, Big));
        Slab(new Vector3(cx, -1.1f, MaxZ + Big / 2), new Vector3(W, 1, Big));
    }
    void Slab(Vector3 at, Vector3 size) {
        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "FarGround"; slab.transform.SetParent(transform);
        Destroy(slab.GetComponent<Collider>());
        slab.transform.position = at; slab.transform.localScale = size;
        if (ground) slab.GetComponent<Renderer>().sharedMaterial = ground;
    }

    IEnumerator Start() {
        yield return null; yield return null; yield return null;
        Match();
        foreach (var p in FindObjectsOfType<ClawPrize>(true)) Pv.Swap(p.gameObject, p.id);
    }

    // Give the copies the very same materials as the real city (brick, rock, rust, windows...).
    // CityBoost keeps one improved material per original, so asking it again returns that same one.
    void Match() {
        var boost = FindObjectOfType<CityBoost>();
        if (!boost) { Debug.LogWarning("Globe: CityBoost not found, the copies keep their plain colours"); return; }
        foreach (var g in ghosts)
            if (g.sharedMaterial) g.sharedMaterial = boost.Copy(g.sharedMaterial);
        Debug.Log($"Globe: textured {ghosts.Count} copied pieces");
    }

    // ---------- distances on a loop (surface only; The Sink does not wrap) ----------
    public static Vector3 Delta(Vector3 from, Vector3 to) {
        var d = to - from;
        if (!On || from.y < -5 || to.y < -5) return d;
        d.x = Mathf.Repeat(d.x + W / 2, W) - W / 2; // only east-west: walls close the north and south (Zones)
        return d;
    }
    public static Vector3 Near(Vector3 from, Vector3 to) => from + Delta(from, to);
    public static float Dist(Vector3 a, Vector3 b) => Delta(a, b).magnitude;
    public static Vector3 Wrap(Vector3 p) {
        if (!On || p.y < -5) return p;
        p.x = MinX + Mathf.Repeat(p.x - MinX, W);
        p.z = MinZ + Mathf.Repeat(p.z - MinZ, H);
        return p;
    }
}
