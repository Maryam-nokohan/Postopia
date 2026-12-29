using UnityEditor;
using UnityEngine;
// Imports the Blender clips in Resources/PvT/Anim as Legacy animation; the package hold loops.
[InitializeOnLoad]
public static class PvTAnimImport {
    static PvTAnimImport() { EditorApplication.delayCall += () => { Apply("PackageHold", true); Apply("TongueShoot", false); }; }
    static void Apply(string name, bool loop) {
        var m = AssetImporter.GetAtPath("Assets/Resources/PvT/Anim/" + name + ".fbx") as ModelImporter;
        if (!m || (m.animationType == ModelImporterAnimationType.Legacy && m.clipAnimations.Length > 0)) return;
        m.animationType = ModelImporterAnimationType.Legacy;
        m.importAnimation = true;
        m.SaveAndReimport();
        var clips = m.defaultClipAnimations;
        foreach (var c in clips) { c.loopTime = loop; c.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever; }
        m.clipAnimations = clips;
        m.SaveAndReimport();
    }
}
