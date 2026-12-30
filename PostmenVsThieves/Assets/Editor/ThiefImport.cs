using UnityEditor;
// Sets up the thief model and its fabric normal maps on import.
public class ThiefImport : AssetPostprocessor {
    bool Mine => assetPath.StartsWith("Assets/Resources/Thief/");
    public override uint GetVersion() => 2;
    void OnPreprocessTexture() {
        if (!Mine || !assetPath.EndsWith("_normal.png")) return;
        ((TextureImporter)assetImporter).textureType = TextureImporterType.NormalMap;
    }
    void OnPreprocessModel() {
        if (!Mine) return;
        var m = (ModelImporter)assetImporter;
        m.importBlendShapes = true; m.importAnimation = true;
        m.animationType = ModelImporterAnimationType.Generic;
    }
}
