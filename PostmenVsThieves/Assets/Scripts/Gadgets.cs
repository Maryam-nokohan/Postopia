using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
// Gadgets: won from claw machines, then used with the left mouse button.
public partial class Player {
    public const int StartCredits = 30;
    const float OpenTime = 2, HackTime = 4;
    // ---------- balance ----------
    const int LaptopStreak = 3, PhoneUnlock = 3;            // deliveries in a row / by the whole team
    const float LaptopCooldown = 60, PhoneCooldown = 75;    // seconds
    int plays; float laptopTime, laptopReady; Transform laptop, lid; bool laptopOut;
    public NetworkVariable<int> credits = new(StartCredits);
    public NetworkVariable<bool> shoes = new();
    public NetworkVariable<double> trackUntil = new();
    double payAt; bool usingItem, onWall; float examine; GameObject shield;
    static int nextFake;
    static readonly Dictionary<int, Vector3> fakes = new();          // server
    static readonly Dictionary<int, GameObject> fakeProps = new();   // every player

    bool Jammed => IsPostman && Game.I && Game.I.jamUntil.Value > Game.I.Now;
    bool TraceReady => streak.Value >= LaptopStreak && Time.time >= laptopReady;
    static bool PhoneReady => Game.I.deliveries.Value >= PhoneUnlock && Game.I.Now >= Game.I.phoneReady.Value;
    bool Tracking => IsPostman && Game.I && trackUntil.Value > Game.I.Now;
    public bool Shielded => Game.I && shieldUntil.Value > Game.I.Now;

    static GameObject Model(string id, Transform parent, Vector3 pos, float scale) {
        var prefab = Resources.Load<GameObject>("Gadgets/" + id);
        if (!prefab) return Fx.Block(PrimitiveType.Cube, parent, pos, Vector3.one * .1f * scale, Color.white, null);
        var o = Instantiate(prefab, parent, false);
        o.transform.localPosition = pos; o.transform.localScale *= scale; o.transform.localRotation = Quaternion.Euler(0, 180, 0);
        Pv.Swap(o, id); // same cans and bags as in the package
        return o;
    }

    // ---------- gadget machines ----------
    bool MyMachine(ClawStation s) => s && s.thieves != IsPostman;
    bool ClawUse() {
        var s = ClawStation.Nearest(transform.position);
        if (!MyMachine(s)) return false;
        foreach (var p in FindObjectsOfType<Player>()) // stealing comes first
            if (p.IsPostman != IsPostman && p.carrying.Value && Vector3.Distance(p.transform.position, transform.position) < 3.5f) return false;
        int i = System.Array.IndexOf(ClawStation.All, s);
        if (s.Ready && s.buyer == NetworkObjectId) TakeClawServerRpc(i);
        else PlayClawServerRpc(i);
        return true;
    }
    [ServerRpc] void PlayClawServerRpc(int i) {
        var g = Game.I; var all = ClawStation.All;
        if (!g.running.Value || i < 0 || i >= all.Length || !MyMachine(all[i]) || !all[i].InReach(transform.position)) return;
        var s = all[i];
        if (g.Now < s.busyUntil) { TellClientRpc("This machine is in use."); return; }
        if (item.Value != 0 || usingItem) { TellClientRpc("Use your gadget first."); return; }
        if (credits.Value < s.Price) { TellClientRpc($"You need {s.Price} credits."); return; }
        var pool = IsPostman ? new List<Item> { Item.BubbleGum, Item.EnergyDrink }
                             : new List<Item> { Item.Chips, Item.StickyGum, Item.FakeMare, Item.Phone };
        if (!IsPostman && !PhoneReady) pool.Remove(Item.Phone);
        var won = pool[Random.Range(0, pool.Count)];
        // shoes: a coin flip on your first try, certain on your second
        if (!shoes.Value && (plays > 0 || Random.value < .5f)) won = Item.Shoes;
        plays++;
        s.prize = won; s.buyer = NetworkObjectId; s.busyUntil = g.Now + 25;
        credits.Value -= s.Price;
        PlayClawClientRpc(i, won, NetworkObjectId);
    }
    [ClientRpc] void PlayClawClientRpc(int i, Item won, ulong who) => ClawStation.All[i].Play(won, who);
    [ServerRpc] void TakeClawServerRpc(int i) {
        var all = ClawStation.All;
        if (i < 0 || i >= all.Length) return;
        var s = all[i];
        if (s.buyer != NetworkObjectId || s.prize == Item.None || !s.InReach(transform.position)) return;
        if (s.prize == Item.Shoes) shoes.Value = true;
        else if (item.Value == 0) item.Value = (int)s.prize;
        else { TellClientRpc("Your hand is full."); return; }
        TellClientRpc($"You got {Brands.Name(s.prize)}: {Brands.Hint(s.prize)}");
        s.prize = Item.None; s.busyUntil = 0;
        TakenClientRpc(i);
    }
    [ClientRpc] void TakenClientRpc(int i) => ClawStation.All[i].Taken();

