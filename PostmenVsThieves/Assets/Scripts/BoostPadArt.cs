using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Hand-sketched neon art for the speed boost pads. Textures are in Resources/Boost.
// Visual only; the boost trigger is unchanged. Creates itself; nothing to add in the scene.
public class BoostPadArt : MonoBehaviour {
    const float Fps = 8; // how fast the sketch lines "boil"

    Transform bolt, chevrons;
    readonly Transform[] streaks = new Transform[10];
    Material padMat, chevronMat, boltMat;
    Texture2D[] pad, chevron, boltArt;
    Light glow;
    float phase;

    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    static void Loaded(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Single) new GameObject("Boost Pad Art Builder").AddComponent<Builder>();
    }

    class Builder : MonoBehaviour {
        IEnumerator Start() {
            for (int i = 0; i < 6; i++) yield return null;
            var traps = FindObjectsByType<Trap>(FindObjectsSortMode.None);
            int n = 0;
            foreach (var trap in traps) {
                if (trap.kind != TrapKind.Boost) continue;
                var go = new GameObject("BoostArt");
                go.transform.position = trap.transform.position + Vector3.down * .4f;
                go.AddComponent<BoostPadArt>().Build(n++);
            }
            if (n > 0) {
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (r.name == "BoostGlow") r.enabled = false; // the old flat square
                Debug.Log($"Boost pad art: {n} pads");
            }
            Destroy(gameObject);
        }
    }

    static Texture2D Load(string name) {
        var t = Resources.Load<Texture2D>("Boost/" + name);
        if (t) t.wrapMode = TextureWrapMode.Clamp;
        else Debug.LogWarning("Boost art missing: Resources/Boost/" + name);
        return t;
    }
    static Texture2D[] Frames(string name) => new[] { Load(name + "_0"), Load(name + "_1"), Load(name + "_2") };

    void Build(int index) {
        phase = index * .7f;
        pad = Frames("pad"); chevron = Frames("chevron"); boltArt = Frames("bolt");

        padMat = Flat("Pad", pad[0], 7.4f, .08f, 0, out _);
        chevronMat = Flat("Chevrons", chevron[0], 4.2f, .12f, 1, out chevrons);

        boltMat = Mat(boltArt[0], 3);
        bolt = Quad("Bolt", boltMat, 2.8f, 2.8f, false);

        var streakMat = Mat(Load("streak"), 2);
        for (int i = 0; i < streaks.Length; i++) {
            var s = streaks[i] = Quad("Streak", streakMat, .7f, 1.6f, false);
            float a = i * 2.39996f, radius = 1.8f + i % 3 * .5f;
            s.localPosition = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
        }

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.up * 1.5f;
        glow.type = LightType.Point; glow.color = new Color(.1f, .9f, 1); glow.range = 9;
    }

    void Update() {
        float t = Time.time + phase;
        int f = (int)(t * Fps) % 3;
        padMat.mainTexture = pad[f]; chevronMat.mainTexture = chevron[f]; boltMat.mainTexture = boltArt[f];

        var cam = Camera.main;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;

        bolt.localPosition = Vector3.up * (2.6f + Mathf.Sin(t * 3) * .2f);
        bolt.localScale = Vector3.one * (1 + .12f * Mathf.Max(0, Mathf.Sin(t * 8)));
        if (cam) {
            // the arrows point the way you are heading
            var ahead = cam.transform.forward; ahead.y = 0;
            if (ahead.sqrMagnitude > .01f) chevrons.rotation = Quaternion.LookRotation(ahead);
            Face(bolt, cam);
        }
        chevrons.localScale = Vector3.one * (1 + .08f * Mathf.Sin(t * 7));

        for (int i = 0; i < streaks.Length; i++) {
            float u = Mathf.Repeat(t * (.8f + i % 3 * .25f) + i * .37f, 1);
            var p = streaks[i].localPosition; p.y = .4f + u * 2.8f; streaks[i].localPosition = p;
            streaks[i].localScale = new Vector3(1, Mathf.Sin(u * Mathf.PI), 1);
            if (cam) Face(streaks[i], cam);
        }
        glow.intensity = 1.6f + Mathf.Sin(t * 5) * .5f;
    }

    static void Face(Transform t, Camera cam) {
        var look = t.position - cam.transform.position; look.y = 0;
        if (look.sqrMagnitude > .01f) t.rotation = Quaternion.LookRotation(look);
    }

    void OnDestroy() { Destroy(padMat); Destroy(chevronMat); Destroy(boltMat); }

    // ---------- helpers ----------
    static Material Mat(Texture2D texture, int order) =>
        new(Shader.Find("Sprites/Default")) { mainTexture = texture, renderQueue = 3000 + order };

    Material Flat(string name, Texture2D texture, float size, float height, int order, out Transform t) {
        var m = Mat(texture, order);
        t = Quad(name, m, size, size, true);
        t.localPosition = Vector3.up * height;
        return m;
    }

    Transform Quad(string name, Material material, float w, float h, bool flat) {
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
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }
}
