using UnityEditor;
// Sets up the gadget animation file by itself: Legacy clips, with the idle and run clips looping.
[InitializeOnLoad]
public static class FrogArmsImport {
    const string Path = "Assets/Resources/Frog/FrogArms.fbx";
    static FrogArmsImport() { EditorApplication.delayCall += Apply; }
    static void Apply() {
        var m = AssetImporter.GetAtPath(Path) as ModelImporter;
        if (!m || (m.animationType == ModelImporterAnimationType.Legacy && m.clipAnimations.Length > 0)) return;
        m.animationType = ModelImporterAnimationType.Legacy;
        m.importAnimation = true;
        m.SaveAndReimport();
        var clips = m.defaultClipAnimations;
        foreach (var c in clips) {
            bool loop = c.name.EndsWith("Idle_Hold") || c.name.EndsWith("Loop") || c.name.EndsWith("FP_Idle") || c.name.EndsWith("FP_Run");
            c.loopTime = loop; c.wrapMode = loop ? UnityEngine.WrapMode.Loop : UnityEngine.WrapMode.ClampForever;
        }
        m.clipAnimations = clips;
        m.SaveAndReimport();
    }
}
