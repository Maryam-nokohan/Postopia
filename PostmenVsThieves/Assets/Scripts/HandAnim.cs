using UnityEngine;
// Arm animations for the frog rig: two-bone IK laid on top of the idle / run clips.
public enum Act { None, Hold, Throw, Catch, Pickup, Drink, Lash, Reel, Punch, Sling, Peck, Type, Tug, Cheer, Flap }
[DefaultExecutionOrder(200)]
public class HandAnim : MonoBehaviour {
    Transform rUp, rLow, rEnd, lUp, lLow, lEnd, frame; bool firstPerson; FrogAnim mover;
    Act shot; float shotAt; Act loop; float loopUntil, loopWeight;
    [System.NonSerialized] public bool clipHold; // the stork has its own clips for picking up and carrying
    public Transform RightHand => rEnd;
    [System.NonSerialized] public ThiefAnim tug; // struggling: hold the box he is pulling on
    public Transform LeftHand => lEnd;

    public void Setup(Transform view, bool local) {
        frame = view; firstPerson = local; mover = GetComponent<FrogAnim>();
        foreach (var t in GetComponentsInChildren<Transform>()) {
            if (t.name.EndsWith("RightArm")) rUp = t; else if (t.name.EndsWith("RightForeArm")) rLow = t; else if (t.name.EndsWith("RightHand")) rEnd = t;
            else if (t.name.EndsWith("LeftArm")) lUp = t; else if (t.name.EndsWith("LeftForeArm")) lLow = t; else if (t.name.EndsWith("LeftHand")) lEnd = t;
        }
    }
    public void Play(Act a) { if (clipHold && a == Act.Pickup) return; shot = a; shotAt = Time.time; }
    Vector3 driveR, driveL; float driveUntil, driveWeight; // hand places set from outside (slingshot)
    public void Drive(Vector3 r, Vector3 l) { driveR = r; driveL = l; driveUntil = Time.time + .1f; }
    // Points relative to the actor's feet, shared with props in the opening.
    public void Reach(Vector3 right, Vector3 left) {
        if (!rUp || !lUp || !rLow || !rEnd) return;
        float unit = (Vector3.Distance(rUp.position, rLow.position) + Vector3.Distance(rLow.position, rEnd.position)) / .52f;
        if (unit < .001f) return;
        var eye = frame.InverseTransformPoint((rUp.position + lUp.position) * .5f) + Vector3.up * (.28f * unit);
        Drive((right - eye) / unit, (left - eye) / unit);
    }
    public bool Busy => shot != Act.None || (mover && mover.busy);
    public void Loop(Act a) { if (clipHold && a == Act.Hold) return; loop = a; loopUntil = Time.time + .1f; }

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    // key times and hand places, in metres from the eyes: right, up, forward
    static (float t, Vector3 r, Vector3 l)[] Keys(Act a) => a switch {
        Act.Throw => new[] { (0f, V(.17f, -.2f, .44f), V(-.17f, -.2f, .44f)), (.18f, V(.25f, -.08f, .2f), V(-.08f, -.14f, .24f)), (.32f, V(.09f, -.02f, .55f), V(-.09f, -.05f, .55f)), (.55f, V(.2f, -.3f, .4f), V(-.2f, -.32f, .38f)) },
        Act.Catch => new[] { (0f, V(.24f, 0, .5f), V(-.24f, 0, .5f)), (.18f, V(.17f, -.16f, .36f), V(-.17f, -.16f, .36f)), (.4f, V(.17f, -.2f, .44f), V(-.17f, -.2f, .44f)) },
        Act.Pickup => new[] { (0f, V(.2f, -.4f, .35f), V(-.2f, -.4f, .35f)), (.3f, V(.2f, -.12f, .46f), V(-.2f, -.12f, .46f)), (.7f, V(.17f, -.2f, .44f), V(-.17f, -.2f, .44f)) },
        Act.Drink => new[] { (0f, V(.2f, -.25f, .4f), V(-.22f, -.34f, .3f)), (.4f, V(.08f, -.1f, .33f), V(-.22f, -.34f, .3f)), (1.2f, V(.05f, -.04f, .28f), V(-.22f, -.34f, .3f)), (1.5f, V(.22f, -.3f, .38f), V(-.22f, -.34f, .3f)) },
        Act.Lash => new[] { (0f, V(.2f, -.24f, .4f), V(-.2f, -.24f, .4f)), (.1f, V(.34f, -.14f, .34f), V(-.34f, -.14f, .34f)), (.35f, V(.37f, -.1f, .28f), V(-.37f, -.1f, .28f)), (.6f, V(.2f, -.24f, .4f), V(-.2f, -.24f, .4f)) },
        Act.Punch => new[] { (0f, V(.17f, -.17f, .3f), V(-.2f, -.15f, .35f)), (.09f, V(.01f, -.09f, .56f), V(-.2f, -.15f, .35f)), (.3f, V(.17f, -.17f, .3f), V(-.2f, -.15f, .35f)) },
        Act.Sling => new[] { (0f, V(.1f, -.14f, .42f), V(-.07f, -.1f, .5f)), (.2f, V(.13f, -.09f, .2f), V(-.07f, -.08f, .53f)), (.3f, V(.16f, -.14f, .14f), V(-.07f, -.1f, .5f)), (.5f, V(.2f, -.3f, .4f), V(-.2f, -.3f, .4f)) },
        Act.Peck => new[] { (0f, V(.3f, -.2f, .3f), V(-.3f, -.2f, .3f)), (.25f, V(.43f, -.28f, .05f), V(-.43f, -.28f, .05f)), (.65f, V(.43f, -.26f, .06f), V(-.43f, -.26f, .06f)), (.85f, V(.22f, -.3f, .35f), V(-.22f, -.3f, .35f)) },
        Act.Cheer => new[] { (0f, V(.2f, -.2f, .4f), V(-.2f, -.2f, .4f)), (.2f, V(.3f, .08f, .42f), V(-.3f, .08f, .42f)), (.4f, V(.28f, -.02f, .44f), V(-.28f, -.02f, .44f)), (.6f, V(.3f, .1f, .42f), V(-.3f, .1f, .42f)), (1f, V(.2f, -.3f, .38f), V(-.2f, -.3f, .38f)) },
        Act.Flap => new[] { (0f, V(.3f, -.15f, .35f), V(-.3f, -.15f, .35f)), (.1f, V(.5f, .18f, .3f), V(-.5f, .18f, .3f)), (.22f, V(.42f, -.35f, .35f), V(-.42f, -.35f, .35f)), (.34f, V(.5f, .16f, .3f), V(-.5f, .16f, .3f)), (.48f, V(.3f, -.3f, .4f), V(-.3f, -.3f, .4f)) },
        _ => null };
    static void Cycle(Act a, out Vector3 r, out Vector3 l) {
        float t = Time.time;
        r = V(.17f, -.2f, .44f); l = V(-.17f, -.2f, .44f);
        if (a == Act.Hold) { float bob = Mathf.Sin(t * 3) * .006f; r.y += bob; l.y += bob; }
        if (a == Act.Type) { r = V(.12f, -.27f + Mathf.Sin(t * 23) * .016f, .42f); l = V(-.12f, -.27f + Mathf.Sin(t * 19 + 2) * .016f, .42f); }
        if (a == Act.Reel) { float s = Mathf.Sin(t * 11); r = V(.16f, -.18f + s * .05f, .36f + s * .09f); l = V(-.16f, -.18f - s * .05f, .36f - s * .09f); }
        if (a == Act.Tug) { float s = Mathf.Sin(t * 10) * .06f; r = V(.14f, -.15f, .42f + s); l = V(-.14f, -.15f, .42f + s); }
    }
    void LateUpdate() {
        if (!rUp || !rLow || !rEnd || !lUp || !lLow || !lEnd || !frame) return;
        if (tug && tug.Fighting) {
            var him = tug.transform; var near = tug.Grip + him.forward * .08f;
            Solve(rUp, rLow, rEnd, near - him.right * .19f, rUp.position + frame.rotation * V(.4f, -.5f, -.1f), 1);
            Solve(lUp, lLow, lEnd, near + him.right * .19f, lUp.position + frame.rotation * V(-.4f, -.5f, -.1f), 1);
            Grip(rEnd, 1); Grip(lEnd, 1);
            return;
        }
        if (mover && mover.busy) { shot = Act.None; loopWeight = driveWeight = 0; return; } // a gadget clip has the hands
        bool looping = Time.time < loopUntil;
        loopWeight = Mathf.MoveTowards(loopWeight, looping ? 1 : 0, Time.deltaTime * 6);
        Vector3 r = default, l = default; float w = 0;
        if (loopWeight > 0) {
            Cycle(loop, out r, out l); w = loopWeight;
            if (clipHold && firstPerson) { // the stork's hands are big: keep them lower, wider and closer
                var room = loop == Act.Type ? V(.11f, -.1f, -.13f) : V(.08f, -.09f, -.08f);
                r += room; l += V(-room.x, room.y, room.z);
            }
        }
        driveWeight = Mathf.MoveTowards(driveWeight, Time.time < driveUntil ? 1 : 0, Time.deltaTime * 6);
        if (driveWeight > 0) {
            r = w > 0 ? Vector3.Lerp(r, driveR, driveWeight) : driveR; l = w > 0 ? Vector3.Lerp(l, driveL, driveWeight) : driveL;
            w = Mathf.Max(w, driveWeight);
        }
        var keys = shot == Act.None ? null : Keys(shot);
        if (keys != null) {
            float t = Time.time - shotAt, end = keys[keys.Length - 1].t;
            if (t > end + .15f) shot = Act.None;
            else {
                int i = 0; while (i < keys.Length - 2 && t > keys[i + 1].t) i++;
                float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(keys[i].t, keys[i + 1].t, t));
                var sr = Vector3.Lerp(keys[i].r, keys[i + 1].r, k); var sl = Vector3.Lerp(keys[i].l, keys[i + 1].l, k);
                float sw = Mathf.Clamp01(t / .08f) * Mathf.Clamp01((end + .15f - t) / .15f);
                r = w > 0 ? Vector3.Lerp(r, sr, sw) : sr; l = w > 0 ? Vector3.Lerp(l, sl, sw) : sl;
                w = Mathf.Max(w, sw);
            }
        }
        if (w <= 0) return;
        float unit = ((rLow.position - rUp.position).magnitude + (rEnd.position - rLow.position).magnitude) / .52f;
        var eye = firstPerson ? frame.position : (rUp.position + lUp.position) / 2 + frame.up * .28f * unit;
        float scale = firstPerson ? 1 : unit;
        Vector3 At(Vector3 p) => eye + frame.rotation * p * scale;
        Solve(rUp, rLow, rEnd, At(r), rUp.position + frame.rotation * V(.4f, -.5f, -.1f), w);
        Solve(lUp, lLow, lEnd, At(l), lUp.position + frame.rotation * V(-.4f, -.5f, -.1f), w);
        if (loop == Act.Hold && loopWeight > 0) { Grip(rEnd, loopWeight); Grip(lEnd, loopWeight); }
        else if (driveWeight > 0 && shot == Act.None) { Grip(rEnd, driveWeight); Grip(lEnd, driveWeight); }
    }
    // fingers point forward and thumbs up, so the palms face the box
    void Grip(Transform hand, float w) {
        Transform index = null, middle = null, ring = null;
        foreach (Transform f in hand) {
            if (f.name.EndsWith("Index1")) index = f; else if (f.name.EndsWith("Middle1")) middle = f; else if (f.name.EndsWith("Ring1")) ring = f;
        }
        if (!index || !middle || !ring) return;
        var aim = Quaternion.FromToRotation(middle.position - hand.position, frame.forward);
        hand.rotation = Quaternion.Slerp(Quaternion.identity, aim, w) * hand.rotation;
        var across = Vector3.ProjectOnPlane(ring.position - index.position, frame.forward);
        hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(across, -frame.up, frame.forward) * w, frame.forward) * hand.rotation;
    }
    public static void Solve(Transform up, Transform low, Transform end, Vector3 target, Vector3 pole, float w) {
        target = Vector3.Lerp(end.position, target, w);
        float a = (low.position - up.position).magnitude, b = (end.position - low.position).magnitude;
        var to = target - up.position;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
        var dir = to.normalized;
        var side = Vector3.ProjectOnPlane(pole - up.position, dir).normalized;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
        var elbow = up.position + dir * (cos * a) + side * (Mathf.Sqrt(1 - cos * cos) * a);
        up.rotation = Quaternion.FromToRotation(low.position - up.position, elbow - up.position) * up.rotation;
        low.rotation = Quaternion.FromToRotation(end.position - low.position, up.position + dir * d - low.position) * low.rotation;
    }
}