    // ---------- the postman's laptop: hold Q ----------
    void LaptopUpdate() {
        bool hold = IsPostman && Game.I.running.Value && !intro && (Jammed || TraceReady) && Input.GetKey(KeyCode.Q);
        laptopTime = hold ? laptopTime + Time.deltaTime : 0;
        laptopOut = hold;
        if (!laptop) {
            var prefab = Resources.Load<GameObject>("Gadgets/LaptopHinged");
            if (!prefab || !IsPostman) return;
            laptop = Instantiate(prefab, cam.transform, false).transform;
            laptop.localPosition = new Vector3(0, -.2f, .52f); laptop.localRotation = Quaternion.Euler(-8, 0, 0);
            lid = laptop.Find("Hinge");
        }
        laptop.gameObject.SetActive(hold);
        lid.localRotation = Quaternion.Euler(110 * Mathf.SmoothStep(0, 1, laptopTime / OpenTime), 0, 0);
        if (hold) usePressed = false; // both hands are busy
        if (laptopTime >= OpenTime + HackTime) {
            laptopTime = 0; if (!Jammed) laptopReady = Time.time + LaptopCooldown;
            HackDoneServerRpc();
        }
    }
    [ServerRpc] void HackDoneServerRpc() {
        var g = Game.I;
        if (!IsPostman || !g.running.Value) return;
        if (g.jamUntil.Value > g.Now) { g.jamUntil.Value = 0; TellClientRpc("UN-HACKED! Signal restored."); return; }
        if (streak.Value < LaptopStreak) return;
        trackUntil.Value = g.Now + 8;
        TellClientRpc("Trace complete: thieves are on your map.");
    }
    void LaptopHud(float mid, float H) {
        if (!IsPostman) return;
        if (laptopOut) {
            bool opening = laptopTime < OpenTime;
            float k = opening ? laptopTime / OpenTime : (laptopTime - OpenTime) / HackTime;
            var r = new Rect(mid - 220, H / 2 - 150, 440, 56);
            Card(r, opening ? "Opening laptop..." : Jammed ? "Un-hacking..." : "Tracing thieves...", Color.cyan, 22);
            Fill(new Rect(r.x, r.yMax + 4, r.width * Mathf.Clamp01(k), 10), Color.cyan);
        } else
            Card(new Rect(18, H - 230, 250, 60), Jammed ? "HOLD Q: un-hack" : streak.Value < LaptopStreak ? $"Trace locked: streak {streak.Value}/{LaptopStreak}"
                : Time.time < laptopReady ? $"Laptop recharging {laptopReady - Time.time:0}" : "HOLD Q: trace thieves", Color.cyan, 18);
    }

