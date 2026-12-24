using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class FrogBuilder {
    const string PlayerPath = "Assets/Prefabs/Player.prefab";
    static readonly string[] Names = { "Frog_Character", "Frog_Idle", "Frog_Run", "Frog_Jump", "Frog_FP_Arms", "FP_Idle", "FP_Run", "FP_Jump" };

    [MenuItem("PvT/Add Frog To Player")]
    static void Build() {
        var paths = new Dictionary<string, string>();
        foreach (var n in Names)
            paths[n] = AssetDatabase.FindAssets(n).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileName(p).ToLower() == n.ToLower() + ".fbx");
        var missing = Names.Where(n => paths[n] == null).ToArray();
        if (missing.Length > 0 || !File.Exists(PlayerPath)) {
            EditorUtility.DisplayDialog("Frog", missing.Length > 0 ? "Missing FBX files:\n" + string.Join("\n", missing) : "Missing " + PlayerPath, "OK");
            return;
        }
        foreach (var n in Names) Import(paths[n], n.EndsWith("Idle") || n.EndsWith("Run"));
        Skin(paths["Frog_Character"]);

        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        var v = root.GetComponent<FrogVisual>(); if (!v) v = root.AddComponent<FrogVisual>();
        v.bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths["Frog_Character"]);
        v.armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths["Frog_FP_Arms"]);
        v.bodyIdle = Clip(paths["Frog_Idle"]); v.bodyRun = Clip(paths["Frog_Run"]); v.bodyJump = Clip(paths["Frog_Jump"]);
        v.armsIdle = Clip(paths["FP_Idle"]); v.armsRun = Clip(paths["FP_Run"]); v.armsJump = Clip(paths["FP_Jump"]);
        PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Frog", "Done. Open Assets/Scenes/Game.unity, press Play, then Host.", "OK");
    }

    static void Import(string path, bool loop) {
        var m = (ModelImporter)AssetImporter.GetAtPath(path);
        m.animationType = ModelImporterAnimationType.Legacy;
        m.importAnimation = true;
        m.SaveAndReimport();
        var clips = m.defaultClipAnimations;
        foreach (var c in clips) { c.loopTime = loop; c.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever; }
        m.clipAnimations = clips;
        m.SaveAndReimport();
    }

    static AnimationClip Clip(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));

    // Give the jacket, head and legs their painted texture.
    static void Skin(string modelPath) {
        var folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/frog_basecolor.png");
        if (!tex) return;
        var matPath = folder + "/FrogSkin.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) {
            mat = new Material(Shader.Find("Standard")); mat.mainTexture = tex; mat.SetFloat("_Glossiness", .25f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        foreach (var src in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().Where(x => x.name.StartsWith("tripo")).ToArray())
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
        importer.SaveAndReimport();
    }
}
