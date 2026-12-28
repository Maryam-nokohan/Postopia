using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
// What you see and feel: speed, hacking, shield, gum, deliveries, gestures, the held box and the looping edge.
public partial class Player {
    public NetworkVariable<bool> hacked = new(); // your own map is crashed until you use your laptop
    HandAnim hands; LineRenderer[] speedTrail; static Texture2D vignette;
    float flashUntilFx, bigUntil, hackedAt = -9, trailAt, botHack; Color flashColour; string big = "";
    bool wasJammed, wasFast, hadBox; Transform[] beacons;
    readonly GameObject[] held = new GameObject[3], shown = new GameObject[3];

    HandAnim Hands => hands ? hands : hands = GetComponentInChildren<HandAnim>();
    bool Fast => Game.I && (fastUntil.Value > Game.I.Now || (IsLocal && Time.time < boostUntil));
    void Gesture(Act a) => GestureClientRpc(a); // server only
    [ClientRpc] void GestureClientRpc(Act a) { if (Hands) Hands.Play(a); }
    void Flash(Color c, string words = "") { flashColour = c; flashUntilFx = Time.time + .5f; if (words != "") { big = words; bigUntil = Time.time + 1.8f; } }

    [ClientRpc] public void CheerClientRpc(int points) {
        var at = transform.position + Vector3.up * 1.2f + transform.forward * (IsLocal ? 2.5f : 0);
        foreach (var c in new[] { new Color(1, .85f, .2f), new Color(.5f, 1, .2f), new Color(1, .35f, .65f), new Color(.2f, .8f, 1) }) Fx.Burst(at, c, 30);
        Fx.Ring(transform.position + Vector3.down * .8f, new Color(.5f, 1, .2f), 6, .6f);
        if (Hands) Hands.Play(Act.Cheer);
        if (IsLocal) Flash(new Color(.4f, 1, .3f), $"DELIVERED!  +{points}");
    }

    // ---------- the box in your hands, and in other players' hands ----------
    void HideParcel() { foreach (var p in held) if (p) p.SetActive(false); }
    void ShowParcel() {
        bool has = carrying.Value && !laptopOut;
        for (int i = 0; i < 3; i++) {
            bool on = has && parcel.Value == i;
            if (on && !held[i]) {
                held[i] = Pv.Package(hand, new Vector3(-.24f, -.04f, 0), .3f, i);
                held[i].transform.localRotation = Quaternion.Euler(-14, 0, 0) * Quaternion.Euler(0, 180, 0);
                held[i].SetActive(false);
            }
            if (!held[i]) continue;
            if (on && !held[i].activeSelf) {
                held[i].SetActive(true); held[i].GetComponent<PackageAnim>().Reveal();
                if (!hadBox) { // a new box, not one coming back from behind the laptop
                    if (Hands) Hands.Play(Act.Pickup);
                    Flash(new Color(1, .85f, .3f));
                }
            } else if (!on) held[i].SetActive(false);
        }
        hadBox = carrying.Value;
    }
    void ShowBackpack() {
        if (box) box.SetActive(false);
        if (!safeRing) {
            safeRing = Fx.Circle(transform, 1, .08f, new Color(.25f, .9f, .5f)).gameObject;
            safeRing.transform.localPosition = Vector3.down * .9f;
        }
        for (int i = 0; i < 3; i++) {
            bool on = IsSpawned && carrying.Value && !IsLocal && parcel.Value == i;
            if (on && !shown[i]) shown[i] = Pv.Package(transform, new Vector3(0, -.05f, .55f), .62f, i);
            if (shown[i]) shown[i].SetActive(on);
        }
        safeRing.SetActive(Safe && !IsLocal); // green ring: can't be stoned, tongued or pecked
    }
    IEnumerator Toss(Vector3 a, Vector3 b, int what) {
        yield return new WaitForSeconds(.3f); // wind up first
        b = Globe.Near(a, b);
        var o = Pv.Package(null, a, .6f, what);
        o.GetComponent<PackageAnim>().open = false;
        var f = o.AddComponent<Flight>(); f.from = a; f.to = b;
        o.AddComponent<Spin>();
        var trail = o.AddComponent<TrailRenderer>();
        trail.material = new Material(Shader.Find("Sprites/Default")); trail.time = .25f; trail.startWidth = .35f; trail.endWidth = 0;
        trail.startColor = new Color(1, .85f, .3f, .8f); trail.endColor = new Color(1, .4f, .6f, 0);
    }
    [ClientRpc] void TongueMissClientRpc(Vector3 dir) => StartCoroutine(TongueMiss(dir.normalized));
    IEnumerator TongueMiss(Vector3 dir) {
        var line = new GameObject("TongueMiss").AddComponent<LineRenderer>();
        line.sharedMaterial = new Material(Shader.Find("Sprites/Default")); line.positionCount = 12; line.numCapVertices = 6;
        line.startWidth = IsLocal ? .05f : .1f; line.endWidth = line.startWidth * 2;
        line.startColor = new Color(.85f, .2f, .4f); line.endColor = new Color(1, .45f, .6f);
        for (float t = 0; t < .35f; t += Time.deltaTime) {
            var a = IsLocal && cam ? cam.transform.TransformPoint(0, -.22f, .35f) : transform.position + Vector3.up * .55f;
            float reach = Mathf.Sin(t / .35f * Mathf.PI) * 6;
            for (int i = 0; i < 12; i++) line.SetPosition(i, a + dir * reach * i / 11 + Vector3.up * Mathf.Sin(i * .8f + Time.time * 30) * .05f);
            yield return null;
        }
        Destroy(line.gameObject);
    }

