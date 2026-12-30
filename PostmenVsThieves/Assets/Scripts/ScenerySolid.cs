using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Gives parked cars and other person-height scenery a collider matching its shape.
// Works on the original objects under City/Geometry (CityBoost only merges what you see).
// Creates itself; nothing to add in the scene.
public class ScenerySolid : MonoBehaviour {
    // sceneLoaded, not AfterSceneLoad: that one runs only for the first scene, which is the main menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= Boot; SceneManager.sceneLoaded += Boot; }
    static void Boot(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Single && GameObject.Find("City")) new GameObject("Solid Scenery", typeof(ScenerySolid));
    }

    // always solid, whatever their size: street lights, poles, sign posts, trees and geysers
    static readonly string[] Always = { "D_Lamp", "D_Pole", "D_AdPost", "x_stem", "x_crown", "D_Geyser" };

    IEnumerator Start() {
        for (int i = 0; i < 5; i++) yield return null; // let Globe trim the map edges first
        var city = GameObject.Find("City");
        var geometry = city ? city.transform.Find("Geometry") : null;
        if (!geometry) { Debug.LogWarning("Solid scenery: City/Geometry not found"); yield break; }

        // 1. parked cars: City.cs marks them as Car traps with a trigger only, which never blocks
        int cars = 0;
        foreach (var trap in FindObjectsByType<Trap>(FindObjectsSortMode.None))
            if (trap.kind == TrapKind.Car && !trap.GetComponentInParent<Mover>() && MakeSolid(trap.gameObject)) cars++;

        // 2. other street-level scenery with nothing solid on it
        int added = 0;
        foreach (var filter in geometry.GetComponentsInChildren<MeshFilter>()) {
            var go = filter.gameObject;
            if (!filter.sharedMesh || go.GetComponentInParent<Mover>() || go.GetComponentInParent<Blink>() || go.GetComponent<LadderZone>()) continue;
            var n = go.name;
            if (n.StartsWith("Citizen") || n.StartsWith("PatrolBot") || n.StartsWith("Dog")) continue; // already solid
            if (System.Array.Exists(Always, a => n.StartsWith(a))) { if (MakeSolid(go)) added++; continue; }
            var b = WorldBounds(filter);
            // anything you can reach by jumping, taller than a kerb, and big enough to matter
            if (n.StartsWith("D_Hang") || n.StartsWith("D_Graffiti") || n.StartsWith("D_Decal") || n.StartsWith("D_Litter") || n.StartsWith("D_BrokenCan")) continue; // flat or soft
            if (b.min.y > 4.2f || b.max.y < .5f || b.size.y < .4f || Mathf.Max(b.size.x, b.size.z) < .6f) continue;
            if (MakeSolid(go)) added++;
        }
        Debug.Log($"Solid scenery v2: {cars} parked cars, {added} other objects");
    }

    static bool MakeSolid(GameObject go) {
        foreach (var c in go.GetComponents<Collider>()) if (!c.isTrigger) return false; // already solid
        var filter = go.GetComponent<MeshFilter>();
        if (!filter || !filter.sharedMesh) return false;
        if (filter.sharedMesh.isReadable) go.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        else go.AddComponent<BoxCollider>();
        return true;
    }

    // from the mesh itself, because CityBoost switches the original renderers off
    static Bounds WorldBounds(MeshFilter filter) {
        var local = filter.sharedMesh.bounds;
        var b = new Bounds(filter.transform.TransformPoint(local.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(filter.transform.TransformPoint(local.center + Vector3.Scale(local.extents,
                new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
        return b;
    }
}