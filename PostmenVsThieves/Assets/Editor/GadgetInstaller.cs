using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
// PvT > Install Claw Machines: replaces the vending machines in Game.unity with claw machines.
public static class GadgetInstaller {
    const string Models = "Assets/ClawMachine/Models/", Out = "Assets/Resources/Gadgets/";
    [System.Serializable] class Mat { public string name; public float r, g, b, a, emission, metallic, smoothness; }
    [System.Serializable] class Prize { public string id, label; }
    [System.Serializable] class Manifest { public Mat[] materials; public Prize[] prizes; }
    static Dictionary<string, Material> mats;

    [MenuItem("PvT/Install Claw Machines")]
    static void Install() {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        var data = JsonUtility.FromJson<Manifest>(File.ReadAllText(Models + "manifest.json"));
        Directory.CreateDirectory(Out + "Materials"); AssetDatabase.Refresh();
        mats = data.materials.ToDictionary(d => d.name, MakeMaterial);
        foreach (var p in data.prizes) {
            var w = PrizeObject(p.id, p.label, Vector3.zero, null);
            Object.DestroyImmediate(w.GetComponent<ClawPrize>());
            PrefabUtility.SaveAsPrefabAsset(w, Out + p.id + ".prefab");
            Object.DestroyImmediate(w);
        }

        ReadThiefModels();

        // where machines go: old vending machines, jump pads, and one near each spawn
        var old = Object.FindObjectsOfType<VendingMachine>().Select(v => v.gameObject)
            .Concat(Object.FindObjectsOfType<Trap>().Where(t => t.kind == TrapKind.JumpPad).Select(t => t.gameObject)).ToList();
        var spots = new List<Vector3>();
        foreach (var o in old) {
            var p = o.transform.position; p.y = 0;
            if (spots.All(q => Vector3.Distance(p, q) > 3)) spots.Add(p);
            Object.DestroyImmediate(o);
        }
        Physics.SyncTransforms();
        foreach (var mark in new[] { "PostSpawn", "ThiefSpawn" }) {
            var m = GameObject.Find(mark);
            if (!m) continue;
            var at = m.transform.position; at.y = 0;
            if (spots.Any(q => Vector3.Distance(at, q) < 10)) continue;
            foreach (var off in new[] { new Vector3(0, 0, 6), new Vector3(0, 0, -6), new Vector3(6, 0, 0), new Vector3(-6, 0, 0), new Vector3(8, 0, 8) })
                if (Free(at + off, Quaternion.identity)) { spots.Add(at + off); break; }
        }
        var root = GameObject.Find("ClawStations");
        if (!root) root = new GameObject("ClawStations");
        // teams: machines by a spawn belong to that team, the rest alternate
        int turn = 0;
        foreach (var p in spots.OrderBy(v => v.x).ThenBy(v => v.z)) {
            var yaw = new[] { 0, 90, 180, 270 }.Select(a => Quaternion.Euler(0, a, 0)).FirstOrDefault(q => Free(p, q));
            if (yaw.w == 0 && yaw.y == 0) yaw = Quaternion.identity;   // no free side found
            bool thieves = Near(p, "ThiefSpawn") || (!Near(p, "PostSpawn") && turn++ % 2 == 0);
            var station = thieves ? ThiefStation() : Station(data);
            station.transform.SetParent(root.transform);
            station.transform.SetPositionAndRotation(p, yaw);
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Claw Machines", spots.Count + " gadget machines placed (claw for postmen, Shady Stash for thieves). Press Play, Host, then Enter.", "OK");
    }
    static bool Near(Vector3 p, string mark) {
        var m = GameObject.Find(mark);
        return m && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(m.transform.position.x, m.transform.position.z)) < 11;
    }
    static bool Free(Vector3 p, Quaternion q) => !Physics.CheckBox(p + q * new Vector3(0, 1.5f, 1.2f), new Vector3(.9f, 1.2f, .7f), q, ~0, QueryTriggerInteraction.Ignore);

