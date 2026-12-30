using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
// Runs on Play: "MAR" signs become "MARE". The map itself is the original one.
public static class TownShaper {
    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Boot; SceneManager.sceneLoaded += Boot; }
    static void Boot(Scene scene, LoadSceneMode mode) { if (mode != LoadSceneMode.Single) return;
        var city = GameObject.Find("City");
        if (!city) return;
        Rename(city.transform);
        SeparateAdLayers(city.transform);
    }

    // ---------- flickering ad boards ----------
    // Their backing, frame and lettering sit at exactly the same depth, so the screen can't decide
    // which to draw. Each colour with smaller pieces is lifted a hair in front of the bigger ones.
    static void SeparateAdLayers(Transform city) {
        var done = new Dictionary<Mesh, Mesh>();
        foreach (var f in city.GetComponentsInChildren<MeshFilter>(true)) {
            var source = f.sharedMesh;
            if (!source || !source.isReadable || !f.name.StartsWith("D_Ad") || f.name.StartsWith("D_AdPost")) continue;
            if (!done.TryGetValue(source, out var mesh)) {
                mesh = done[source] = Object.Instantiate(source); mesh.name = source.name;
                var v = mesh.vertices; var n = mesh.normals;
                var layers = new List<(float face, int sub)>(); // the biggest single triangle of each colour
                for (int s = 0; s < mesh.subMeshCount; s++) {
                    var tri = mesh.GetTriangles(s); float face = 0;
                    for (int i = 0; i < tri.Length; i += 3)
                        face = Mathf.Max(face, Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).magnitude);
                    layers.Add((face, s));
                }
                layers.Sort((a, b) => b.face.CompareTo(a.face));
                var moved = new bool[v.Length];
                for (int rank = 1; rank < layers.Count; rank++)
                    foreach (int i in mesh.GetTriangles(layers[rank].sub))
                        if (!moved[i]) { moved[i] = true; v[i] += n[i] * (rank * .012f); }
                mesh.vertices = v; mesh.RecalculateBounds();
            }
            f.sharedMesh = mesh;
        }
    }

    // ---------- MAR -> MARE ----------
    static void Rename(Transform city) {
        var data = Resources.Load<TextAsset>("MareMeshes");
        if (!data) return;
        var fixedMeshes = new Dictionary<string, Mesh>();
        using (var r = new BinaryReader(new MemoryStream(data.bytes))) {
            for (int n = r.ReadInt32(); n > 0; n--) {
                string name = r.ReadString(); int count = r.ReadInt32();
                var p = new Vector3[count]; var nor = new Vector3[count]; var uv = new Vector2[count];
                for (int i = 0; i < count; i++) {
                    p[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    nor[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                var mesh = new Mesh { name = name, vertices = p, normals = nor, uv = uv };
                mesh.subMeshCount = r.ReadInt32();
                for (int s = 0; s < mesh.subMeshCount; s++) {
                    var tri = new int[r.ReadInt32()];
                    for (int i = 0; i < tri.Length; i++) tri[i] = r.ReadInt32();
                    mesh.SetTriangles(tri, s);
                }
                fixedMeshes[name] = mesh;
            }
        }
        foreach (var f in city.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh && fixedMeshes.TryGetValue(f.sharedMesh.name, out var m)) f.sharedMesh = m;
    }
}
