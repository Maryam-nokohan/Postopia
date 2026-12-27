using UnityEngine;
// A love-struck cowboy: walks, reaches for your box, heart eyes throbbing.
public class CowboyAnim : MonoBehaviour {
    Transform armL, armR, legL, legR, head, eyeL, eyeR; Quaternion aL, aR, gL, gR, hR; Vector3 eL, eR;
    Vector3 last; float walk, stride, nextHeart; TextMesh words;

    public void Setup(Transform model) {
        foreach (var t in model.GetComponentsInChildren<Transform>()) {
            switch (t.name) {
                case "ArmL": armL = t; aL = t.localRotation; break;
                case "ArmR": armR = t; aR = t.localRotation; break;
                case "LegL": legL = t; gL = t.localRotation; break;
                case "LegR": legR = t; gR = t.localRotation; break;
                case "Head": head = t; hR = t.localRotation; break;
                case "HeartEyeL": eyeL = t; eL = t.localScale; break;
                case "HeartEyeR": eyeR = t; eR = t.localScale; break;
            }
        }
        words = new GameObject("Love").AddComponent<TextMesh>(); words.transform.SetParent(transform, false);
        words.transform.localPosition = Vector3.up * 2.7f; Fx.SetFont(words);
        words.anchor = TextAnchor.MiddleCenter; words.fontSize = 48; words.characterSize = .055f; words.color = new Color(1, .35f, .6f);
        words.text = new[] { "I \u2665 MARE!", "GIMME THAT BOX \u2665", "SO THIRSTY \u2665", "CRISPS... \u2665" }[Random.Range(0, 4)];
    }
    void Turn(Transform t, Quaternion rest, Vector3 worldAxis, float angle) {
        if (t) t.localRotation = Quaternion.AngleAxis(angle, t.parent.InverseTransformDirection(worldAxis)) * rest;
    }
    void LateUpdate() {
        float dt = Mathf.Max(Time.deltaTime, .0001f);
        var move = transform.position - last; last = transform.position; move.y = 0;
        float speed = move.magnitude < 3 ? move.magnitude / dt : 0;
        walk = Mathf.Lerp(walk, Mathf.Clamp01(speed / 6), 1 - Mathf.Exp(-8 * dt));
        stride += dt * (3 + walk * 9);
        float swing = Mathf.Sin(stride) * 42 * walk, grab = Mathf.Sin(Time.time * 9) * 12;
        var right = transform.right;
        Turn(legL, gL, right, swing); Turn(legR, gR, right, -swing);
        Turn(armL, aL, right, -78 + grab); Turn(armR, aR, right, -78 - grab); // arms out for the box
        Turn(head, hR, transform.forward, Mathf.Sin(Time.time * 3 + transform.GetSiblingIndex()) * 9); // dreamy head tilt
        float beat = 1 + Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 5)), 6) * .55f;
        if (eyeL) eyeL.localScale = eL * beat;
        if (eyeR) eyeR.localScale = eR * beat;
        var cam = Camera.main ? Camera.main : Camera.current;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;
        if (cam && words) words.transform.rotation = Quaternion.LookRotation(words.transform.position - cam.transform.position);
        if (Time.time < nextHeart) return;
        nextHeart = Time.time + Random.Range(.25f, .5f);
        var heart = Pv.Make("Heart", null, transform.position + Vector3.up * 2.1f + Random.insideUnitSphere * .4f, .2f);
        heart.AddComponent<FloatAway>();
    }
}
public class FloatAway : MonoBehaviour {
    float t; Vector3 size;
    void Start() => size = transform.localScale;
    void Update() {
        t += Time.deltaTime / 1.4f;
        if (t >= 1) { Destroy(gameObject); return; }
        transform.position += Vector3.up * Time.deltaTime * .9f;
        transform.Rotate(0, 180 * Time.deltaTime, 0);
        transform.localScale = size * (1 - t * t);
    }
}
