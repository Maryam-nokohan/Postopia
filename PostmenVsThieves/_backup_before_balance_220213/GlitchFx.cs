using UnityEngine;
// Screen effect: jammer glitch and teleport warp.
public class GlitchFx : MonoBehaviour {
    public float glitch, warp; Material mat;
    void OnRenderImage(RenderTexture src, RenderTexture dst) {
        if (!mat) { var s = Resources.Load<Shader>("ZapGlitch"); if (s) mat = new Material(s); }
        if (!mat || glitch + warp < .001f) { Graphics.Blit(src, dst); return; }
        mat.SetFloat("_Glitch", glitch); mat.SetFloat("_Warp", warp);
        Graphics.Blit(src, dst, mat);
    }
}
