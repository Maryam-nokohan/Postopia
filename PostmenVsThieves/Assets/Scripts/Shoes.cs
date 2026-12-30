using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Magnetic shoes: one pair works for 40 seconds, then it wears out. Run along walls with your body sideways.
public partial class Player {
    public NetworkVariable<double> shoesUntil = new();
    const float ShoeTime = 40, WallEye = .9f, WallReach = 1.3f, LeapOut = 10, LeapUp = 7;
    bool onWall; float ran, attachAfter, camEase = 1; // ran: seconds spent on walls
    Vector3 wallNormal, heading; Quaternion camFrom;
    ShoeFeet feet;

    bool ShoesOn => Game.I && shoesUntil.Value > Game.I.Now;
    int ShoesLeft => Mathf.CeilToInt((float)(shoesUntil.Value - Game.I.Now));
    void ResetShoes() { attachAfter = ran = 0; }

    void ShoesVisual() {
        if (ShoesOn == (bool)feet) return;
        if (!feet) { feet = ShoeFeet.Make(this); return; }
        Destroy(feet.gameObject);
        if (IsLocal && Game.I.running.Value) Say("Your shoes wore out! Get a new pair from a machine.");
    }
    void ShoesHud(float mid, float H) {
        if (!ShoesOn) return;
        string text = onWall ? $"WALL RUN {ShoesLeft} s\nSPACE: leap off" : $"SHOES ON {ShoesLeft} s\njump next to a wall";
        Card(new Rect(mid + 225, H - 90, 320, 60), text, Brands.Tint(Item.Shoes), 17);
    }

    bool FindWall(Vector3 dir, float reach, out RaycastHit hit) =>
        Physics.Raycast(transform.position, dir, out hit, reach, ~(1 << 2), QueryTriggerInteraction.Ignore)
        && Mathf.Abs(hit.normal.y) < .3f && hit.collider.name != "Edge"
        && !hit.collider.GetComponentInParent<Player>() && !hit.collider.GetComponentInParent<Mover>();
    void EaseCamera() { camFrom = cam.transform.rotation; camEase = 0; }

    // jump (or be in the air) with a wall in front of you or beside you
    bool TryAttach() {
        if (!ShoesOn || Time.time < attachAfter || Time.time < ladderUntil || Dizzy || Lunging || laptopOut) return false;
        if (!Game.I.running.Value || stickyUntil.Value > Game.I.Now) return false;
        bool airborne = !cc.isGrounded && (vy > 0 || vy < -5); // not just a small bump in the street
        if (!jumpPressed && !airborne) return false;
        Vector3 f = transform.forward, r = transform.right;
        RaycastHit best = default; bool found = false;
        foreach (var dir in new[] { f, r, -r, (f + r).normalized, (f - r).normalized })
            if (FindWall(dir, WallReach, out var h) && (!found || h.distance < best.distance)) { best = h; found = true; }
        if (!found) return false;
        var n = Vector3.ProjectOnPlane(best.normal, Vector3.up).normalized;
        cc.Move(Vector3.up * (cc.isGrounded ? 1.1f : .4f));
        cc.Move(-n * WallReach);
        wallNormal = n;
        if (!FindWall(-n, 1.4f, out _)) return false; // too low to run on
        // always start along the wall, never up it
        var along = Vector3.ProjectOnPlane(f, n); along.y = 0;
        if (along.magnitude < .2f) along = Vector3.Cross(Vector3.up, -n) * (stick.x < 0 ? -1 : 1);
        heading = along.normalized;
        EaseCamera(); onWall = climbing = true;
        pitch = 0; vy = 0; knock = Vector3.zero;
        return true;
    }

