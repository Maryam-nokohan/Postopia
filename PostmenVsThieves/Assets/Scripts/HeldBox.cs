using UnityEngine;
// Keeps the package between the frog's two hands, after the arms have been posed.
[DefaultExecutionOrder(210)]
public class HeldBox : MonoBehaviour {
    public HandAnim hands; public Transform frame; public bool firstPerson;
    void LateUpdate() {
        if (!hands || !frame || !hands.LeftHand || !hands.RightHand) return;
        Vector3 r = hands.RightHand.position, l = hands.LeftHand.position;
        float width = firstPerson ? .3f : Mathf.Clamp(Vector3.Distance(r, l), .35f, .7f);
        transform.rotation = frame.rotation * (firstPerson ? Quaternion.Euler(-14, 180, 0) : Quaternion.identity);
        transform.position = (r + l) / 2 - frame.up * width * .2f + frame.forward * width * (firstPerson ? .25f : .2f);
        var s = transform.parent ? transform.parent.lossyScale.x : 1;
        transform.localScale = Vector3.one * (width / s);
    }
}
