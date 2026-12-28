using System.Collections;
using Unity.Netcode;
using UnityEngine;
// Sits on the Player prefab. You see your own hands; everyone else sees a whole frog (thief) or stork (postman).
public class FrogVisual : MonoBehaviour {
    public GameObject bodyPrefab, armsPrefab;
    public AnimationClip bodyIdle, bodyRun, bodyJump, armsIdle, armsRun, armsJump;
    [Tooltip("Postmen. Built by Tools > Postopia > Build Stork Legacy Prefabs.")]
    public GameObject storkBody, storkArms;
    [Tooltip("AI frogs that run near you, for testing alone. Set to 0 for real matches.")]
    public int demoFrogs = 0;
    public float eyeHeight = .55f;
    public float modelYaw = 0;
    const int ArmsLayer = 31;
    FrogAnim frog; CharacterController cc; Camera cam; Vector3 last; float speed, airTime;
    bool owner, ready;
    public bool Ready => ready;
    public StorkAnim Stork { get; private set; } // null on thieves

    IEnumerator Start() {
        var net = GetComponent<NetworkObject>();
        while (!net.IsSpawned) yield return null;
        owner = net.IsOwner && !GetComponent<Player>().IsBot; cc = GetComponent<CharacterController>();
        var body = transform.Find("Body");
        if (body) body.GetComponent<Renderer>().enabled = false;
        if (owner) {
            Transform c;
            while (!(c = transform.Find("FPSCamera"))) yield return null;
            cam = c.GetComponent<Camera>();
            if (GetComponent<Player>().IsPostman && storkArms) SetupStorkArms(); else SetupArms();
            yield return new WaitForSeconds(.5f);
            
        } else {
            if (GetComponent<Player>().IsPostman && storkBody) Stork = MakeStork(transform, new Vector3(0, -1, 0), GetComponent<Player>());
            else frog = MakeBody(transform, new Vector3(0, -1, 0));
            // team marker: blue = postman, red = thief
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            dot.transform.localPosition = Vector3.up * 1.05f; dot.transform.localScale = Vector3.one * .18f;
            dot.GetComponent<Renderer>().material.color = GetComponent<Player>().IsPostman ? Color.blue : Color.red;
        }
        last = transform.position; ready = true;
    }

