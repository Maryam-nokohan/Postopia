using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
// Creates Assets/Scenes/Lobby.unity the first time Unity compiles, and adds it to the build.
// Edit that scene as you like: keep the camera and the objects named Spot_Postman_0..3 and Spot_Thief_0..3.
public static class LobbyBuilder {
    const string Path = "Assets/Scenes/Lobby.unity";

    [InitializeOnLoadMethod]
    static void Auto() => EditorApplication.delayCall += () => {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(Path)) Build(); else AddToBuild();
    };

    [MenuItem("PvT/Build Lobby Scene")]
    static void Menu() {
        if (File.Exists(Path) && !EditorUtility.DisplayDialog("Rebuild lobby?", "This overwrites Lobby.unity.", "Overwrite", "Cancel")) return;
        Build();
    }
    static void Build() {
        Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/Materials");
        var open = SceneManager.GetSceneByPath(Path);
        if (open.isLoaded) { Debug.LogWarning("Close Lobby.unity before rebuilding it."); return; }
        var before = SceneManager.GetActiveScene();
        bool untitled = string.IsNullOrEmpty(before.path);
        if (untitled && before.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);

        var root = new GameObject("LobbyStage").transform;
        root.position = new Vector3(0, -500, 0); // far below the city, so the two never overlap
        Color paper = PostArt.Paper, ink = PostArt.Ink, blue = PostArt.Blue, pink = PostArt.Pink, card = PostArt.Box, tape = PostArt.Tape;

        var cam = new GameObject("LobbyCamera").AddComponent<Camera>();
        cam.transform.SetParent(root, false);
        cam.transform.localPosition = new Vector3(0, 2.3f, -11);
        cam.transform.LookAt(root.position + Vector3.up);
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = paper;
        cam.fieldOfView = 32; cam.farClipPlane = 60; cam.depth = 20;

        Block(root, "Floor", new Vector3(0, -.3f, 2), new Vector3(30, .4f, 12), card);
        Block(root, "Wall", new Vector3(0, 3, 6), new Vector3(30, 9, .2f), paper);
        Block(root, "BlueBanner", new Vector3(-3.4f, 2, 5.8f), new Vector3(5.6f, 3.4f, .1f), blue).transform.localRotation = Quaternion.Euler(0, 0, 3);
        Block(root, "PinkBanner", new Vector3(3.4f, 2, 5.8f), new Vector3(5.6f, 3.4f, .1f), pink).transform.localRotation = Quaternion.Euler(0, 0, -3);
        Block(root, "Highlighter", new Vector3(0, .35f, 5.7f), new Vector3(14, .25f, .1f), tape).transform.localRotation = Quaternion.Euler(0, 0, 1);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) {
            var at = new Vector3(s * (6.2f - i * .5f), .35f + (i == 2 ? .9f : 0), 3.2f + (i == 1 ? .9f : 0));
            var box = Block(root, "Parcel", at, Vector3.one * (i == 2 ? .8f : 1.1f), card);
            box.transform.localRotation = Quaternion.Euler(0, s * (12 + i * 17), 0);
            Block(box.transform, "Tape", new Vector3(0, .51f, 0), new Vector3(.22f, .02f, 1.02f), tape);
        }
        for (int team = 0; team < 2; team++) for (int i = 0; i < 4; i++) {
            float side = team == 0 ? -1 : 1;
            var spot = new GameObject((team == 0 ? "Spot_Postman_" : "Spot_Thief_") + i).transform;
            spot.SetParent(root, false);
            spot.localPosition = new Vector3(side * (.9f + i * 1.3f), 0, 0);
            spot.localRotation = Quaternion.Euler(0, 180 + side * 12, 0); // facing the camera, turned slightly inwards
            var ring = Shape(PrimitiveType.Cylinder, spot, "Ring", new Vector3(0, -.08f, 0), new Vector3(1.15f, .06f, 1.15f), ink);
            Shape(PrimitiveType.Cylinder, ring.transform, "Pad", new Vector3(0, .5f, 0), new Vector3(.86f, .6f, .86f), team == 0 ? blue : pink);
        }
        EditorSceneManager.SaveScene(scene, Path);
        if (!untitled) { SceneManager.SetActiveScene(before); EditorSceneManager.CloseScene(scene, true); }
        AddToBuild();
        Debug.Log("Lobby scene ready: " + Path);
    }
    static void AddToBuild() {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == Path && s.enabled)) return;
        list.RemoveAll(s => s.path == Path);
        list.Add(new EditorBuildSettingsScene(Path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
    static GameObject Block(Transform parent, string name, Vector3 at, Vector3 size, Color c) => Shape(PrimitiveType.Cube, parent, name, at, size, c);
    static GameObject Shape(PrimitiveType type, Transform parent, string name, Vector3 at, Vector3 size, Color c) {
        var o = GameObject.CreatePrimitive(type); o.name = name;
        Object.DestroyImmediate(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false); o.transform.localPosition = at; o.transform.localScale = size;
        // flat colours, saved as assets so they are included in builds
        var path = "Assets/Materials/Lobby_" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Unlit/Color")) { color = c }; AssetDatabase.CreateAsset(m, path); }
        o.GetComponent<Renderer>().sharedMaterial = m;
        return o;
    }
}
