using System.Collections.Generic;
using UnityEngine;
// Loads the Blender models in Resources/PvT, paints them, and builds the package box.
public static class Pv {
    static readonly Dictionary<string, Material> mats = new();

    static Material Mat(string n) {
        if (mats.TryGetValue(n, out var m) && m) return m;
        m = new Material(Shader.Find("Standard")) { name = n };
        if (n.StartsWith("PVT_")) {
            m.mainTexture = Resources.Load<Texture2D>("PvT/" + n.Substring(4));
            m.SetFloat("_Glossiness", n.Contains("box") ? .1f : .55f);
            // a little self light, so the labels stay readable at night
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", m.mainTexture); m.SetColor("_EmissionColor", Color.white * .25f);
        } else if (ColorUtility.TryParseHtmlString("#" + n.Substring(n.IndexOf('_') + 1, 6), out var c)) {
            m.color = c;
            bool metal = n.Contains("C9CFD8") || n.Contains("E6EAF0") || n.Contains("E0A0E0") || n.Contains("D9D9E2") || n.Contains("F2C230");
            m.SetFloat("_Metallic", metal ? .75f : 0); m.SetFloat("_Glossiness", metal ? .7f : .25f);
            if (n.StartsWith("PVE_")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.3f); }
        }
        return mats[n] = m;
    }
    static void Paint(GameObject o) {
        foreach (var r in o.GetComponentsInChildren<Renderer>(true)) {
            var list = r.sharedMaterials;
            for (int i = 0; i < list.Length; i++) {
                if (!list[i]) continue;
                var n = list[i].name;
                if (n.StartsWith("PV")) list[i] = Mat(n.Split(' ')[0]);
            }
            r.sharedMaterials = list;
        }
    }
    static Bounds LocalBounds(Transform root) {
        var b = new Bounds(); bool any = false;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) {
            var f = r.GetComponent<MeshFilter>();
            var mesh = f ? f.sharedMesh : r is SkinnedMeshRenderer s ? s.sharedMesh : null;
            if (!mesh) continue;
            var to = root.worldToLocalMatrix * r.localToWorldMatrix; var mb = mesh.bounds;
            for (int i = 0; i < 8; i++) {
                var p = to.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }
    // size is the finished height (or width). centred: origin in the middle, otherwise at the feet.
    public static GameObject Make(string name, Transform parent, Vector3 pos, float size, bool byWidth = false, bool centred = true) {
        var root = new GameObject(name);
        var prefab = Resources.Load<GameObject>("PvT/" + name);
        if (prefab) {
            var model = Object.Instantiate(prefab, root.transform, false);
            Paint(model);
            var b = LocalBounds(root.transform);
            float k = size / Mathf.Max(.0001f, byWidth ? b.size.x : b.size.y);
            model.transform.localScale *= k;
            var at = centred ? b.center : new Vector3(b.center.x, b.min.y, b.center.z);
            model.transform.localPosition = (model.transform.localPosition - at) * k;
        }
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        return root;
    }
    // every bottle becomes a can, every old chips prop a printed bag
    public static void Swap(GameObject target, string id) {
        string model = id == "MareDrink" ? "CanMare" : id == "FakeMare" ? "CanFake" : id == "EnergyDrink" ? "CanBoost" : id == "Chips" ? "ChipsCheese" : null;
        if (model == null || !target || target.transform.Find(model)) return;
        var old = LocalBounds(target.transform);
        if (old.size.y <= 0) return;
        foreach (var r in target.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        Make(model, target.transform, old.center, old.size.y);
    }

    // the delivery box with what is inside it (kind matches the Parcel enum)
    public static GameObject Package(Transform parent, Vector3 pos, float width, int kind) {
        var root = new GameObject("Pkg");
        var box = Make("Package", root.transform, Vector3.zero, 1, true, false);
        string[] bags = { "ChipsCheese", "ChipsOnion", "ChipsChili" };
        if (kind == (int)Parcel.Drink)
            for (int i = 0; i < 6; i++) Make("CanMare", root.transform, new Vector3((i % 3 - 1) * .31f, .28f, i < 3 ? -.16f : .16f), .48f).transform.localRotation = Quaternion.Euler(0, (i - 2) * 9, 0);
        else if (kind == (int)Parcel.Chips)
            for (int i = 0; i < 3; i++) Make(bags[i], root.transform, new Vector3((i - 1) * .3f, .34f, (i % 2) * .08f), .56f).transform.localRotation = Quaternion.Euler(-8, (1 - i) * 12, (1 - i) * 8);
        else {
            for (int i = 0; i < 3; i++) Make("CanMare", root.transform, new Vector3((i - 1) * .3f, .28f, .14f), .48f);
            for (int i = 0; i < 2; i++) Make(bags[i], root.transform, new Vector3(i * .44f - .22f, .34f, -.14f), .52f).transform.localRotation = Quaternion.Euler(-6, 0, (i * 2 - 1) * -7);
        }
        root.AddComponent<PackageAnim>().Setup(box.transform);
        if (kind == (int)Parcel.Golden)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.materials) if (m.HasProperty("_Color")) m.color = new Color(1, .78f, .12f);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos; root.transform.localScale = Vector3.one * width;
        return root;
    }
}
// Flaps swing open and the goods hop up out of the box.
public class PackageAnim : MonoBehaviour {
    readonly List<(Transform t, Quaternion rest, Vector3 axis)> flaps = new();
    readonly List<(Transform t, Vector3 at)> goods = new();
    public bool open = true; float k = 1, hop;

    public void Setup(Transform box) {
        foreach (var r in box.GetComponentsInChildren<MeshRenderer>(true)) {
            if (!r.name.StartsWith("Flap")) continue;
            var t = r.transform;
            var inward = transform.InverseTransformVector(r.bounds.center - t.position); inward.y = 0;
            var axis = t.parent.InverseTransformDirection(transform.TransformDirection(Vector3.Cross(inward.normalized, Vector3.up)));
            flaps.Add((t, t.localRotation, axis));
        }
        foreach (Transform c in transform) if (c != box) goods.Add((c, c.localPosition));
        Pose();
    }
    public void Reveal() { k = 0; hop = 0; open = true; Pose(); }
    void Update() {
        float to = open ? 1 : 0;
        if (k == to && hop >= 2) return;
        k = Mathf.MoveTowards(k, to, Time.deltaTime * 1.8f);
        hop = k >= 1 ? hop + Time.deltaTime * 2 : 0;
        Pose();
    }
    void Pose() {
        float e = Mathf.SmoothStep(0, 1, k);
        foreach (var f in flaps) f.t.localRotation = Quaternion.AngleAxis(e * 232, f.axis) * f.rest;
        for (int i = 0; i < goods.Count; i++) {
            float w = Mathf.Clamp01(hop * 1.6f - i * .18f);
            goods[i].t.localPosition = goods[i].at + Vector3.up * (Mathf.Sin(w * Mathf.PI) * .16f - (1 - e) * .07f);
        }
    }
}
public class Spin : MonoBehaviour {
    public Vector3 speed = new(90, 540, 0);
    void Update() => transform.Rotate(speed * Time.deltaTime);
}