    // ---------- using a gadget ----------
    // seconds until the effect happens, timed to the hand animations
    static float UseTime(Item i) => i == Item.Chips ? 1.4f : i == Item.StickyGum ? 2.9f : i == Item.FakeMare ? 1.6f
        : i == Item.Phone ? 1.5f : i == Item.BubbleGum ? 2 : i == Item.EnergyDrink ? 1.5f : .9f;
    bool HasGadgetArms => cam && cam.GetComponentInChildren<FrogGadgets>();
    [ServerRpc] void UseItemServerRpc(Vector3 aim) {
        var used = Held;
        if (used == Item.None || usingItem || !Game.I.running.Value) return;
        if (used == Item.Phone) {
            if (!PhoneReady) { TellClientRpc(Game.I.deliveries.Value < PhoneUnlock ? $"Phone locked until the postmen make {PhoneUnlock} deliveries." : "The network is still recharging."); return; }
            Game.I.phoneReady.Value = Game.I.Now + PhoneCooldown; // shared by all thieves
        }
        item.Value = 0;
        StartCoroutine(Use(used, Vector3.ProjectOnPlane(aim, Vector3.up).normalized));
    }
    IEnumerator Use(Item used, Vector3 aim) {
        usingItem = true;
        UseClientRpc(used);
        yield return new WaitForSeconds(UseTime(used));
        usingItem = false;
        var g = Game.I;
        if (!g || !g.running.Value) yield break;
        if (used == Item.Chips) { SmokeClientRpc(transform.position); StunCowboys(transform.position, aim); }
        else if (used == Item.StickyGum) DropGum(transform.position - aim * 1.5f);
        else if (used == Item.FakeMare) {
            var at = Ground(transform.position + aim * 1.5f);
            fakes[++nextFake] = at; FakeClientRpc(nextFake, at, true);
        } else if (used == Item.Phone) g.jamUntil.Value = g.Now + 20;
        else if (used == Item.BubbleGum) shieldUntil.Value = g.Now + 8;
        else if (used == Item.EnergyDrink) fastUntil.Value = g.Now + 8;
    }
    [ClientRpc] void SmokeClientRpc(Vector3 p) {
        Fx.Smoke(p);
        for (int i = 0; i < 4; i++) Fx.Smoke(p + Quaternion.Euler(0, i * 90, 0) * Vector3.forward * 2.5f);
    }
    [ClientRpc] void UseClientRpc(Item used) {
        if (used == Item.BubbleGum) StartCoroutine(BlowBubble());
        if (!IsLocal) return;
        if (HasGadgetArms && FrogGadgets.Has(used)) cam.GetComponentInChildren<FrogGadgets>().Use(used);
        else StartCoroutine(Visual.Stork ? StorkHandAnimation(used) : HandAnimation(used));
    }
    // same timing as HandAnimation, but the item stays in the stork's right hand
    IEnumerator StorkHandAnimation(Item used) {
        bool gum = used == Item.StickyGum || used == Item.BubbleGum;
        var stork = Visual.Stork; var prop = Model(used.ToString(), cam.transform, Vector3.zero, 1);
        var grip = stork.HoldItem(prop); usingHand = true;
        if (gum) Say("Chewing...");
        float time = UseTime(used);
        for (float t = 0; t < time && prop; t += Time.deltaTime) {
            float k = Mathf.SmoothStep(0, 1, t / time * 2.5f) * Mathf.SmoothStep(0, 1, (time - t) * 5);
            stork.raise = k;
            float tilt = used == Item.EnergyDrink ? -70 * k : used == Item.Chips ? Mathf.Sin(t * 30) * 12 : 0;
            grip.turn = StorkAnim.Upright * Quaternion.Euler(tilt, 180, 0);
            if (gum && t > .7f) prop.SetActive(false); // it is in your mouth now
            yield return null;
        }
        stork.raise = 0; usingHand = false;
        if (prop) Destroy(prop);
    }
    IEnumerator HandAnimation(Item used) {
        bool gum = used == Item.StickyGum || used == Item.BubbleGum;
        var prop = Model(used.ToString(), cam.transform, new Vector3(-.2f, -.25f, .5f), 1);
        if (gum) Say("Chewing...");
        float time = UseTime(used);
        for (float t = 0; t < time && prop; t += Time.deltaTime) {
            float k = Mathf.SmoothStep(0, 1, t / time * 2.5f);
            var to = gum || used == Item.EnergyDrink ? new Vector3(0, -.13f, .3f) : new Vector3(0, -.16f, .48f);
            prop.transform.localPosition = Vector3.Lerp(new Vector3(-.2f, -.25f, .5f), to, k);
            float tilt = used == Item.EnergyDrink ? -70 * k  : used == Item.Chips ? Mathf.Sin(t * 30) * 12 : 0;
            prop.transform.localRotation = Quaternion.Euler(tilt, 180, 0);
            if (gum && t > .7f) prop.SetActive(false); // it is in your mouth now
            yield return null;
        }
        if (prop) Destroy(prop);
    }
    IEnumerator BlowBubble() {
        var bubble = Ball("Bubble", new Color(1, .45f, .75f, .6f));
        yield return new WaitForSeconds(.8f);
        for (float t = 0; t < 1.2f; t += Time.deltaTime) {
            float size = Mathf.Lerp(.05f, .45f, t / 1.2f);
            bubble.transform.localPosition = new Vector3(0, .55f, .35f + size / 2);
            bubble.transform.localScale = Vector3.one * size;
            yield return null;
        }
        Destroy(bubble);
    }
    GameObject Ball(string n, Color c) {
        var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = n;
        var col = o.GetComponent<Collider>(); col.enabled = false; Destroy(col);
        o.transform.SetParent(transform, false); o.transform.localScale = Vector3.zero;
        o.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = c };
        return o;
    }

    // ---------- every frame ----------
    void GadgetVisuals() {
        if (Shielded && !shield) { shield = Ball("Shield", new Color(1, .55f, .85f, .2f)); }
        if (!shield) return;
        if (!Shielded) { Destroy(shield); return; }
        shield.transform.localScale = Vector3.one * (3 + Mathf.Sin(Time.time * 4) * .08f);
    }
    void GadgetServerTick(Game g) {
        if (!g.running.Value) {
            credits.Value = StartCredits; shoes.Value = false; usingItem = false; plays = 0;
            shieldUntil.Value = trackUntil.Value = 0; payAt = 0;
            foreach (var id in new List<int>(fakes.Keys)) { fakes.Remove(id); FakeClientRpc(id, default, false); }
            return;
        }
        if (payAt == 0) payAt = g.Now + 30;
        if (g.Now > payAt) { payAt += 30; credits.Value += 10; }
        if (!IsPostman) return;
        foreach (var f in new List<KeyValuePair<int, Vector3>>(fakes))
            if (Vector3.Distance(Ground(transform.position), f.Value) < 1) {
                fakes.Remove(f.Key); FakeClientRpc(f.Key, default, false);
                dizzyUntil.Value = g.Now + 4; TellClientRpc("That was a FAKE Mare! You feel dizzy.");
            }
    }
    [ClientRpc] void FakeClientRpc(int id, Vector3 at, bool add) {
        if (fakeProps.TryGetValue(id, out var old) && old) Destroy(old);
        fakeProps.Remove(id);
        if (add) fakeProps[id] = Model("FakeMare", null, at, 1.6f);
    }
    int LookedAtBottle() {
        foreach (var f in fakeProps) {
            if (!f.Value) continue;
            var to = f.Value.transform.position + Vector3.up * .2f - cam.transform.position;
            if (to.magnitude < 5 && Vector3.Angle(cam.transform.forward, to) < 12) return f.Key;
        }
        return 0;
    }
    void GadgetUpdate() {
        LaptopUpdate();
        int id = IsPostman ? LookedAtBottle() : 0;
        examine = id != 0 && Input.GetKey(KeyCode.F) ? examine + Time.deltaTime : 0;
        if (examine > 1.5f) { examine = 0; ExamineServerRpc(id); }
    }
    [ServerRpc] void ExamineServerRpc(int id) {
        if (!fakes.Remove(id)) return;
        FakeClientRpc(id, default, false);
        TellClientRpc("Good eye! It was a fake.");
    }
    void GadgetHud(float mid, float H) {
        Card(new Rect(18, H - 160, 250, 60), $"CREDITS  {credits.Value}", Color.yellow, 24);
        if (Jammed) Card(new Rect(18, 18, 430, 74), "SIGNAL JAMMED\nhold Q to un-hack", Color.red, 24);
        if (Tracking) Card(new Rect(mid - 180, 244, 360, 44), "TRACKING THIEVES", Color.cyan, 20);
        string prompt = null;
        var s = ClawStation.Nearest(transform.position);
        if (MyMachine(s)) prompt = s.Busy ? "Wait..." : s.Ready && s.buyer == NetworkObjectId ? "E: take your gadget" : $"E: {(s.thieves ? "buy a gadget" : "play the claw")} ({s.Price} credits)";
        LaptopHud(mid, H);
        if (!IsPostman) {
            var game = Game.I; double wait = game.phoneReady.Value - game.Now;
            Card(new Rect(18, H - 230, 250, 60), game.deliveries.Value < PhoneUnlock ? $"Phone locked: {game.deliveries.Value}/{PhoneUnlock}"
                : wait > 0 ? $"Phone network {wait:0} s" : "Phone in the shop!", Brands.Tint(Item.Phone), 18);
        }
        if (IsPostman && LookedAtBottle() != 0) prompt = examine > 0 ? $"Inspecting... {examine / 1.5f * 100:0}%" : "Hold F: inspect the bottle";
        if (prompt != null) Card(new Rect(mid - 230, H / 2 + 40, 460, 48), prompt, Color.white, 22);
        if (shoes.Value) Card(new Rect(mid + 225, H - 90, 320, 60), "MAGNETIC SHOES\nwalk into a wall to climb", Brands.Tint(Item.Shoes), 17);
    }
    // magnetic shoes: keep walking into a wall to go up it
    void Climb() {
        bool wall = shoes.Value && stick.y > .2f
            && Physics.Raycast(transform.position + Vector3.down * .6f, transform.forward, out var hit, 1, ~(1 << 2), QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) < .3f && hit.collider.name != "Edge" && !hit.collider.GetComponentInParent<Player>();
        if (wall) vy = 4.5f;
        else if (onWall && stick.y > .2f) vy = 5; // hop over the top
        onWall = wall;
    }
}
