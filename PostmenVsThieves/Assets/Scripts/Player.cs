using Unity.Netcode;
using UnityEngine;
public partial class Player : NetworkBehaviour {
    public float speed = 7, jump = 9, gravity = 20;
    public NetworkVariable<bool> carrying = new();
    public NetworkVariable<double> shieldUntil = new();
    public NetworkVariable<bool> leaking = new(), plugged = new();
    public NetworkVariable<int> sips = new();
    public bool climbing;
    float shoesUntil, shoesReady, energyUntil, hop, dripTimer; Vector3 wallN; bool intro, wasRunning; int drop;
    GameObject can, shoes;
    public bool IsPostman => OwnerClientId % 2 == 0;
    CharacterController cc; Camera cam; GameObject box;
    float vy, pitch, portalLock;
    readonly float[] cool = new float[4];
    float trackUntil, msgUntil; string msg = "";
    float boost = 1, boostUntil, stamina = 1; Transform pending;
    void OnTriggerStay(Collider c) {
        var t = c.GetComponent<Trap>();
        if (!t || !IsOwner) return;
        switch (t.kind) {
            case TrapKind.JumpPad: vy = 18; break;
            case TrapKind.Fan: vy = 8; break;
            case TrapKind.Car: vy = 11; break;
            case TrapKind.Boost: boost = 1.9f; boostUntil = Time.time + 1.5f; break;
            case TrapKind.Mud: boost = .4f; boostUntil = Time.time + .3f; break;
            case TrapKind.Teleport: if (Time.time >= portalLock) pending = t.destination; break;
        }
    }
    public override void OnNetworkSpawn() {
        cc = GetComponent<CharacterController>();
        box = transform.Find("Box").gameObject;
        transform.Find("Body").GetComponent<Renderer>().material.color = IsPostman ? Color.blue : Color.red;
        if (!IsOwner) { cc.enabled = false; return; }
        transform.Find("Body").gameObject.SetActive(false);
        if (Camera.main) Camera.main.gameObject.SetActive(false);
        cam = new GameObject("FPSCamera").AddComponent<Camera>();
        cam.transform.SetParent(transform, false); cam.transform.localPosition = Vector3.up * .7f;
        cam.nearClipPlane = .1f;
        CreateMap();
        can = Block(PrimitiveType.Cylinder, cam.transform, new Vector3(.3f, -.3f, .7f), new Vector3(.15f, .15f, .15f), Color.green);
        shoes = new GameObject("Shoes"); shoes.transform.SetParent(cam.transform, false);
        foreach (int s in new[] { -1, 1 }) Block(PrimitiveType.Cube, shoes.transform, new Vector3(s * .2f, -.45f, .8f), new Vector3(.22f, .14f, .4f), Color.cyan);
        Teleport(Spawn);
    }
    public override void OnNetworkDespawn() { if (IsOwner) Cursor.lockState = CursorLockMode.None; }
    Vector3 Spawn => Game.Mark(IsPostman ? "PostSpawn" : "ThiefSpawn") + Vector3.right * (OwnerClientId / 2) * 1.5f;
    void Teleport(Vector3 p) { cc.enabled = false; transform.position = p + Vector3.up * 1.2f; cc.enabled = true; vy = 0; }
    [ClientRpc] public void RespawnClientRpc() { if (IsOwner) Teleport(Spawn); }
    void Update() {
        box.SetActive(carrying.Value);
        Drip();
        var g = Game.I;
        if (!IsOwner || !g) return;
        if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
        if (IsServer && !g.running.Value && Input.GetKeyDown(KeyCode.Return)) g.StartMatch();
        if (g.running.Value && !wasRunning) StartCoroutine(Cinematic());
        wasRunning = g.running.Value;
        can.SetActive(carrying.Value); shoes.SetActive(climbing);
        if (intro) return;
        Move(); Portals(g); UpdateMap();
        if (pending) { Teleport(pending.position); portalLock = Time.time + 3; pending = null; }
        if (!g.running.Value) return;
        if (Input.GetKeyDown(KeyCode.E)) StealServerRpc();
        bool hold = leaking.Value && Input.GetKey(KeyCode.H);
        if (hold != plugged.Value) PlugServerRpc(hold);
        if (hold) return; // hands are busy: no drink, no gadgets
        if (carrying.Value && sips.Value < 2 && Time.time >= energyUntil && Input.GetKeyDown(KeyCode.V)) { energyUntil = Time.time + 4; stamina = 1; DrinkServerRpc(); }
        if (IsPostman && Input.GetKeyDown(KeyCode.G) && Time.time >= shoesReady) { shoesUntil = Time.time + 10; shoesReady = Time.time + 20; }
        if (!IsPostman && Input.GetKeyDown(KeyCode.T) && Time.time >= cool[3]) { cool[3] = Time.time + 15; GadgetServerRpc(3); }
        KeyCode[] keys = { KeyCode.Q, KeyCode.F, KeyCode.R };
        for (int i = 0; i < 3; i++)
            if (Input.GetKeyDown(keys[i]) && Time.time >= cool[i]) {
                cool[i] = Time.time + 15;
                if (!IsPostman && i == 2) trackUntil = Time.time + 6; else GadgetServerRpc(i);
            }
    }
    void Move() {
        if (Cursor.lockState == CursorLockMode.Locked) {
            transform.Rotate(0, Input.GetAxis("Mouse X") * 2, 0);
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2, -85, 85);
            }
        cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
        var dir = Vector3.ClampMagnitude(transform.right * Input.GetAxisRaw("Horizontal") + transform.forward * Input.GetAxisRaw("Vertical"), 1);
        if (cc.isGrounded && vy < 0) vy = -2;
        cam.transform.localPosition = Vector3.up * .7f;
        float fwd = Input.GetAxisRaw("Vertical");
        RaycastHit hit = default;
        bool wall = Time.time < shoesUntil && (climbing || fwd > 0)
            && Physics.Raycast(transform.position, climbing ? -wallN : transform.forward, out hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) < .2f && !hit.collider.GetComponentInParent<Player>();
        if (climbing && !wall && fwd > 0) { vy = 8; hop = .5f; } // step over the roof edge
        climbing = wall;
        if (climbing) {
            wallN = hit.normal; vy = 0;
            cc.Move((Vector3.up * fwd * speed * .7f - wallN) * Time.deltaTime);
            // the wall becomes the floor: look up it, with your shoes on it
            cam.transform.position = transform.position + wallN * .6f;
            cam.transform.rotation = Quaternion.LookRotation(Vector3.up, wallN) * Quaternion.Euler(30, 0, 0);
            return;
        }
        if (Input.GetButtonDown("Jump") && cc.isGrounded) vy = jump;
        vy -= gravity * Time.deltaTime;
        bool sprint = Input.GetKey(KeyCode.LeftShift) && stamina > 0 && dir != Vector3.zero;
        stamina = Mathf.Clamp01(stamina + Time.deltaTime * (sprint ? -.25f : .15f));
        var v = dir * speed * (sprint ? 1.45f : 1);
        if (Time.time < energyUntil) v *= 1.6f;
        if (plugged.Value) v *= .75f;
        if (Time.time < boostUntil) v *= boost;
        if ((hop -= Time.deltaTime) > 0) v = transform.forward * speed;
        cc.Move((v + Vector3.up * vy) * Time.deltaTime);
        if (transform.position.y < -70) Teleport(Spawn);
    }
    void Portals(Game g) {
        if (Time.time < portalLock) return;
        if (g.portalOn.Value && Vector3.Distance(transform.position, g.portalPos.Value) < 2) Go("UndergroundSpawn");
        else if (Vector3.Distance(transform.position, Game.Mark("UndergroundExit")) < 2) Go("ExitReturn");
    }
    void Go(string mark) { Teleport(Game.Mark(mark)); portalLock = Time.time + 3; }
    [ServerRpc] void StealServerRpc() {
        if (carrying.Value || !Game.I.running.Value) return;
        foreach (var p in FindObjectsOfType<Player>())
            if (p.IsPostman != IsPostman && p.carrying.Value && p.shieldUntil.Value < Game.I.Now
                && Vector3.Distance(p.transform.position, transform.position) < (p.plugged.Value ? 4.5f : 3)) {
                sips.Value = p.sips.Value; leaking.Value = p.leaking.Value;
                p.carrying.Value = false; p.leaking.Value = false; carrying.Value = true; return;
            }
    }
    [ServerRpc] void PlugServerRpc(bool on) => plugged.Value = on;
    [ServerRpc] void DrinkServerRpc() { if (carrying.Value && sips.Value < 2) sips.Value++; }
    static GameObject Block(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c) {
        var o = GameObject.CreatePrimitive(t); Destroy(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale;
        o.GetComponent<Renderer>().material.color = c; return o;
    }
    void Drip() { // every client draws the trail itself
        if (!leaking.Value || plugged.Value || (dripTimer -= Time.deltaTime) > 0) return;
        dripTimer = .12f;
        if (!Physics.Raycast(transform.position, Vector3.down, out var hit, 30, ~0, QueryTriggerInteraction.Ignore)) return;
        var d = Block(PrimitiveType.Cylinder, null, hit.point + Vector3.up * .03f, new Vector3(.7f, .02f, .7f), drop++ % 2 == 0 ? Color.green : Color.magenta);
        Destroy(d, 10);
    }
    System.Collections.IEnumerator Cinematic() {
        intro = true; climbing = false;
        var look = new GameObject("IntroCam").AddComponent<Camera>(); look.depth = 10;
        var frogs = GetComponent<FrogVisual>();
        // staged around the two marks, so it follows them if the city changes
        Vector3 po = Game.Mark("PostOffice"), ga = Game.Mark("Garage");
        po.y = ga.y = 0;
        var cast = new[] {
            frogs.Prop(po + new Vector3(-2, 0, 0), 90), frogs.Prop(ga + new Vector3(3, 0, 2), -90),
            frogs.Prop(ga + new Vector3(3, 0, 0), -90), frogs.Prop(ga + new Vector3(3, 0, -2), -90) };
        var gift = Block(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(.4f, .4f, .4f), Color.green);
        for (float t = 0; t < Game.Intro; t += Time.deltaTime) {
            bool post = t < Game.Intro / 2; float k = post ? t / 3.5f : (t - 3.5f) / 3.5f;
            look.transform.position = post ? Vector3.Lerp(po + new Vector3(10, 3, -7), po + new Vector3(4, 2, -3), k)
                                           : Vector3.Lerp(ga + new Vector3(-10, 3, 0), ga + new Vector3(-4, 1.8f, 0), k);
            look.transform.LookAt(post ? po + new Vector3(-2, 1.3f, 0) : ga + new Vector3(3, 1, 0));
            gift.transform.position = Vector3.Lerp(po + new Vector3(-4, 1.6f, 0), po + new Vector3(-1.4f, 1.1f, 0), k * 2);
            for (int i = 1; i < 4; i++) cast[i].transform.position = ga + new Vector3(3, post ? 0 : Mathf.Abs(Mathf.Sin(t * 6 + i)) * .4f, 4 - i * 2);
            yield return null;
        }
        Destroy(look.gameObject); Destroy(gift); foreach (var f in cast) Destroy(f);
        intro = false;
    }
    [ServerRpc] void GadgetServerRpc(int i) {
        var g = Game.I;
        if (IsPostman) {
            if (i == 0) shieldUntil.Value = g.Now + 5;
            if (i == 1) g.jamUntil.Value = 0;
            if (i == 2) AlarmClientRpc(transform.position);
        } else {
            if (i == 0) g.jamUntil.Value = g.Now + 6;
            if (i == 1) SmokeClientRpc(transform.position);
            if (i == 3) foreach (var p in FindObjectsOfType<Player>())
                if (p.carrying.Value && p != this && Vector3.Distance(p.transform.position, transform.position) < 12) p.leaking.Value = true;
        }
    }
    [ClientRpc] void SmokeClientRpc(Vector3 p) {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(s.GetComponent<Collider>());
        s.transform.position = p; s.transform.localScale = Vector3.one * 6;
        s.GetComponent<Renderer>().material.color = Color.gray;
        Destroy(s, 5);
    }
    [ClientRpc] void AlarmClientRpc(Vector3 p) {
        var me = NetworkManager.LocalClient.PlayerObject.GetComponent<Player>();
        if (!me.IsPostman) return;
        me.msg = $"ALARM! Teammate {Vector3.Distance(me.transform.position, p):0} m away"; me.msgUntil = Time.time + 4;
    }
}
