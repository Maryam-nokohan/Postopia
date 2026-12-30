using System.Linq;
using UnityEngine;
using UnityEditor;

// Adds the neck-snatch clips to the two stork prefabs, without rebuilding them. Runs by itself and only once.
[InitializeOnLoad]
public static class StorkClipInstaller
{
    static StorkClipInstaller() { EditorApplication.delayCall += Install; }

    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        { EditorApplication.delayCall += Install; return; }
        Add("Assets/Stork/Stork_Character.prefab", "Assets/Stork/Models/Stork_");
        Add("Assets/Stork/Stork_Arms.prefab", "Assets/Stork/Models/Stork_Arms_");
    }

    static void Add(string prefab, string prefix)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
        if (!asset) return;
        var current = asset.GetComponent<Animation>();
        if (!current || (current.GetClip("NeckStretch") && current.GetClip("Tug"))) return;
        var root = PrefabUtility.LoadPrefabContents(prefab);
        try
        {
            var anim = root.GetComponent<Animation>();
            foreach (var name in new[] { "NeckStretch", "Tug" })
            {
                var path = prefix + name + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) { Debug.LogError("Stork clip file missing: " + path); return; }
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.preserveHierarchy = true;
                importer.importAnimation = true;
                var takes = importer.defaultClipAnimations;
                if (takes.Length != 1) { Debug.LogError("Expected one take in " + path); return; }
                takes[0].name = name;
                takes[0].wrapMode = name == "Tug" ? WrapMode.Loop : WrapMode.Once;
                importer.clipAnimations = takes;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (!clip) { Debug.LogError("No clip in " + path); return; }
                anim.AddClip(clip, name);
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
            Debug.Log("Added NeckStretch and Tug to " + prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
