using UnityEngine;

// Added to the local camera automatically while boosted.
public class PvTSpeedBlur : MonoBehaviour {
    public float until;
    float amount; Material mat;
    void Awake() => mat = new Material(Resources.Load<Shader>("PvTSpeedBlur"));
    void OnRenderImage(RenderTexture src, RenderTexture dst) {
        amount = Mathf.MoveTowards(amount, Time.time < until ? 1 : 0, Time.deltaTime * 3);
        if (amount <= 0) { Graphics.Blit(src, dst); return; }
        mat.SetFloat("_Amount", amount);
        Graphics.Blit(src, dst, mat);
    }
}
