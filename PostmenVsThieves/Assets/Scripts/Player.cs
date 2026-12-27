using Unity.Netcode;
using UnityEngine;
public partial class Player : NetworkBehaviour {
    public float speed = 20, jump = 9, gravity = 20; // Space to jump
    public NetworkVariable<bool> carrying = new();
    public NetworkVariable<double> shieldUntil = new(), dizzyUntil = new(), stickyUntil = new(), fastUntil = new();
    public NetworkVariable<int> item = new();
    public NetworkVariable<bool> leaking = new(), plugged = new(); // kept for the Game and frog scripts
    public NetworkVariable<int> sips = new();
    public bool climbing;
    public bool IsPostman => IsBot ? botPostman : GameMode.Single ? GameMode.HumanPostman : OwnerClientId % 2 == 0;
    public Item Held => (Item)item.Value;
    public bool Dizzy => Game.I && dizzyUntil.Value > Game.I.Now;
    CharacterController cc; Camera cam; GameObject box, menuCamera, can, heldItem, sling;
    float vy, pitch, portalLock, boostUntil, ladderUntil, stoneReady, msgUntil; int shownItem = -1, brandUses;
    bool intro, wasRunning; Transform pending; string msg = "";

    void OnTriggerStay(Collider c) {
        if (!IsLocal) return;
        if (c.GetComponent<LadderZone>()) ladderUntil = Time.time + .15f;
        var t = c.GetComponent<Trap>();
        if (!t) return;
        if (t.kind == TrapKind.Boost) boostUntil = Time.time + 1.5f;
        else if (t.kind == TrapKind.Teleport && Time.time >= portalLock) pending = t.destination;
    }
    public override void OnNetworkSpawn() {
        cc = GetComponent<CharacterController>();
        box = transform.Find("Box").gameObject;
        transform.Find("Body").GetComponent<Renderer>().material.color = IsPostman ? Color.blue : Color.red;
        if (IsBot) { // a bot keeps its collider so it can walk, on the layer rays ignore
            gameObject.layer = 2;
            Teleport(Spawn);
            return;
        }
        if (!IsOwner) {
            cc.enabled = false;
            var block = new GameObject("Block") { layer = 2 }; block.transform.SetParent(transform, false); // so you can't walk through other players
            var capsule = block.AddComponent<CapsuleCollider>(); capsule.radius = .4f; capsule.height = 2;
            return;
        }
        transform.Find("Body").gameObject.SetActive(false);
        if (Camera.main) { menuCamera = Camera.main.gameObject; menuCamera.SetActive(false); }
        cam = new GameObject("FPSCamera").AddComponent<Camera>();
        cam.transform.SetParent(transform, false); cam.transform.localPosition = Vector3.up * .7f;
        cam.nearClipPlane = .05f; localCam = cam;
        gameObject.layer = 2;
        CreateMap(); SetupView(); SetupHands();
        can = Model("MareDrink", hand, new Vector3(0, -.14f, 0), 1);
        sling = new GameObject("Slingshot"); sling.transform.SetParent(offHand, false);
        foreach (int s in new[] { -1, 1 }) Fx.Block(PrimitiveType.Cube, sling.transform, new Vector3(s * .05f, .08f, 0), new Vector3(.025f, .14f, .025f), new Color(.5f, .3f, .1f), null).transform.localRotation = Quaternion.Euler(0, 0, -s * 20);
        Fx.Block(PrimitiveType.Cube, sling.transform, new Vector3(0, -.03f, 0), new Vector3(.03f, .12f, .03f), new Color(.5f, .3f, .1f), null);
        Teleport(Spawn);
    }
    public override void OnNetworkDespawn() {
        if (!IsLocal) return;
        Cursor.lockState = CursorLockMode.None;
        if (menuCamera) menuCamera.SetActive(true);
    }
    Vector3 Spawn => Game.Mark(IsPostman ? "PostSpawn" : "ThiefSpawn") + Vector3.right * (IsBot ? botSlot : (int)(OwnerClientId / 2)) * 1.5f;
    void Teleport(Vector3 p) { cc.enabled = false; transform.position = p + Vector3.up * 1.2f; cc.enabled = true; vy = 0; }
    [ClientRpc] public void RespawnClientRpc() {
        if (!IsOwner) return;
        stoneReady = boostUntil = 0; pending = null; brandUses = 0;
        Teleport(Spawn);
    }
    public void Say(string s) { msg = s; msgUntil = Time.time + 3; }