    // true while the wall is your floor: it replaces normal looking and walking
    bool WallWalk() {
        bool justAttached = false;
        if (!onWall) {
            if (!TryAttach()) return false;
            justAttached = true;
        }
        if (jumpPressed && !justAttached) {
            attachAfter = Time.time + .3f;
            EndWallWalk(wallNormal * LeapOut + heading * 4 + Vector3.up * LeapUp, true); return false;
        }
        ran += Time.deltaTime;
        if (Dizzy || Lunging || !Game.I.running.Value || !ShoesOn) { EndWallWalk(wallNormal * 3, true); return false; }
        if (!FindWall(-wallNormal, 1.4f, out var wall)) { // ran off the end, or over the top
            attachAfter = Time.time + .3f;
            EndWallWalk(heading.y > .5f ? -wallNormal * 8 + Vector3.up * 7 : heading * 6 + Vector3.up * 3, false); return false;
        }
        wallNormal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
        heading = Vector3.ProjectOnPlane(heading, wallNormal).normalized;

        if (Cursor.lockState == CursorLockMode.Locked) {
            heading = Quaternion.AngleAxis(Input.GetAxis("Mouse X") * Sensitivity, wallNormal) * heading;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * Sensitivity, -80, 80);
        }
        var right = Vector3.Cross(wallNormal, heading);
        float v = speed * ParcelSpeed * (fastUntil.Value > Game.I.Now ? 1.5f : 1);
        var move = Vector3.ClampMagnitude(right * stick.x + heading * stick.y, 1) * v;
        cc.Move((move - wallNormal * 3) * Time.deltaTime); // keeps your feet on the wall
        // ran back down to the street
        if (move.y < -1 && Physics.Raycast(transform.position, Vector3.down, 1.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { EndWallWalk(Vector3.zero, true); return false; }

        var sideways = Quaternion.LookRotation(heading, wallNormal);
        transform.rotation = sideways; // other players see your body horizontal too
        camEase = Mathf.MoveTowards(camEase, 1, Time.deltaTime * 4);
        cam.transform.position = transform.position + wallNormal * WallEye;
        cam.transform.rotation = Quaternion.Slerp(camFrom, sideways * Quaternion.Euler(pitch, 0, 0), Mathf.SmoothStep(0, 1, camEase));
        return true;
    }
    void EndWallWalk(Vector3 push, bool faceOut) {
        if (!onWall) return;
        EaseCamera(); onWall = climbing = false;
        var face = Vector3.ProjectOnPlane(heading, Vector3.up);
        if (face.magnitude < .7f) face = faceOut ? wallNormal : -wallNormal;
        transform.rotation = Quaternion.LookRotation(face.normalized);
        cam.transform.localPosition = Vector3.up * .7f;
        pitch = 0; cam.transform.localEulerAngles = Vector3.zero;
        vy = push.y; knock = new Vector3(push.x, 0, push.z);
    }
    // swings the view back smoothly after leaving a wall
    void SettleCamera() {
        if (camEase >= 1) return;
        camEase = Mathf.MoveTowards(camEase, 1, Time.deltaTime * 4);
        cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
        cam.transform.rotation = Quaternion.Slerp(camFrom, cam.transform.rotation, Mathf.SmoothStep(0, 1, camEase));
    }
}

// The shoes you can see. You also get your own legs; on a wall they kick at the bottom of the screen.
public class ShoeFeet : MonoBehaviour {
    const int ViewLayer = 31; // drawn by the hands camera, so feet never sink into a wall
    static readonly Dictionary<Color, Material> paints = new();
    readonly Transform[] shoes = new Transform[2], legs = new Transform[2];
    Player owner; Vector3 last; float phase, amount;

