using Unity.Netcode;
using UnityEngine;
// Vanishing platform: solid for 3 s, gone for 1.5 s, synced by server time.
public class Blink : MonoBehaviour {
    public float phase;
    void Update() {
        var nm = NetworkManager.Singleton;
        float t = nm && nm.IsListening ? (float)nm.ServerTime.Time : Time.time;
        bool on = (t + phase) % 4.5f < 3;
        GetComponent<Collider>().enabled = on; GetComponent<Renderer>().enabled = on;
    }
}
