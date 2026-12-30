using Unity.Netcode;
using UnityEngine;
public partial class Player : NetworkBehaviour {
    public float speed = 15, jump = 9, gravity = 20; // Space to jump
    public NetworkVariable<bool> carrying = new();
    public NetworkVariable<double> shieldUntil = new(), dizzyUntil = new(), stickyUntil = new(), fastUntil = new();
    public NetworkVariable<int> item = new();
    public NetworkVariable<bool> leaking = new(), plugged = new(); // kept for the Game and frog scripts
    public NetworkVariable<int> sips = new();
    public bool climbing;
    public NetworkVariable<int> team = new(), slot = new(); // chosen in the lobby
    public bool IsPostman => team.Value == 0;
    public Item Held => (Item)item.Value;
    public bool Dizzy => Game.I && dizzyUntil.Value > Game.I.Now;
    CharacterController cc; Camera cam; GameObject box, menuCamera, can, heldItem, sling;
    float vy, pitch, portalLock, boostUntil, ladderUntil, stoneReady, msgUntil; int brandUses;
    Slingshot slingshot, remoteSling; Vector3? muzzle;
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
        if (IsServer && !IsBot && !IsOwner) StartCoroutine(SendGum());
        box = transform.Find("Box").gameObject;
        transform.Find("Body").GetComponent<Renderer>().material.color = IsPostman ? Color.blue : Color.red;
        if (IsBot) { // a bot keeps its collider so it can walk, on the layer rays ignore
            gameObject.layer = 2;
            foreach (var other in FindObjectsOfType<Player>()) // bots must not climb on each other
                if (other != this && other.IsBot && other.cc) Physics.IgnoreCollision(cc, other.cc);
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
        cam.nearClipPlane = .1f; localCam = cam; // .05 made distant surfaces flicker
        if (!FindObjectOfType<AudioListener>()) cam.gameObject.AddComponent<AudioListener>(); // for the new sounds
        gameObject.layer = 2;
        CreateMap(); SetupView(); SetupHands();
        can = Model("MareDrink", hand, new Vector3(0, -.14f, 0), 1); can.SetActive(false); // the package box replaced this bottle
        sling = new GameObject("Slingshot"); sling.transform.SetParent(offHand, false);
        slingshot = Slingshot.Create(sling, transform, cam.transform, true);
        Teleport(Spawn);
    }
    public override void OnNetworkDespawn() {
        if (looseProp) Destroy(looseProp);
        if (looseBeam) Destroy(looseBeam.gameObject);
        if (tongue) Destroy(tongue.gameObject);
        if (carryBeam) Destroy(carryBeam.gameObject);
        if (!IsLocal) return;
        ForgetGum();
        EndVision();
        Cursor.lockState = CursorLockMode.None;
        if (menuCamera) menuCamera.SetActive(true);
    }
    Vector3 Spawn => Game.Mark(IsPostman ? "PostSpawn" : "ThiefSpawn") + Vector3.right * slot.Value * 1.5f;
    void Teleport(Vector3 p) { EndWallWalk(Vector3.zero, true); cc.enabled = false; transform.position = p + Vector3.up * 1.2f; cc.enabled = true; vy = 0; }
    [ClientRpc] public void RespawnClientRpc() {
        if (!IsOwner) return;
        SetPause(false); shoesArmed = false; SetBag(false);
        stoneReady = boostUntil = laptopReady = 0; pending = null; brandUses = 0; myRuns = myPoints = 0; partyAt = -10;
        Teleport(Spawn);
    }
    public void Say(string s) { if (Celebrate(s)) return; msg = s; msgUntil = Time.time + 3; }

