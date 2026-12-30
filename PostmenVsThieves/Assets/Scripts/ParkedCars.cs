using UnityEngine;
using UnityEngine.SceneManagement;

// The decoration street cars (D_StreetCar) came without colliders, so you could walk through them.
// This gives them the same mesh collider the other parked cars have. Nothing to add in the scene.
static class ParkedCars {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch() {
        SceneManager.sceneLoaded -= Solidify;
        SceneManager.sceneLoaded += Solidify;
    }

    static void Solidify(Scene scene, LoadSceneMode mode) {
        int added = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) {
                if (!filter.name.StartsWith("D_StreetCar") || !filter.sharedMesh || filter.GetComponent<Collider>()) continue;
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                added++;
            }
        if (added > 0) Debug.Log($"Parked cars made solid: {added}");
    }
}