    static GameObject Station(Manifest data) {
        var machine = new GameObject("Machine");
        var model = Spawn("ClawMachine", machine.transform);
        var c = machine.AddComponent<ClawMachineController>();
        c.bridge = Find(model, "CM_Bridge"); c.carriage = Find(model, "CM_Carriage"); c.head = Find(model, "CM_Head");
        c.fingers = new[] { Find(model, "CM_Finger_0"), Find(model, "CM_Finger_1"), Find(model, "CM_Finger_2") };
        c.left = Find(model, "MK_Left"); c.right = Find(model, "MK_Right"); c.front = Find(model, "MK_Front"); c.back = Find(model, "MK_Back");
        c.cableTop = Find(model, "MK_CableTop"); c.tray = Find(model, "MK_Tray");
        var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cable.name = "Cable";
        Object.DestroyImmediate(cable.GetComponent<Collider>());
        cable.transform.SetParent(machine.transform); cable.GetComponent<Renderer>().sharedMaterial = mats["CM_Dark"];
        c.cable = cable.transform;
        Find(model, "CM_Cabinet").gameObject.AddComponent<MeshCollider>();
        Find(model, "CM_Glass").gameObject.AddComponent<MeshCollider>();
        // only postman prizes: fill every slot with them
        var slots = data.prizes.Select(p => p.id).ToList();
        for (int i = 0; i < slots.Count; i++) {
            string id = slots[i] == "Shoes" ? "Shoes" : i % 2 == 0 ? "BubbleGum" : "EnergyDrink";
            var w = PrizeObject(id, data.prizes.First(p => p.id == id).label, Find(model, "MK_Slot_" + slots[i]).position, machine.transform);
            c.prizes.Add(w.GetComponent<ClawPrize>());
        }
        var light = new GameObject("MachineLight").AddComponent<Light>();
        light.transform.SetParent(machine.transform); light.transform.position = Vector3.up * 1.75f;
        light.type = LightType.Point; light.color = new Color(1, .6f, .9f); light.range = 3; light.intensity = 1.2f;

        var front = c.front.position - c.back.position; front.y = 0;
        machine.transform.rotation = Quaternion.FromToRotation(front.normalized, Vector3.back);
        var station = new GameObject("Vending Claw");
        station.AddComponent<VendingMachine>(); // keeps it on the map and safe from cowboys
        var s = station.AddComponent<ClawStation>(); s.claw = c; s.body = machine.transform;
        machine.transform.SetParent(station.transform);
        machine.transform.localPosition = new Vector3(0, 0, 1.2f);
        return station;
    }
    // ---------- the thief machine and the hinged laptop (from thief.zmodel) ----------
    static Mesh vendorMesh; static Material[] vendorMats;
    static void ReadThiefModels() {
        Directory.CreateDirectory(Out + "Meshes"); AssetDatabase.Refresh();
        using var r = new BinaryReader(File.OpenRead(Models + "thief.zmodel"));
        Vector3 Vec() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        var list = new List<Material>();
        for (int i = 0, n = r.ReadInt32(); i < n; i++) {
            var name = "TV_" + r.ReadString(); var c = Vec(); float metal = r.ReadSingle(), smooth = r.ReadSingle(); var em = Vec(); float a = r.ReadSingle();
            var m = MakeMaterial(new Mat { name = name, r = c.x, g = c.y, b = c.z, a = a, metallic = metal, smoothness = smooth });
            if (em.sqrMagnitude > 0) { m.EnableKeyword("_EMISSION"); m.SetVector("_EmissionColor", em); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            list.Add(m);
        }
        var meshes = new Dictionary<string, (Mesh mesh, Material[] mats, Vector3 at)>();
        for (int i = 0, n = r.ReadInt32(); i < n; i++) {
            var name = r.ReadString(); var at = Vec(); int count = r.ReadInt32();
            var v = new Vector3[count]; var nor = new Vector3[count];
            for (int k = 0; k < count; k++) { v[k] = Vec(); nor[k] = Vec(); }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, normals = nor };
            mesh.subMeshCount = r.ReadInt32();
            var used = new Material[mesh.subMeshCount];
            for (int s = 0; s < used.Length; s++) {
                used[s] = list[r.ReadInt32()];
                var tri = new int[r.ReadInt32()];
                for (int k = 0; k < tri.Length; k++) tri[k] = r.ReadInt32();
                mesh.SetTriangles(tri, s);
            }
            AssetDatabase.CreateAsset(mesh, Out + "Meshes/" + name + ".asset");
            meshes[name] = (mesh, used, at);
        }
        vendorMesh = meshes["vendor"].mesh; vendorMats = meshes["vendor"].mats;
        GameObject Part(string name, (Mesh mesh, Material[] mats, Vector3 at) p, Transform parent) {
            var o = new GameObject(name); o.transform.SetParent(parent, false); o.transform.localPosition = p.at;
            o.AddComponent<MeshFilter>().sharedMesh = p.mesh; o.AddComponent<MeshRenderer>().sharedMaterials = p.mats;
            return o;
        }
        var laptop = Part("LaptopHinged", meshes["base"], null);
        Part("Hinge", meshes["lid"], laptop.transform);
        PrefabUtility.SaveAsPrefabAsset(laptop, Out + "LaptopHinged.prefab");
        Object.DestroyImmediate(laptop);
    }
    static GameObject ThiefStation() {
        var station = new GameObject("Vending Stash");
        var machine = new GameObject("Machine");
        machine.transform.SetParent(station.transform, false); machine.transform.localPosition = new Vector3(0, 0, 1.2f);
        machine.AddComponent<MeshFilter>().sharedMesh = vendorMesh;
        machine.AddComponent<MeshRenderer>().sharedMaterials = vendorMats;
        var box = machine.AddComponent<BoxCollider>(); box.center = new Vector3(0, 1.2f, -.1f); box.size = new Vector3(1.15f, 2.4f, .82f);
        var light = new GameObject("MachineLight").AddComponent<Light>();
        light.transform.SetParent(machine.transform, false); light.transform.localPosition = new Vector3(0, 2, -.8f);
        light.type = LightType.Point; light.color = new Color(1, .35f, .75f); light.range = 3.5f; light.intensity = 1.3f;
        station.AddComponent<VendingMachine>();
        var s = station.AddComponent<ClawStation>(); s.thieves = true; s.body = machine.transform;
        return station;
    }

    // pivot at the bottom centre of the item
    static GameObject PrizeObject(string id, string label, Vector3 at, Transform parent) {
        var w = new GameObject("Prize_" + id);
        w.transform.SetParent(parent); w.transform.position = at;
        var visual = Spawn("Prize_" + id, w.transform);
        var rs = visual.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        visual.transform.position += at - new Vector3(b.center.x, b.min.y, b.center.z);
        var prize = w.AddComponent<ClawPrize>(); prize.id = id; prize.label = label; prize.height = b.size.y;
        return w;
    }
    static GameObject Spawn(string file, Transform parent) {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models + file + ".fbx"));
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetParent(parent, true);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => m && mats.TryGetValue(m.name, out var own) ? own : m).ToArray();
        return go;
    }
    static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    static Material MakeMaterial(Mat d) {
        var path = Out + "Materials/" + d.name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = new Color(d.r, d.g, d.b, d.a);
        m.SetFloat("_Metallic", d.metallic * .6f); m.SetFloat("_Glossiness", d.smoothness);
        if (d.emission > 0) {
            m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", new Color(d.r, d.g, d.b) * d.emission);
        }
        if (d.a < .99f) { // see-through glass
            m.SetFloat("_Mode", 3); m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = 3000;
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