    public static ShoeFeet Make(Player p) {
        var f = new GameObject("MagneticShoes").AddComponent<ShoeFeet>();
        f.owner = p; f.transform.SetParent(p.transform, false); f.last = p.transform.position;
        var skin = p.IsPostman ? new Color(1, .55f, .15f) : new Color(.3f, .7f, .25f); // stork or frog legs
        for (int i = 0; i < 2; i++) {
            var s = f.shoes[i] = new GameObject("Shoe").transform; s.SetParent(f.transform, false);
            Part(s, PrimitiveType.Cube, new Vector3(0, -.06f, .03f), new Vector3(.17f, .025f, .34f), new Color(.2f, .95f, 1), true); // magnet sole
            Part(s, PrimitiveType.Cube, new Vector3(0, -.035f, .03f), new Vector3(.18f, .035f, .35f), Color.white, false);
            Part(s, PrimitiveType.Cube, new Vector3(0, .02f, -.02f), new Vector3(.16f, .09f, .24f), new Color(.8f, .1f, .2f), false);
            Part(s, PrimitiveType.Sphere, new Vector3(0, 0, .12f), new Vector3(.17f, .11f, .18f), new Color(.8f, .1f, .2f), false);
            Part(s, PrimitiveType.Cylinder, new Vector3(0, .08f, -.07f), new Vector3(.13f, .03f, .13f), new Color(.1f, .1f, .14f), false);
            for (int k = 0; k < 3; k++)
                Part(s, PrimitiveType.Cube, new Vector3(0, .068f + k * .004f, .08f - k * .05f), new Vector3(.11f, .012f, .018f), Color.white, false);
            if (!p.IsLocal) s.localScale = Vector3.one * 1.3f; // big enough to cover the model's feet
            else f.legs[i] = Part(f.transform, PrimitiveType.Cylinder, Vector3.zero, Vector3.one * .1f, skin, false);
        }
        return f;
    }
    static Transform Part(Transform parent, PrimitiveType type, Vector3 at, Vector3 size, Color color, bool glow) {
        var o = GameObject.CreatePrimitive(type);
        DestroyImmediate(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false); o.transform.localPosition = at; o.transform.localScale = size;
        if (!paints.TryGetValue(color, out var m) || !m) {
            m = paints[color] = new Material(Shader.Find("Standard")) { color = color };
            if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color); }
        }
        o.GetComponent<Renderer>().sharedMaterial = m;
        return o.transform;
    }

    void LateUpdate() {
        var body = owner.transform;
        float step = Vector3.Distance(body.position, last); last = body.position;
        if (step > 3) step = 0; // teleport
        float pace = step / Mathf.Max(Time.deltaTime, .001f);
        bool sideways = body.up.y < .5f, mine = owner.IsLocal;
        bool view = mine && sideways; // first person on a wall
        var cam = mine ? body.Find("FPSCamera") : null;
        var parent = view && cam ? cam : body;
        if (transform.parent != parent) transform.SetParent(parent, false);
        phase += step * 1.6f;
        amount = Mathf.MoveTowards(amount, Mathf.Clamp01(pace / 5), Time.deltaTime * 5);
        for (int i = 0; i < 2; i++) {
            float side = i == 0 ? -1 : 1, t = phase + i * Mathf.PI;
            float swing = Mathf.Sin(t) * amount, lift = Mathf.Max(0, Mathf.Cos(t)) * amount;
            var at = view ? new Vector3(side * .19f, -.5f + lift * .12f, .98f + swing * .22f)
                : new Vector3(side * .17f, (sideways ? -.5f : -1) + .08f + lift * .2f, (mine ? .38f : 0) + swing * .35f);
            shoes[i].localPosition = at;
            shoes[i].localRotation = Quaternion.Euler(-swing * 25, 0, 0);
            if (mine) {
                var hip = view ? new Vector3(side * .15f, -.85f, .4f) : new Vector3(side * .15f, -.3f, .05f);
                var ankle = at + new Vector3(0, .09f, -.07f);
                var leg = legs[i];
                leg.localPosition = (hip + ankle) / 2;
                leg.localRotation = Quaternion.FromToRotation(Vector3.up, ankle - hip);
                leg.localScale = new Vector3(.09f, Vector3.Distance(hip, ankle) / 2, .09f);
            }
        }
        if (mine) foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = ViewLayer;
    }
}
