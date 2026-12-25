using UnityEngine;
// Gives the player and intro cameras (created at runtime) the city glow.
public class ZapFx : MonoBehaviour {
    public Shader shader;
    void LateUpdate() {
        foreach (var c in Camera.allCameras) {
            if ((c.name != "FPSCamera" && c.name != "IntroCam" && c.name != "Main Camera") || c.GetComponent<ZapBloom>()) continue;
            c.renderingPath = RenderingPath.DeferredShading; // cheap with many street lamps
            c.allowHDR = true; c.allowMSAA = false; c.farClipPlane = 1000;
            c.depthTextureMode |= DepthTextureMode.Depth;
            c.gameObject.AddComponent<ZapBloom>().material = new Material(shader);
        }
    }
}
