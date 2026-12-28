using UnityEngine;
// A thick, wet, textured tongue and a mouth that really opens.
[DefaultExecutionOrder(250)]
public class TongueFx : MonoBehaviour {
    const int Rings = 24, Sides = 10;
    Mesh mesh; Vector3 to; Vector3? from; FrogMouth mouth; float sag, width, grow;
    static Material skin;

    public static TongueFx Make() {
        var go = new GameObject("Tongue", typeof(MeshFilter), typeof(MeshRenderer));
        var t = go.AddComponent<TongueFx>();
        t.mesh = new Mesh(); t.mesh.MarkDynamic(); go.GetComponent<MeshFilter>().sharedMesh = t.mesh;
        if (!skin) skin = Skin();
        go.GetComponent<MeshRenderer>().sharedMaterial = skin;
        return t;
    }
    // start == null means: come out of that frog's mouth
    public void Show(FrogMouth m, Vector3? start, Vector3 end, float reach, float droop, float radius) {
        mouth = m; from = start; to = end; grow = reach; sag = droop; width = radius;
        gameObject.SetActive(true);
    }
    void LateUpdate() {
        if (mouth) mouth.Open();
        Vector3 a = from ?? (mouth ? mouth.Point : to), tip = Vector3.Lerp(a, to, grow);
        var ctrl = (a + tip) / 2 + Vector3.down * sag;
        var v = new Vector3[Rings * (Sides + 1)]; var uv = new Vector2[v.Length];
        var tri = new int[(Rings - 1) * Sides * 6];
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        float length = (tip - a).magnitude;
        for (int i = 0, n = 0; i < Rings; i++) {
            float k = i / (Rings - 1f);
            var p = Vector3.Lerp(Vector3.Lerp(a, ctrl, k), Vector3.Lerp(ctrl, tip, k), k);
            var dir = (Vector3.Lerp(ctrl, tip, k) - Vector3.Lerp(a, ctrl, k)).normalized;
            var right = Vector3.Cross(Vector3.up, dir).normalized; if (right == Vector3.zero) right = Vector3.right;
            var up = Vector3.Cross(dir, right);
            p += right * Mathf.Sin(k * 9 - Time.time * 22) * width * .5f * Mathf.Sin(k * Mathf.PI); // wobble
            // thick at the root, thinner in the middle, a fat sticky pad at the end
            float r = width * (Mathf.Lerp(1.1f, .65f, k) + 1.1f * Mathf.Exp(-Mathf.Pow((k - .93f) / .07f, 2)));
            if (i == Rings - 1) r = width * .25f;
            for (int j = 0; j <= Sides; j++, n++) {
                float ang = j * Mathf.PI * 2 / Sides;
                v[n] = p + right * (Mathf.Cos(ang) * r * 1.35f) + up * (Mathf.Sin(ang) * r * .7f); // flattened
                uv[n] = new Vector2(j / (float)Sides, k * Mathf.Max(1, length * 2));
            }
        }
        for (int i = 0, n = 0; i < Rings - 1; i++) for (int j = 0; j < Sides; j++) {
            int c = i * (Sides + 1) + j, d = c + Sides + 1;
            tri[n++] = c; tri[n++] = c + 1; tri[n++] = d; tri[n++] = c + 1; tri[n++] = d + 1; tri[n++] = d;
        }
        mesh.Clear(); mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
    }
    static Material Skin() {
        var t = new Texture2D(128, 128) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) {
            float bumps = Mathf.PerlinNoise(x * .22f, y * .22f), fine = Mathf.PerlinNoise(x * .6f + 9, y * .6f);
            var c = Color.Lerp(new Color(.72f, .12f, .3f), new Color(1, .5f, .62f), bumps * .8f + fine * .3f);
            float groove = Mathf.Abs(x / 128f - .25f); // the line down the top (u = .25)
            if (groove < .03f) c *= .65f;
            if (fine > .72f) c = Color.Lerp(c, new Color(1, .75f, .8f), .6f);
            c.a = 1; t.SetPixel(x, y, c);
        }
        t.Apply();
        var m = new Material(Shader.Find("Standard")) { mainTexture = t };
        m.SetFloat("_Glossiness", .85f); // wet
        m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white * .25f);
        return m;
    }
}

// Built over the frog's painted face and stuck to its head bone. Opens while a tongue is out.
[DefaultExecutionOrder(240)]
public class FrogMouth : MonoBehaviour {
    const int Steps = 16;
    Mesh mesh; Transform plate; float open, want;
    public Vector3 Point => plate ? plate.position : transform.position;
    public void Open() => want = Time.time + .12f;

    public void Setup(Transform body) {
        Transform head = null;
        foreach (var t in body.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("Head")) head = t;
        if (!head) return;
        var root = body.parent ? body.parent : body;
        float s = (head.position.y - root.position.y) / 1.38f; // model units: head bone at 1.38
        plate = new GameObject("Mouth", typeof(MeshFilter), typeof(MeshRenderer)).transform;
        plate.position = head.position + Vector3.up * .11f * s + root.forward * .31f * s;
        plate.rotation = root.rotation; plate.localScale = Vector3.one * s;
        plate.SetParent(head, true);
        mesh = new Mesh(); plate.GetComponent<MeshFilter>().sharedMesh = mesh;
        plate.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        plate.gameObject.SetActive(false);
    }
    void LateUpdate() {
        if (!plate) return;
        open = Mathf.MoveTowards(open, Time.time < want ? 1 : 0, Time.deltaTime * 9);
        plate.gameObject.SetActive(open > .01f);
        if (open <= .01f) return;
        // rows: upper lip, throat, deep end of mouth, lower lip, lip edge
        var rows = 5; var v = new Vector3[rows * Steps]; var col = new Color[v.Length];
        var tri = new int[(rows - 1) * (Steps - 1) * 6];
        for (int i = 0; i < Steps; i++) {
            float x = Mathf.Lerp(-.2f, .2f, i / (Steps - 1f)), e = 1 - x * x / .04f;
            float depth = .012f - 1.7f * x * x, top = .012f - .025f * e, drop = .17f * open * Mathf.Sqrt(Mathf.Max(0, e));
            float[] ys = { top + .018f * e, top, top - drop * .5f, top - drop, top - drop - .03f * e };
            Color[] cs = { new(1, .55f, .45f), new(.18f, .02f, .05f), new(.35f, .04f, .1f), new(.85f, .25f, .35f), new(1, .6f, .45f) };
            for (int r = 0; r < rows; r++) { v[r * Steps + i] = new Vector3(x, ys[r], depth + (r == 3 ? .02f : 0)); col[r * Steps + i] = cs[r]; }
        }
        for (int r = 0, n = 0; r < rows - 1; r++) for (int i = 0; i < Steps - 1; i++) {
            int a = r * Steps + i, b = a + Steps;
            tri[n++] = a; tri[n++] = a + 1; tri[n++] = b; tri[n++] = a + 1; tri[n++] = b + 1; tri[n++] = b;
        }
        mesh.Clear(); mesh.vertices = v; mesh.colors = col; mesh.triangles = tri; mesh.RecalculateBounds();
    }
}
