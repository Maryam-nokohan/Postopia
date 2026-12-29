using UnityEngine;

// Neon target on the ground, a light beam and a bouncing arrow. Created only for the local player.
public class GoalMarker : MonoBehaviour {
    public Player owner;
    Transform art, ring, drop, beam, wave;
    Material ringMat, dropMat, beamMat, waveMat;
    Texture2D[] rings, drops;
    Vector3 burstAt; float burst = -10; Color color;

    void Awake() {
        rings = new[] { Load("marker_0"), Load("marker_1"), Load("marker_2") };
        drops = new[] { Load("drop_0"), Load("drop_1"), Load("drop_2") };
        art = new GameObject("Art").transform; art.SetParent(transform, false);
        ring = Quad(art, rings[0], 5.5f, 5.5f, true, out ringMat);
        drop = Quad(art, drops[0], 1.8f, 1.8f, false, out dropMat);

        var fade = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++) fade.SetPixel(0, y, new Color(1, 1, 1, .5f * (1 - y / 63f)));
        fade.Apply();
        beam = Quad(art, fade, 1.6f, 24, false, out beamMat);
        beam.localPosition = Vector3.up * 12;
        wave = Quad(transform, rings[0], 5.5f, 5.5f, true, out waveMat);
        wave.gameObject.SetActive(false);
    }
    void Start() {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name == "Beacon") r.enabled = false; // the old red, green and blue boxes
    }

    public void Set(bool show, Vector3 mark, Color c) {
        art.gameObject.SetActive(show);
        if (!show) return;
        color = c;
        // marks float a little above the street: put the ring on the ground under them
        float y = Physics.Raycast(mark + Vector3.up * .5f, Vector3.down, out var hit, 6, ~(1 << 2), QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Player>() ? hit.point.y : mark.y;
        art.position = new Vector3(mark.x, y + .1f, mark.z);
    }
    public void Burst() { burstAt = art.position; burst = Time.time; }

    void LateUpdate() {
        if (!owner) { Destroy(gameObject); return; }
        float t = Time.time; int f = (int)(t * 8) % 3;
        ringMat.mainTexture = rings[f]; dropMat.mainTexture = drops[f];
        ringMat.color = dropMat.color = beamMat.color = color;
        ring.localRotation = Quaternion.Euler(0, t * 35, 0);
        ring.localScale = Vector3.one * (1 + .08f * Mathf.Sin(t * 4));
        drop.localPosition = Vector3.up * (3.2f + Mathf.Sin(t * 3.5f) * .4f);
        var cam = Camera.main;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;
        if (cam) {
            var look = art.position - cam.transform.position; look.y = 0;
            if (look.sqrMagnitude > .01f) drop.rotation = beam.rotation = Quaternion.LookRotation(look);
        }
        float age = t - burst;
        wave.gameObject.SetActive(age < .9f);
        if (age < .9f) {
            wave.position = burstAt + Vector3.up * age * 2;
            wave.localScale = Vector3.one * (1 + age * 3);
            waveMat.color = new Color(1, .9f, .3f, 1 - age / .9f);
        }
    }

    internal static Texture2D Load(string name) {
        var t = Resources.Load<Texture2D>("Boost/" + name);
        if (t) t.wrapMode = TextureWrapMode.Clamp;
        else Debug.LogWarning("Marker art missing: Resources/Boost/" + name);
        return t;
    }
    internal static Transform Quad(Transform parent, Texture2D texture, float w, float h, bool flat, out Material material) {
        float x = w / 2, y = h / 2;
        var mesh = new Mesh {
            vertices = flat
                ? new[] { new Vector3(-x, 0, -y), new Vector3(-x, 0, y), new Vector3(x, 0, y), new Vector3(x, 0, -y) }
                : new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) },
            uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
            colors = new[] { Color.white, Color.white, Color.white, Color.white },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        mesh.RecalculateBounds();
        var go = new GameObject("Quad"); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture, renderQueue = 3010 };
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }
}
