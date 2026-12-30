using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
// The metro stations: walkable stairs, and surface detail on the track, stairs and train.
// Runs on Play; nothing in the scene or the saved assets is changed.
public static class TrainStation {
    // measured from the MetroTrack mesh: three staircases of 22 steps, all climbing towards -x
    static readonly float[] Feet = { -65.6f, 54.4f, 174.4f };   // x of the first step's front edge
    const int Steps = 22;
    const float Rise = .5f, Run = .7f, Width = 2.6f, Z = 55.3f;

    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Boot; SceneManager.sceneLoaded += Boot; }
    static void Boot(Scene scene, LoadSceneMode mode) {
        if (mode != LoadSceneMode.Single) return;
        var city = GameObject.Find("City");
        if (!city) return;
        var track = city.transform.Find("Geometry/B_MetroTrack");
        if (!track) { Debug.LogWarning("Train station: City/Geometry/B_MetroTrack not found"); return; }
        Stairs();
        var made = new Dictionary<Material, Material>();
        Paint(track, made);
        var train = city.transform.Find("Train");
        if (train) Paint(train, made);
    }

    static void Stairs() {
        var root = new GameObject("Station Stairs").transform;
        var yellow = new Material(Shader.Find("Standard")) { color = new Color(1, .8f, .15f) };
        yellow.EnableKeyword("_EMISSION"); yellow.SetColor("_EmissionColor", new Color(.8f, .55f, .05f));
        foreach (float foot in Feet) {
            // an invisible ramp that touches the front edge of every step
            Vector3 low = new(foot + Run, 0, Z), high = new(foot - (Steps - 1) * Run, Steps * Rise, Z);
            var ramp = new GameObject("StationRamp").transform; ramp.SetParent(root);
            ramp.rotation = Quaternion.LookRotation(high - low, Vector3.up);
            ramp.position = (low + high) / 2 - ramp.up * .2f;
            ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(Width, .4f, Vector3.Distance(low, high));
            // a bright strip on each step, so the stairs read as a way up
            for (int i = 0; i < Steps; i++) {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "StepEdge"; Object.Destroy(strip.GetComponent<Collider>());
                strip.transform.SetParent(root);
                strip.transform.position = new Vector3(foot - i * Run - .07f, (i + 1) * Rise + .01f, Z);
                strip.transform.localScale = new Vector3(.14f, .03f, Width);
                strip.GetComponent<Renderer>().sharedMaterial = yellow;
            }
        }
    }

    // swaps the flat one-colour materials for textured ones of the same colour
    static void Paint(Transform root, Dictionary<Material, Material> made) {
        var shader = Resources.Load<Shader>("ZapPanel");
        if (!shader) return;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
            var list = r.sharedMaterials;
            for (int i = 0; i < list.Length; i++) {
                var old = list[i];
                if (!old) continue;
                string n = old.name;
                bool stone = n == "concrete";
                if (!stone && n != "metal" && n != "corrugated" && n != "car_white" && n != "red") continue;
                if (!made.TryGetValue(old, out var m)) {
                    m = made[old] = new Material(shader) { name = n, color = old.color, enableInstancing = true };
                    m.SetFloat("_Plates", stone ? 0 : 1);
                }
                list[i] = m;
            }
            r.sharedMaterials = list;
        }
    }
}