    void Update() {
        box.SetActive(carrying.Value);
        Stars();
        GadgetVisuals();
        var g = Game.I;
        if (!g || !IsSpawned) return;
        if (IsServer) ServerTick(g);
        Posse();
        if (IsBot) { if (IsServer) BotUpdate(g); return; }
        if (!IsOwner) return;
        ReadInput();
        if (struggle.Value) { StruggleUpdate(); return; }
        EndStruggleView();
        GadgetUpdate();
        if (IsServer && !g.running.Value && startPressed) g.StartMatch();
        if (g.running.Value && !wasRunning) { StartCoroutine(Cinematic()); Say(IsPostman ? $"Fetch the {Brands.Drink} at the Post Office!" : $"Hit a postman, then grab the {Brands.Drink}!"); }
        wasRunning = g.running.Value;
        ShowHands();
        if (intro) return;
        Move(); Portals(g); UpdateMap();
        if (pending) { Teleport(pending.position); portalLock = Time.time + 3; pending = null; WarpFx(); }
        if (!g.running.Value) return;
        if (grabPressed && !ClawUse()) StealServerRpc();
        if (usePressed) {
            if (Held != Item.None) { brandUses++; Say($"{Brands.Name(Held)}: {Brands.Hint(Held)}"); UseItemServerRpc(aimDir); }
            else if (!IsPostman && Time.time >= stoneReady) { stoneReady = Time.time + 5; StoneServerRpc(aimFrom, aimDir); }
        }
    }
    void ShowHands() {
        can.SetActive(carrying.Value);
        sling.SetActive(!IsPostman && Held == Item.None);
        if (shownItem == item.Value) return;
        shownItem = item.Value;
        if (heldItem) Destroy(heldItem);
        if (Held != Item.None && !(HasGadgetArms && FrogGadgets.Has(Held))) heldItem = Model(Held.ToString(), offHand, new Vector3(0, -.08f, 0), 1);
    }
    void Move() {
        Look();
        var forward = transform.forward;
        var dir = Vector3.ClampMagnitude(Vector3.Cross(Vector3.up, forward) * stick.x + forward * stick.y, 1);
        float v = speed;
        if (Time.time < boostUntil || fastUntil.Value > Game.I.Now) v *= 1.5f;
        if (Dizzy) v *= .4f;
        if (stickyUntil.Value > Game.I.Now) v *= .35f;
        if (cc.isGrounded && vy < 0) vy = -2;
        if (jumpPressed && cc.isGrounded && stickyUntil.Value <= Game.I.Now) vy = jump; // no jumping while stuck in gum
        vy -= gravity * Time.deltaTime;
        if (Time.time < ladderUntil && stick.y > .2f) vy = 4; // walk into a ladder to climb it
        Climb();
        if (laptopOut) v *= .35f;
        cc.Move((dir * v + Vector3.up * vy) * Time.deltaTime);
        if (transform.position.y < -70) Teleport(Spawn);
    }
    void Portals(Game g) {
        if (Time.time < portalLock) return;
        var flat = transform.position - g.portalPos.Value; float height = Mathf.Abs(flat.y - 1); flat.y = 0;
        if (g.portalOn.Value && flat.magnitude < 1.4f && height < 2) Go("UndergroundSpawn", "A portal! Find the glowing exit.");
        else if (Vector3.Distance(transform.position, Game.Mark("UndergroundExit")) < 2.5f) Go("ExitReturn", "Back in the city!");
    }
    void Go(string mark, string say) { Teleport(Game.Mark(mark)); portalLock = Time.time + 3; WarpFx(); Say(say); }

