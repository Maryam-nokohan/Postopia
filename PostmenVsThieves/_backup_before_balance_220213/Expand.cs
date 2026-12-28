using UnityEngine;
public class Expand : MonoBehaviour {
    public float size, life; public Color color; float t;
    void Update() {
        t += Time.deltaTime / life;
        if (t >= 1) { Destroy(gameObject); return; }
        transform.localScale = Vector3.one * Mathf.Max(.05f, size * t);
        var l = GetComponent<LineRenderer>(); var c = color; c.a = 1 - t; l.startColor = l.endColor = c;
    }
}
