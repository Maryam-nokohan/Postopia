using UnityEngine;
// Offline test frog: runs in a circle, stops and hops now and then.
public class FrogDemo : MonoBehaviour {
    public Vector3 centre; public float radius = 3, angle; public FrogAnim anim;
    void Update() {
        float t = (Time.time + radius) % 9;
        bool rest = t > 7, hop = t > 3 && t < 3.8f;
        float speed = rest ? 0 : 4;
        angle += speed / radius * Time.deltaTime;
        var p = centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
        float ground = centre.y - 1;
        if (Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 10, ~0, QueryTriggerInteraction.Ignore)) ground = hit.point.y;
        p.y = ground + (hop ? Mathf.Sin((t - 3) / .8f * Mathf.PI) * 1.2f : 0);
        transform.position = p;
        transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)));
        anim.Set(speed, !hop);
    }
}