    // ---------- server ----------
    [ClientRpc] void TellClientRpc(string s) { if (IsLocal) Say(s); }
    [ServerRpc] void StealServerRpc() {
        var g = Game.I;
        if (carrying.Value || struggle.Value || !g.running.Value) return;
        if (dizzyUntil.Value > g.Now) { TellClientRpc("You're too dizzy to grab!"); return; }
        Player target = null; float best = float.MaxValue;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.IsPostman == IsPostman || !p.carrying.Value) continue;
            var to = p.transform.position - transform.position; to.y *= .5f; // forgiving when one of you is jumping
            if (to.magnitude < best) { best = to.magnitude; target = p; }
        }
        if (!target) { TellClientRpc("No opponent is carrying the drink."); return; }
        if (target.struggle.Value) { TellClientRpc("They are wrestling a cowboy! Wait for it..."); return; }
        if (target.Shielded) { TellClientRpc("Bubble shield! You can't take it."); return; }
        if (best > (target.Dizzy ? 5 : 3.5f)) { TellClientRpc($"Too far! Get closer ({best:0} m)."); return; }
        target.carrying.Value = false; carrying.Value = true; credits.Value += 15;
        target.TellClientRpc("Your drink was stolen! Grab it back!"); TellClientRpc($"You grabbed the {Brands.Drink}!");
    }
    [ServerRpc] void StoneServerRpc(Vector3 from, Vector3 dir) {
        var g = Game.I;
        if (IsPostman || !g.running.Value) return;
        dir.Normalize(); Player hit = null; float best = 14; // degrees of aim assist
        foreach (var p in FindObjectsOfType<Player>()) {
            var to = p.transform.position + Vector3.up * .4f - from; float angle = Vector3.Angle(dir, to);
            if (!p.IsPostman || p.Shielded || to.magnitude > 24 || angle >= best) continue;
            if (Physics.Linecast(from, p.transform.position + Vector3.up * .4f, out var wall, ~(1 << 2), QueryTriggerInteraction.Ignore) && !wall.collider.GetComponentInParent<Player>()) continue;
            hit = p; best = angle;
        }
        StoneClientRpc(from, hit ? hit.transform.position + Vector3.up * .8f : from + dir * 24);
        if (!hit) return;
        hit.dizzyUntil.Value = g.Now + 4;
        hit.TellClientRpc("BONK! You're dizzy!"); TellClientRpc("Direct hit! Go grab the drink!");
    }
    [ClientRpc] void StoneClientRpc(Vector3 a, Vector3 b) => Fx.Stone(a, b);
    System.Collections.IEnumerator Cinematic() {
        intro = true;
        var look = new GameObject("IntroCam").AddComponent<Camera>(); look.depth = 10;
        var frogs = GetComponent<FrogVisual>();
        Vector3 po = Game.Mark("PostOffice"), ga = Game.Mark("Garage");
        po.y = ga.y = 0;
        var cast = new[] {
            frogs.Prop(po + new Vector3(-2, 0, 0), 90), frogs.Prop(ga + new Vector3(3, 0, 2), -90),
            frogs.Prop(ga + new Vector3(3, 0, 0), -90), frogs.Prop(ga + new Vector3(3, 0, -2), -90) };
        var gift = Fx.Block(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(.4f, .4f, .4f), Brands.Tint(Item.None), Brands.Logo(Item.None));
        for (float t = 0; t < Game.Intro; t += Time.deltaTime) {
            bool post = t < Game.Intro / 2; float k = post ? t / 3.5f : (t - 3.5f) / 3.5f;
            look.transform.position = post ? Vector3.Lerp(po + new Vector3(10, 3, -7), po + new Vector3(4, 2, -3), k)
                                           : Vector3.Lerp(ga + new Vector3(-10, 3, 0), ga + new Vector3(-4, 1.8f, 0), k);
            look.transform.LookAt(post ? po + new Vector3(-2, 1.3f, 0) : ga + new Vector3(3, 1, 0));
            gift.transform.position = Vector3.Lerp(po + new Vector3(-4, 1.6f, 0), po + new Vector3(-1.4f, 1.1f, 0), k * 2);
            yield return null;
        }
        Destroy(look.gameObject); Destroy(gift); foreach (var f in cast) Destroy(f);
        intro = false;
    }
}
