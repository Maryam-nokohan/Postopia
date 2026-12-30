using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
// Mara Vision: a thief drinks it and sees every postman glow through walls.
public partial class Player {
    const float VisionTime = 10; // seconds
    static readonly Color PostmanGlow = new(.2f, .6f, 1), LootGlow = new(1, .8f, .1f); // empty-handed / has a package

    public NetworkVariable<double> visionUntil = new();
    public bool Vision => !IsPostman && Game.I && visionUntil.Value > Game.I.Now;

    CommandBuffer glow; Material postmanGlow, lootGlow; bool hadVision; // only for the player at this computer

    void VisionVisual() {
        if (!Vision) {
            if (hadVision) glow.Clear();
            hadVision = false; return;
        }
        if (glow == null) {
            var shader = Resources.Load<Shader>("XRay");
            postmanGlow = new Material(shader) { color = PostmanGlow }; lootGlow = new Material(shader) { color = LootGlow };
            glow = new CommandBuffer { name = "MaraVision" };
            cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, glow);
        }
        if (!hadVision) Flash(PostmanGlow, "MARA VISION!");
        hadVision = true;
        glow.Clear();
        foreach (var p in FindObjectsOfType<Player>()) {
            if (!p.IsPostman) continue;
            foreach (var r in p.GetComponentsInChildren<Renderer>()) { // the stork, its team dot and whatever it holds
                if (!r.enabled || r.forceRenderingOff || (p.shield && r.gameObject == p.shield)) continue;
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (!mesh) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) glow.DrawRenderer(r, p.carrying.Value ? lootGlow : postmanGlow, i);
            }
        }
    }
    void EndVision() {
        if (glow == null) return;
        if (cam) cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, glow);
        glow.Release(); glow = null; Destroy(postmanGlow); Destroy(lootGlow);
    }
    void VisionHud(float mid, float W, float H) {
        Box(new Rect(0, 0, W, H), new Color(PostmanGlow.r, PostmanGlow.g, PostmanGlow.b, .5f), 0, 10);
        Card(new Rect(mid - 180, 292, 360, 44), $"MARA VISION  {visionUntil.Value - Game.I.Now:0} s", PostmanGlow, 20);
        foreach (var p in FindObjectsOfType<Player>()) if (p.IsPostman && Near(p)) Marker(p, W, H);
    }
}
