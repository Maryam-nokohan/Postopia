using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
// Shows the Lobby scene on top of the game while the crew is picking sides, with one character per player.
public class LobbyStage : MonoBehaviour {
    public const string SceneName = "Lobby";
    public static Camera View { get; private set; }
    public static readonly Transform[,] Spots = new Transform[2, 4];
    readonly List<GameObject> actors = new();
    AsyncOperation busy; string shown;

    void Update() {
        if (busy != null && !busy.isDone) return;
        var scene = SceneManager.GetSceneByName(SceneName);
        bool want = Game.I && Game.I.IsSpawned && Game.I.inLobby.Value;
        if (!want) {
            View = null; shown = null; actors.Clear(); // the characters live in the lobby scene and leave with it
            if (scene.isLoaded) busy = SceneManager.UnloadSceneAsync(scene);
            return;
        }
        if (!scene.isLoaded) {
            if (Application.CanStreamedLevelBeLoaded(SceneName)) busy = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            return;
        }
        if (!View) Find(scene);
        if (!View) return;
        // keep all eight places in frame on narrow screens
        View.fieldOfView = Mathf.Max(32, 2 * Mathf.Atan(.51f / View.aspect) * Mathf.Rad2Deg);
        Dress(scene);
    }
    void Find(Scene scene) {
        shown = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>()) {
                if (t.TryGetComponent<Camera>(out var c)) View = c;
                for (int team = 0; team < 2; team++) for (int i = 0; i < 4; i++)
                    if (t.name == (team == 0 ? "Spot_Postman_" : "Spot_Thief_") + i) Spots[team, i] = t;
            }
    }
    // rebuild the line-up only when it changes
    void Dress(Scene scene) {
        var g = Game.I;
        var taken = new int[2];
        for (int team = 0; team < 2; team++) {
            int people = 0; foreach (var m in g.members) if (m.team == team) people++;
            taken[team] = Mathf.Min(4, g.fillBots.Value ? g.teamSize.Value : people);
        }
        string key = taken[0] + "," + taken[1];
        if (key == shown) return;
        var visual = NetworkManager.Singleton.NetworkConfig.PlayerPrefab.GetComponent<FrogVisual>();
        if (!visual) return;
        if (shown != null) Sound.Play("lobby_change");
        shown = key;
        foreach (var a in actors) if (a) Destroy(a);
        actors.Clear();
        for (int team = 0; team < 2; team++) for (int i = 0; i < taken[team]; i++) {
            var spot = Spots[team, i]; if (!spot) continue;
            var actor = visual.Prop(spot.position, 0, team == 0);
            actor.transform.rotation = spot.rotation;
            SceneManager.MoveGameObjectToScene(actor, scene);
            actors.Add(actor);
        }
    }
}
