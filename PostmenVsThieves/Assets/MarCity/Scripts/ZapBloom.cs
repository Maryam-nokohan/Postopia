using UnityEngine;
// Bloom, sun rays and the final color grade.
public class ZapBloom : MonoBehaviour {
    public Material material;
    const int Levels = 5;
    readonly RenderTexture[] levels = new RenderTexture[Levels];
    static readonly string[] Names = { "_B0", "_B1", "_B2", "_B3", "_B4" };
    static readonly Vector3 SunDir = new Vector3(-.942f, .209f, -.262f).normalized; // same as the sky shader
    Camera cam;
    void OnRenderImage(RenderTexture src, RenderTexture dst) {
        if (!material) { Graphics.Blit(src, dst); return; }
        if (!cam) cam = GetComponent<Camera>();
        var from = src;
        for (int i = 0; i < Levels; i++) {
            levels[i] = RenderTexture.GetTemporary(Mathf.Max(1, src.width >> (i + 1)), Mathf.Max(1, src.height >> (i + 1)), 0, RenderTextureFormat.DefaultHDR);
            Graphics.Blit(from, levels[i], material, i == 0 ? 0 : 1);
            material.SetTexture(Names[i], levels[i]);
            from = levels[i];
        }
        var v = cam.WorldToViewportPoint(cam.transform.position + SunDir * 100);
        float facing = Mathf.Clamp01((Vector3.Dot(cam.transform.forward, SunDir) - .2f) * 1.6f);
        material.SetVector("_Sun", new Vector4(v.x, v.y, cam.transform.position.y > -5 ? facing : 0, 0));
        var rays = RenderTexture.GetTemporary(Mathf.Max(1, src.width / 4), Mathf.Max(1, src.height / 4), 0, RenderTextureFormat.DefaultHDR);
        Graphics.Blit(src, rays, material, 2);
        material.SetTexture("_Rays", rays);
        Graphics.Blit(src, dst, material, 3);
        RenderTexture.ReleaseTemporary(rays);
        foreach (var t in levels) RenderTexture.ReleaseTemporary(t);
    }
}
