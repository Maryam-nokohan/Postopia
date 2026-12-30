using UnityEngine;
// Keeps the package between the frog's two hands, or on one of the stork's sockets, after the arms have been posed.
[DefaultExecutionOrder(210)]
public class HeldBox : MonoBehaviour {
    public HandAnim hands; public Transform frame; public bool firstPerson;
    [System.NonSerialized] public ThiefAnim tug; // set while a thief is pulling on the other side
    // stork only: level keeps a box upright; without it the item turns with the hand
    [System.NonSerialized] public Transform socket, level;
    [System.NonSerialized] public float size;
    [System.NonSerialized] public Vector3 offset, middle;
    [System.NonSerialized] public Quaternion turn = Quaternion.identity;

    void LateUpdate() {
        if (tug && tug.Fighting) {
            var up = transform.parent ? transform.parent.lossyScale.x : 1;
            transform.localScale = Vector3.one * (.32f / up);
            transform.rotation = tug.transform.rotation * Quaternion.Euler(0, 180, 0);
            transform.position = tug.Grip - Vector3.up * .1f;
            return;
        }
        if (socket) { OnSocket(); return; }
        if (!hands || !frame || !hands.LeftHand || !hands.RightHand) return;
        Vector3 r = hands.RightHand.position, l = hands.LeftHand.position;
        float width = firstPerson ? .3f : Mathf.Clamp(Vector3.Distance(r, l), .35f, .7f);
        transform.rotation = frame.rotation * (firstPerson ? Quaternion.Euler(-14, 180, 0) : Quaternion.identity);
        transform.position = (r + l) / 2 - frame.up * width * .2f + frame.forward * width * (firstPerson ? .25f : .2f);
        var s = transform.parent ? transform.parent.lossyScale.x : 1;
        transform.localScale = Vector3.one * (width / s);
    }
    void OnSocket() {
        transform.localScale = Vector3.one * (size / socket.lossyScale.x);
        var basis = level ? level.rotation : socket.rotation;
        transform.rotation = basis * turn;
        transform.position = socket.position + basis * offset - transform.rotation * middle * size;
    }
}
