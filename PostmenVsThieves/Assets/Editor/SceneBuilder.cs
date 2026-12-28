using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class SceneBuilder {
    static Transform root;
    [MenuItem("PvT/Build Game Scene")]
    static void Build() {
        if (File.Exists("Assets/Scenes/Game.unity") && !EditorUtility.DisplayDialog("Rebuild?", "This overwrites Game.unity and the prefabs, including your art changes.", "Overwrite", "Cancel")) return;
        foreach (var d in new[] { "Scenes", "Prefabs", "Materials" }) Directory.CreateDirectory("Assets/" + d);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        City.Build();
        var player = new GameObject("Player");
        player.AddComponent<CharacterController>();
        player.AddComponent<NetworkObject>();
        player.AddComponent<OwnerTransform>();
        player.AddComponent<Player>();
        Part(player, PrimitiveType.Capsule, "Body", Vector3.zero, Vector3.one);
        Part(player, PrimitiveType.Cube, "Box", new Vector3(0, .1f, -.6f), Vector3.one * .6f);
        var game = new GameObject("Game"); game.AddComponent<NetworkObject>(); game.AddComponent<Game>();
        var boot = new GameObject("Boot").AddComponent<Boot>();
        boot.playerPrefab = Save(player); boot.gamePrefab = Save(game);
        Camera.main.transform.position = new Vector3(0, 45, -55);
        Camera.main.transform.rotation = Quaternion.Euler(40, 0, 0);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Game.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Postopia/MainMenu.unity", true), new EditorBuildSettingsScene("Assets/Scenes/Game.unity", true) };
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
    }
    static GameObject Save(GameObject g) {
        var p = PrefabUtility.SaveAsPrefabAsset(g, "Assets/Prefabs/" + g.name + ".prefab");
        Object.DestroyImmediate(g); return p;
    }
    static void Part(GameObject parent, PrimitiveType t, string name, Vector3 pos, Vector3 scale) {
        var g = GameObject.CreatePrimitive(t); g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent.transform, false); g.transform.localPosition = pos; g.transform.localScale = scale;
    }
    static void Paint(GameObject g, Color c) {
        var path = "Assets/Materials/" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Standard")) { color = c }; AssetDatabase.CreateAsset(m, path); }
        g.GetComponent<Renderer>().sharedMaterial = m;
    }
}
