using UnityEngine;
// Keyboard and mouse controls.
public partial class Player {
    bool grabPressed, passPressed, usePressed, startPressed, jumpPressed;
    Vector2 stick; Vector3 aimFrom, aimDir; Transform hand, offHand;

    void SetupHands() {
        hand = new GameObject("RightHand").transform; offHand = new GameObject("LeftHand").transform;
        hand.SetParent(cam.transform, false); offHand.SetParent(cam.transform, false);
        hand.localPosition = new Vector3(.28f, -.25f, .55f); offHand.localPosition = new Vector3(-.28f, -.25f, .55f);
    }
    void ReadInput() {
        usePressed = flapPressed = snatchPressed = false;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (bagOpen) SetBag(false); else if (mapOpen) SetMap(false); else if (!intro) SetPause(!paused);
        }
        if (paused) { grabPressed = passPressed = jumpPressed = startPressed = false; stick = Vector2.zero; return; }
        if (!mapOpen && !bagOpen && Input.GetMouseButtonDown(0)) {
            if (Cursor.lockState == CursorLockMode.Locked) usePressed = true;
            else if (OverMinimap) SetMap(true);
            else if (!ResultOpen) Cursor.lockState = CursorLockMode.Locked;
        }
        flapPressed = !mapOpen && !bagOpen && Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(1);
        snatchPressed = !mapOpen && !bagOpen && Input.GetKeyDown(KeyCode.R);
        grabPressed = Input.GetKeyDown(KeyCode.E);
        passPressed = Input.GetKeyDown(KeyCode.G);
        jumpPressed = Input.GetKeyDown(KeyCode.Space);
        startPressed = Input.GetKeyDown(KeyCode.Return);
        stick = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        aimFrom = cam.transform.position; aimDir = cam.transform.forward;
    }
    void Look() {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        transform.Rotate(0, Input.GetAxis("Mouse X") * Sensitivity, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * Sensitivity, -80, 80);
        cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
    }
}
