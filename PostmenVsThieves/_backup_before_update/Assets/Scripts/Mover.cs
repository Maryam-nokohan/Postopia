using Unity.Netcode;
using UnityEngine;
// Cars, buses, shutters, hunters. Driven by shared server time, so every client agrees.
public class Mover : MonoBehaviour {
    public Vector3 offset; public float period = 8;
    Vector3 start;
    void Awake() => start = transform.position;
    void Update() {
        var nm = NetworkManager.Singleton;
        float t = nm && nm.IsListening ? (float)nm.ServerTime.Time : Time.time;
        transform.position = start + offset * Mathf.PingPong(t * 2 / period, 1);
    }
}