    // A holder keeps the rotation and scale that the FBX importer put on the model.
    GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos) {
        var holder = new GameObject(prefab.name + "_holder");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0, modelYaw, 0);
        return Instantiate(prefab, holder.transform, false);
    }

    FrogAnim MakeBody(Transform parent, Vector3 pos) {
        var a = Spawn(bodyPrefab, parent, pos).AddComponent<FrogAnim>();
        a.Setup(bodyIdle, bodyRun, bodyJump); FrogGadgets.Paint(a.gameObject);
        a.gameObject.AddComponent<HandAnim>().Setup(parent, false);
        parent.gameObject.AddComponent<FrogMouth>().Setup(a.transform);
        return a;
    }

    StorkAnim MakeStork(Transform parent, Vector3 pos, Player player) {
        var go = Spawn(storkBody, parent, pos);
        var a = go.AddComponent<StorkAnim>(); a.Setup(player, parent, false);
        AddStorkHands(go, parent, false);
        return a;
    }
    // laptop, tug of war, cheering: the same arm poses as the frog, on top of the stork's clips
    static void AddStorkHands(GameObject go, Transform view, bool local) {
        var h = go.AddComponent<HandAnim>(); h.clipHold = true; h.Setup(view, local);
    }
    void SetupStorkArms() {
        var go = Spawn(storkArms, cam.transform, Vector3.zero);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = ArmsLayer;
        Stork = go.AddComponent<StorkAnim>(); Stork.Setup(GetComponent<Player>(), cam.transform, true);
        AddStorkHands(go, cam.transform, true);
        ArmsCamera();
    }

    void SetupArms() {
        // the new arms and their clips live in Resources/Frog, so nothing has to be linked by hand
        var gadgetArms = Resources.Load<GameObject>("Frog/FrogArms");
        var clips = Resources.LoadAll<AnimationClip>("Frog/FrogArms");
        AnimationClip Find(string n) => System.Array.Find(clips, c => c.name.EndsWith(n));
        bool ready = gadgetArms && Find("FP_Idle") && Find("FP_Run") && Find("FP_Jump");
        var go = Spawn(ready ? gadgetArms : armsPrefab, cam.transform, new Vector3(0, -1.52f, -.02f));
        frog = go.AddComponent<FrogAnim>();
        if (ready) {
            frog.Setup(Find("FP_Idle"), Find("FP_Run"), Find("FP_Jump"));
            FrogGadgets.Paint(go);
            CanInHand(go);
            go.AddComponent<FrogGadgets>().Setup(GetComponent<Player>(), clips, cam.transform.Find("RightHand"), cam.transform.Find("LeftHand"));
        } else frog.Setup(armsIdle, armsRun, armsJump);
        go.AddComponent<HandAnim>().Setup(cam.transform, true); // hold, catch, throw...
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = ArmsLayer;
        ArmsCamera();
    }
    void ArmsCamera() {
        // a second camera draws the hands on top, so they never poke into walls
        cam.cullingMask &= ~(1 << ArmsLayer);
        cam.nearClipPlane = .05f; cam.fieldOfView = 60;
        var over = new GameObject("ArmsCamera").AddComponent<Camera>();
        over.transform.SetParent(cam.transform, false);
        over.clearFlags = CameraClearFlags.Depth; over.cullingMask = 1 << ArmsLayer;
        over.depth = cam.depth + 1; over.fieldOfView = 60; over.nearClipPlane = .02f; over.farClipPlane = 5;
        var map = GameObject.Find("MapCamera");
        if (map) map.GetComponent<Camera>().cullingMask &= ~(1 << ArmsLayer);
    }

    // the bottle in the gadget animations becomes the same can as in the package
    static void CanInHand(GameObject arms) {
        foreach (var t in arms.GetComponentsInChildren<Transform>(true)) {
            var f = t.name == "Item_Bottle" ? t.GetComponent<MeshFilter>() : null;
            if (!f || !f.sharedMesh) continue;
            var b = f.sharedMesh.bounds;
            int up = b.size.x > b.size.y && b.size.x > b.size.z ? 0 : b.size.y > b.size.z ? 1 : 2;
            var axis = Vector3.zero; axis[up] = 1;
            float height = t.TransformVector(axis * b.size[up]).magnitude;
            var can = Pv.Make("CanFake", null, Vector3.zero, height);
            can.transform.SetPositionAndRotation(t.TransformPoint(b.center), Quaternion.FromToRotation(Vector3.up, t.TransformDirection(axis)));
            t.GetComponent<Renderer>().forceRenderingOff = true;
            can.transform.SetParent(t, true);
        }
    }

    public GameObject Prop(Vector3 pos, float yaw, bool postman = false) {
        var o = new GameObject(postman ? "IntroStork" : "IntroFrog"); o.transform.position = pos; o.transform.rotation = Quaternion.Euler(0, yaw, 0);
        if (postman && storkBody) MakeStork(o.transform, Vector3.zero, null); else MakeBody(o.transform, Vector3.zero);
        return o;
    }

    void SpawnDemo(int i) {
        var go = new GameObject("DemoFrog_" + i);
        var d = go.AddComponent<FrogDemo>();
        d.centre = transform.position + transform.forward * 8;
        d.radius = 2.5f + i * 1.5f; d.angle = i * 2.1f;
        d.anim = MakeBody(go.transform, Vector3.zero);
    }

    void LateUpdate() {
        if (!ready || Time.deltaTime <= 0) return;
        var move = transform.position - last; last = transform.position;
        if (move.magnitude > 5) return; // teleport
        float now = new Vector2(move.x, move.z).magnitude / Time.deltaTime;
        speed = Mathf.Lerp(speed, now, 1 - Mathf.Exp(-12 * Time.deltaTime));
        bool onGround = owner ? cc.isGrounded
            : Physics.Raycast(transform.position, Vector3.down, 1.25f, ~0, QueryTriggerInteraction.Ignore);
        airTime = onGround ? 0 : airTime + Time.deltaTime;
        if (frog) frog.Set(speed, airTime < .12f);
        if (Stork) Stork.Set(speed, airTime < .12f);
        if (owner && cam) {
            var me = GetComponent<Player>(); // empty hands hang lower, out of the way
            if (frog) {
                var rig = frog.transform.parent;
                float low = me.carrying.Value || me.Held != Item.None ? -1.52f : me.IsPostman ? -1.66f : -1.58f;
                var at = rig.localPosition; at.y = Mathf.MoveTowards(at.y, low, Time.deltaTime * .8f); rig.localPosition = at;
            }
            var p = cam.transform.localPosition;
            if (p.y > 0 && !GetComponent<Player>().climbing) { p.y = eyeHeight; cam.transform.localPosition = p; } // frog eye level
        }
    }
}