    void Update() {
        ShowBackpack();
        Stars();
        GadgetVisuals();
        var g = Game.I;
        if (!g || !IsSpawned) return;
        if (IsServer) ServerTick(g);
        Posse();
        TongueVisual();
        LooseVisual();
        GumVisual();
        MovesVisual();
        CarryBeam();
        BumpTick();
        if (IsBot) { if (IsServer) BotUpdate(g); return; }
        if (!IsOwner) return;
        VisionVisual(); SinkUpdate();
        GoalArt();
        if (AmbushUpdate(g)) return;
        ReadInput();
        ResultCursor();
        if (paused) { PausedIdle(); return; }
        if (wasRunning && !intro) TutorialTick(); // before the tug and struggle returns, so lessons see them
        if (struggle.Value || InTongueFight) { SetBag(false); EndWallWalk(Vector3.zero, true); }
        if (struggle.Value) { StruggleUpdate(); return; }
        EndStruggleView();
        if (InSnatch) { EndTongueView(); SnatchUpdate(); return; }
        if (InTongueFight) { TongueUpdate(); return; }
        EndTongueView();
        LaptopUpdate();
        BagUpdate();
        if (IsServer && !g.running.Value && startPressed) g.StartMatch();
        if (g.running.Value && !wasRunning) { StartCoroutine(Cinematic()); Say(IsPostman ? "Fetch a package at the Post Office!" : "Stone a postman, then tongue their package!"); }
        wasRunning = g.running.Value;
        ShowHands();
        if (intro) return;
        Move(); Portals(g); UpdateMap();
        if (pending) { Teleport(pending.position); portalLock = Time.time + 3; pending = null; WarpFx(); }
        if (!g.running.Value) return;
        if (grabPressed && !ClawUse()) { if (IsPostman) LungeServerRpc(aimDir); else TongueServerRpc(aimDir); }
        if (!IsPostman && passPressed && carrying.Value) PassServerRpc(aimDir); // only frogs throw
        if (IsPostman && flapPressed) FlapServerRpc();
        if (IsPostman && snatchPressed) SnatchServerRpc(aimDir);
        if (usePressed) {
            if (!IsPostman && Time.time >= stoneReady) {
                stoneReady = Time.time + 3.5f;
                // the stone leaves when the band is let go, aimed where you look at that moment
                if (!slingshot.Fire(at => { muzzle = at; StoneServerRpc(aimFrom, aimDir); })) { muzzle = null; StoneServerRpc(aimFrom, aimDir); }
            }
        }
    }
    void ShowHands() {
        ShowParcel();
        sling.SetActive(!IsPostman && Held == Item.None && !carrying.Value && !laptopOut && !GadgetInHand);
        if (!Visual.Ready) return;
    }
    void Move() {
        if (WallWalk()) return;
        Look(); SettleCamera();
        var forward = transform.forward;
        var dir = Vector3.ClampMagnitude(Vector3.Cross(Vector3.up, forward) * stick.x + forward * stick.y, 1);
        float v = speed;
        if (Time.time < boostUntil || fastUntil.Value > Game.I.Now) v *= 1.5f;
        if (Dizzy) v *= .4f;
        if (stickyUntil.Value > Game.I.Now) v *= .35f;
        v *= ParcelSpeed;
        if (cc.isGrounded && vy < 0) vy = -2;
        if (jumpPressed && cc.isGrounded && stickyUntil.Value <= Game.I.Now) vy = jump; // no jumping while stuck in gum
        vy -= gravity * Time.deltaTime;
        if (Time.time < ladderUntil && stick.y > .2f) vy = 4; // walk into a ladder to climb it
        if (laptopOut) v *= .35f;
        LungeSteer(ref dir, ref v);
        cc.Move((dir * v + Vector3.up * vy) * Time.deltaTime + Arena.Correction(transform.position));
        if (transform.position.y < -70 && transform.position.y > TheSink.Y + 60) Teleport(Spawn); // fell out of the city
    }
    void Portals(Game g) {
        if (Time.time < portalLock) return;
        var flat = transform.position - g.portalPos.Value; float height = Mathf.Abs(flat.y - 1); flat.y = 0;
        if (g.portalOn.Value && flat.magnitude < 1.4f && height < 2) GoAway();
        else if (Zones.Exit(transform.position) is string exit && Vector3.Distance(transform.position, Game.Mark(exit)) < 2.5f) Go("ExitReturn", "Back in the city!");
    }
    void GoAway() { var mark = Zones.Random(out var say); Go(mark, say); } // The Sink or downtown
    void Go(string mark, string say) { Teleport(Game.Mark(mark)); portalLock = Time.time + 3; WarpFx(); Say(say); }

    // ---------- server ----------
    [ClientRpc] void TellClientRpc(string s) { if (IsLocal) Say(s); }
    [ServerRpc] void StoneServerRpc(Vector3 from, Vector3 dir) {
        var g = Game.I;
        if (IsPostman || !g.running.Value) return;
        dir.Normalize(); Player hit = null; float best = 14; // degrees of aim assist
        foreach (var p in FindObjectsOfType<Player>()) {
            var to = p.transform.position + Vector3.up * .4f - from; float angle = Vector3.Angle(dir, to);
            if (!p.IsPostman || p.Shielded || p.InTongueFight || to.magnitude > 24 || angle >= best) continue;
            if (Physics.Linecast(from, p.transform.position + Vector3.up * .4f, out var wall, ~(1 << 2), QueryTriggerInteraction.Ignore) && !wall.collider.GetComponentInParent<Player>()) continue;
            hit = p; best = angle;
        }
        if (!hit) { StoneClientRpc(from, from + dir * 24, 0); return; }
        float flight = Mathf.Clamp(Vector3.Distance(from, hit.transform.position) / StoneSpeed, StoneMinFlight, StoneMaxFlight);
        StoneClientRpc(from, hit.transform.position + Vector3.up * .8f, flight);
        hit.StoneComingClientRpc(flight);
        StartCoroutine(StoneLands(hit, flight));
    }
    [ClientRpc] void StoneClientRpc(Vector3 a, Vector3 b, float seconds) {
        if (IsLocal && !IsPostman) { Fx.Stone(muzzle ?? a, b, seconds); muzzle = null; return; }
        if (!remoteSling && GetComponentInChildren<HandAnim>())
            remoteSling = Slingshot.Create(new GameObject("RemoteSlingshot"), transform, transform, false);
        if (remoteSling) { remoteSling.transform.SetParent(transform, false); remoteSling.PlayRemote(); }
        Fx.Stone(a, b, seconds);
    }
    System.Collections.IEnumerator Cinematic() {
        intro = true;
        var look = new GameObject("IntroCam").AddComponent<Camera>(); look.depth = 10;
        var frogs = GetComponent<FrogVisual>();
        Vector3 po = Game.Mark("PostOffice"), ga = Game.Mark("Garage");
        po.y = ga.y = 0;
        var cast = new[] {
            frogs.Prop(po + new Vector3(-2, 0, 0), 90, true), frogs.Prop(ga + new Vector3(3, 0, 2), -90),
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
