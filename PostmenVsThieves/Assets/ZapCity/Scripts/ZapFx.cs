using System.Collections.Generic;
using UnityEngine;
// Gives the player and intro cameras (created at runtime) the city glow.
public class ZapFx : MonoBehaviour {
    public Shader shader;
    readonly HashSet<Camera> seen = new();
    Camera[] cameras = new Camera[8];
    void LateUpdate() {
        if (cameras.Length < Camera.allCamerasCount) cameras = new Camera[Camera.allCamerasCount];
        int n = Camera.GetAllCameras(cameras);
        for (int i = 0; i < n; i++) {
            var c = cameras[i];
            if (!seen.Add(c)) continue; // reading c.name every frame made garbage, which causes hitches
            if ((c.name != "FPSCamera" && c.name != "IntroCam" && c.name != "Main Camera") || c.GetComponent<ZapBloom>()) continue;
            c.renderingPath = RenderingPath.DeferredShading; // cheap with many street lamps
            c.allowHDR = true; c.allowMSAA = false; c.farClipPlane = 700;
            c.depthTextureMode |= DepthTextureMode.Depth;
            c.gameObject.AddComponent<ZapBloom>().material = new Material(shader);
        }
    }
}