    // ---------- the loop: walk off one side, arrive on the other ----------
    void CrossEdge() {
        var p = transform.position; var there = Globe.Wrap(p);
        if ((there - p).sqrMagnitude < 1) return;
        var side = Mathf.Abs(there.x - p.x) > 1 ? Vector3.forward : Vector3.right;
        foreach (float shift in new[] { 0f, 1.5f, -1.5f, 3, -3, 5, -5, 7, -7 }) {
            var to = there + side * shift;
            if (Physics.CheckCapsule(to + Vector3.down * .4f, to + Vector3.up * .6f, .4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            cc.enabled = false;
            if (TryGetComponent<NetworkTransform>(out var net)) net.Teleport(to, transform.rotation, transform.localScale);
            transform.position = to; cc.enabled = true;
            return;
        }
        // something solid is on the other side: stay on this one
        p.x = Mathf.Clamp(p.x, Globe.MinX + .05f, Globe.MaxX - .05f); p.z = Mathf.Clamp(p.z, Globe.MinZ + .05f, Globe.MaxZ - .05f);
        cc.enabled = false; transform.position = p; cc.enabled = true;
    }

    // ---------- every frame ----------
    void LateUpdate() {
        var g = Game.I;
        if (!g || !IsSpawned) return;
        if (IsLocal || (IsBot && IsServer)) CrossEdge(); // walk off one side, arrive on the other
        if (Hands) {
            if (struggle.Value) Hands.Loop(Act.Tug);
            else if (licking.Value >= 0) Hands.Loop(Act.Reel);
            else if ((IsLocal && laptopOut) || botHack > 0) Hands.Loop(Act.Type);
            else if (carrying.Value) Hands.Loop(Act.Hold);
        }
        if (!IsLocal) {
            if (Fast && Time.time > trailAt) { trailAt = Time.time + .08f; Fx.Burst(transform.position + Vector3.down * .5f, new Color(.2f, .6f, 1, .8f), 3); }
            return;
        }
        if (!cam) return;
        bool fast = Fast;
        if (fast && !wasFast) Flash(new Color(.2f, .6f, 1), "SPEED BOOST!");
        wasFast = fast;
        float fov = fast ? 80 + Mathf.Sin(Time.time * 18) : Lunging ? 74 : 60;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1 - Mathf.Exp(-7 * Time.deltaTime));
        if (Dizzy) cam.transform.localEulerAngles = new Vector3(pitch, 0, Mathf.Sin(Time.time * 3) * 5);

        bool jam = Jammed;
        if (jam && !wasJammed) hackedAt = Time.time;
        if (!jam && wasJammed) Flash(new Color(.2f, 1, .8f), "SIGNAL RESTORED");
        if (jam != wasJammed) ShowBeacons(!jam);
        wasJammed = jam;
        if (glitch) {
            float burst = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 2.3f, .5f) * 3 - 1.6f);
            glitch.glitch = !jam ? 0 : Time.time - hackedAt < 1.2f ? 1 : laptopOut ? Mathf.Lerp(.55f, .05f, laptopTime / (OpenTime + HackTime)) : .2f + .7f * burst;
        }
        if (Application.isEditor && IsServer) TestKeys(g);
    }
    // editor only: F6 speed, F7 hack the postmen, F8 give yourself a box
    void TestKeys(Game g) {
        if (Input.GetKeyDown(KeyCode.F6)) fastUntil.Value = g.Now + 8;
        if (Input.GetKeyDown(KeyCode.F7)) foreach (var p in FindObjectsOfType<Player>()) if (p.IsPostman) p.hacked.Value = true;
        if (Input.GetKeyDown(KeyCode.F8)) TakePackage((parcel.Value + 1) % 3, false);
    }
    void ShowBeacons(bool on) {
        if (beacons == null) {
            beacons = new Transform[8];
            for (int i = 0; i < 8; i++) { var m = GameObject.Find("Delivery_" + i); if (m) beacons[i] = m.transform.Find("Beacon"); }
        }
        foreach (var b in beacons) if (b) b.gameObject.SetActive(on);
    }

    // ---------- on screen ----------
    static Texture2D Vignette {
        get {
            if (vignette) return vignette;
            vignette = new Texture2D(128, 128) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) {
                float d = new Vector2(x / 63.5f - 1, y / 63.5f - 1).magnitude;
                vignette.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (d - .55f) / .75f)));
            }
            vignette.Apply();
            return vignette;
        }
    }
    static void Edge(float W, float H, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(0, 0, W, H), Vignette); GUI.color = old; }
    void FxHud(float W, float H) {
        var g = Game.I; float s = Screen.height / 1080f, mid = W / 2;
        if (Fast && g.running.Value) {
            Edge(W, H, new Color(.15f, .5f, 1, .8f));
            var keep = GUI.matrix;
            for (int i = 0; i < 44; i++) {
                float k = Mathf.Repeat(Time.time * 2.6f + i * .618f, 1);
                GUIUtility.RotateAroundPivot(i * 360f / 44 + (i % 3) * 3, new Vector2(mid, H / 2) * s);
                Fill(new Rect(mid + 330 + k * 620, H / 2, 70 + k * 190, 2 + i % 3), new Color(.8f, .93f, 1, .55f * (1 - k * .4f)));
                GUI.matrix = keep;
            }
            float left = (float)System.Math.Max(0, fastUntil.Value - g.Now);
            if (left > 0) {
                Card(new Rect(mid - 170, H - 250, 340, 42), $"\u00bb\u00bb SPEED x1.5   {left:0.0} s", new Color(.2f, .7f, 1), 24);
                Fill(new Rect(mid - 170, H - 206, 340 * Mathf.Clamp01(left / 8), 8), new Color(.3f, .8f, 1));
            }
        }
        if (Shielded) Edge(W, H, new Color(1, .45f, .8f, .6f));
        if (stickyUntil.Value > g.Now) {
            Edge(W, H, new Color(.3f, .9f, .4f, .85f));
            for (int i = 0; i < 14; i++) Box(new Rect(Mathf.Repeat(i * 397, W), H - 60 - Mathf.Repeat(i * 71, 130), 60 + i % 4 * 25, 40 + i % 3 * 20), new Color(.3f, .9f, .5f, .55f), 40);
            Words(new Rect(mid - 200, H / 2 + 170, 400, 50), "STUCK IN GUM!", 36, new Color(.5f, 1, .6f));
        }
        if (Jammed) HackHud(W, H);
        if (Time.time < flashUntilFx) { var c = flashColour; c.a = (flashUntilFx - Time.time) * 1.6f; Edge(W, H, c); }
        if (Time.time < bigUntil) {
            float pop = 1 + Mathf.Clamp01((bigUntil - Time.time - 1.55f) * 4) * .5f;
            Words(new Rect(mid - 500, H / 2 - 260, 1000, 100), big, (int)(56 * pop), flashColour);
        }
    }
    static string Scramble(int n) {
        const string set = "#$%&?!<>/\\01XZ";
        var c = new char[n];
        int seed = (int)(Time.time * 12);
        for (int i = 0; i < n; i++) c[i] = set[Mathf.Abs(seed * 31 + i * 17 + i * seed) % set.Length];
        return new string(c);
    }
    void HackHud(float W, float H) {
        float mid = W / 2;
        // where the minimap was
        var map = new Rect(W - 250, 16, 232, 232);
        Fill(map, new Color(.02f, 0, .05f, .96f));
        int tick = (int)(Time.time * 14);
        for (int i = 0; i < 22; i++) {
            int n = Mathf.Abs(tick * 73 + i * 151);
            Fill(new Rect(map.x + n % 180, map.y + (n / 7) % 224, 12 + n % 52, 3 + n % 7), i % 2 == 0 ? new Color(1, .1f, .4f, .8f) : new Color(.1f, 1, .9f, .6f));
        }
        Card(new Rect(map.x + 12, map.y + 80, 208, 72), "MAP CRASHED\nNO SIGNAL", Color.red, 22);
        Card(new Rect(18, 18, 430, 74), $"DESTINATION: {Scramble(9)}\n{Scramble(3)} m", Color.red, 22);
        if (Time.time - hackedAt < 2.2f) {
            Fill(new Rect(0, H / 2 - 210, W, 110), new Color(.6f, 0, .1f, .75f));
            Words(new Rect(mid - 600, H / 2 - 210, 1200, 110), "SYSTEM HACKED", 76, Time.time % .2f < .1f ? Color.white : new Color(1, .8f, .2f));
        } else if (!laptopOut) Words(new Rect(mid - 450, H / 2 - 230, 900, 60), "HOLD Q TO UN-HACK", 38, new Color(1, .35f, .4f));
        if (!laptopOut) return;
        var term = new Rect(30, 260, 380, 330);
        Fill(term, new Color(0, .05f, .02f, .9f));
        float done = Mathf.Clamp01(laptopTime / (OpenTime + HackTime));
        string[] words = { "trace --thief.phone", "bypass firewall", "decrypt map.tiles", "reboot gps", "kill jammer.exe", "patch postnet", "ping office" };
        for (int i = 0; i < 9; i++) {
            int n = (int)(Time.time * 6) + i;
            Words(new Rect(term.x + 10, term.y + 8 + i * 30, 360, 28), $"> {words[n % words.Length]}  0x{n * 2654435761u % 65536:X4}", 18, new Color(.3f, 1, .5f));
        }
        Words(new Rect(term.x, term.yMax - 40, term.width, 32), $"UN-HACK {done * 100:0}%", 24, Color.white);
    }
}
