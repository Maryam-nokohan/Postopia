using UnityEngine;
public class Flight : MonoBehaviour {
    public Vector3 from, to; public float duration; float t; // duration 0: fly at 40 m/s
    void Update() {
        t += duration > 0 ? Time.deltaTime / duration : Time.deltaTime * 40 / Mathf.Max(1, Vector3.Distance(from, to));
        transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * .4f;
        if (t < 1) return;
        Fx.Burst(to, new Color(1, .85f, .2f), 18); Destroy(gameObject);
    }
}
