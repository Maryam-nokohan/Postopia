using UnityEngine;
public class ZapBloom : MonoBehaviour {
    public Material material;
    readonly RenderTexture[] levels = new RenderTexture[4];
    void OnRenderImage(RenderTexture src, RenderTexture dst) {
        if (!material) { Graphics.Blit(src, dst); return; }
        var from = src;
        for (int i = 0; i < 4; i++) {
            levels[i] = RenderTexture.GetTemporary(Mathf.Max(1, src.width >> (i + 1)), Mathf.Max(1, src.height >> (i + 1)), 0, RenderTextureFormat.DefaultHDR);
            Graphics.Blit(from, levels[i], material, i == 0 ? 0 : 1);
            material.SetTexture("_B" + i, levels[i]);
            from = levels[i];
        }
        Graphics.Blit(src, dst, material, 2);
        foreach (var t in levels) RenderTexture.ReleaseTemporary(t);
    }
}
