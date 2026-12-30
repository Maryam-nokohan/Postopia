using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// The love-struck Mare Drink thief: walks, reaches for your box, pupils turn into hearts.
public class ThiefAnim : MonoBehaviour {
    const float Height = 2.35f;
    static readonly Dictionary<string, (string hex, float smooth, string bump, float strength)> Look = new() {
        { "fur", ("251C1F", 0.45f, "", 0f) },
        { "ink", ("1B1719", 0.25f, "", 0f) },
        { "tan", ("8A4A3A", 0.08f, "canvas", 0.5f) },
        { "coat", ("28222A", 0.08f, "cotton", 0.55f) },
        { "trim", ("4A3036", 0.08f, "cotton", 0.6f) },
        { "pack", ("2F2B36", 0.2f, "", 0f) },
        { "red", ("C41F33", 0.08f, "cotton", 0.4f) },
        { "dark", ("7C1524", 0.08f, "cotton", 0.5f) },
        { "gold", ("D99A45", 0.65f, "", 0f) },
        { "nose", ("131012", 0.75f, "", 0f) },
        { "eye", ("EFE6DA", 0.75f, "", 0f) },
        { "sole", ("D9C8B8", 0.4f, "", 0f) },
        { "inner", ("A8504F", 0.3f, "", 0f) },
        { "seam", ("4B424E", 0.2f, "", 0f) },
        { "redfold", ("A31A2C", 0.2f, "", 0f) },
        { "glint", ("FFFFFF", 0.75f, "", 0f) },
        { "heart", ("FF356F", 0.7f, "", 0f) },
        { "stitch", ("81737C", 0.2f, "", 0f) },
        { "hood_fabric", ("C41F33", 0.08f, "cotton", 0.75f) },
        { "pants_twill", ("1B1719", 0.08f, "twill", 0.6f) },
        { "glove_leather", ("1B1719", 0.3f, "leather", 0.45f) },
        { "glove_accent", ("7C1524", 0.3f, "leather", 0.45f) },
        { "pack_canvas", ("2F2B36", 0.08f, "canvas", 0.8f) },
        { "pack_trim", ("28222A", 0.08f, "canvas", 0.65f) },
        { "shoe_panel", ("C41F33", 0.3f, "leather", 0.35f) },
        { "shoe_rubber", ("D9C8B8", 0.3f, "rubber", 0.35f) },
        { "shoe_dark", ("7C1524", 0.08f, "canvas", 0.5f) }
    };
    static readonly Dictionary<string, Material> mats = new();
    Transform thighL, thighR, shinL, shinR, armL, armR, foreL, foreR, head;
    readonly Dictionary<Transform, Quaternion> rest = new();
    SkinnedMeshRenderer skin; int heartEyes = -1, heartPulse = -1;
    Vector3 last; float walk, stride, born, nextHeart; TextMesh words;
    public bool alreadyInLove; // the getaway copies start with heart eyes

    static Material Mat(string n) {
        if (mats.TryGetValue(n, out var m) && m) return m;
        m = new Material(Resources.Load<Shader>("Thief/ThiefCloth")) { name = n };
        if (!Look.TryGetValue(n, out var l)) l = ("808080", .1f, "", 0);
        ColorUtility.TryParseHtmlString("#" + l.hex, out var c);
        m.color = c; m.SetFloat("_Smooth", l.smooth);
        if (l.bump != "") { m.SetTexture("_BumpMap", Resources.Load<Texture2D>("Thief/" + l.bump + "_normal")); m.SetFloat("_Bump", l.strength); }
        if (n == "heart") m.SetFloat("_Glow", .9f);
        if (n == "hood_fabric" || n == "dark" || n == "red" || n == "redfold") m.SetFloat("_Cull", 0); // thin cloth, seen from both sides
        return mats[n] = m;
    }

    public static void Build(Transform root, GameObject prefab) {
        var model = Instantiate(prefab, root, false);
        foreach (var a in model.GetComponentsInChildren<Animator>()) Destroy(a);
        root.gameObject.AddComponent<ThiefAnim>().Setup(model.transform);
    }

    void Setup(Transform view) {
        model = view;
        foreach (var t in model.GetComponentsInChildren<Transform>()) {
            rest[t] = t.localRotation; restPos[t] = t.localPosition;
            switch (t.name) {
                case "ThighL": thighL = t; break; case "ThighR": thighR = t; break;
                case "ShinL": shinL = t; break;   case "ShinR": shinR = t; break;
                case "ArmL": armL = t; break;     case "ArmR": armR = t; break;
                case "SleeveL": foreL = t; break; case "SleeveR": foreR = t; break;
                case "Head": head = t; break;
                case "Pelvis": pelvis = t; break;
                case "FootL": footL = t; break; case "FootR": footR = t; break;
                case "HandL": handL = t; break; case "HandR": handR = t; break;
            }
        }
        LoadClips();
        skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (!skin) return;
        var list = skin.sharedMaterials;
        for (int i = 0; i < list.Length; i++) if (list[i]) list[i] = Mat(list[i].name.Split(' ')[0]);
        skin.sharedMaterials = list;
        skin.updateWhenOffscreen = true;
        var mesh = skin.sharedMesh;
        for (int i = 0; i < mesh.blendShapeCount; i++) {
            var n = mesh.GetBlendShapeName(i);
            if (n.EndsWith("HeartEyes")) heartEyes = i;
            if (n.EndsWith("HeartPulse")) heartPulse = i;
        }
        // stand the model on the ground, at cowboy height, facing forward (+Z)
        var pupil = model.GetComponentsInChildren<Transform>();
        var p = System.Array.Find(pupil, t => t.name == "PupilL");
        if (p && head) {
            var f = model.parent.InverseTransformDirection(p.position - head.position); f.y = 0;
            float side = Vector3.Dot(f.normalized, Vector3.forward);
            if (side < 0) model.localRotation = Quaternion.Euler(0, 180, 0) * model.localRotation;
        }
        var b = skin.bounds;
        float k = Height / Mathf.Max(.01f, b.size.y);
        model.localScale *= k;
        b = skin.bounds;
        model.position += Vector3.up * (model.parent.position.y - b.min.y);

        words = new GameObject("Love").AddComponent<TextMesh>(); words.transform.SetParent(transform, false);
        words.transform.localPosition = Vector3.up * 2.75f; Fx.SetFont(words);
        words.anchor = TextAnchor.MiddleCenter; words.fontSize = 48; words.characterSize = .055f; words.color = new Color(1, .35f, .6f);
        words.text = new[] { "I \u2665 MARE!", "GIMME THAT BOX \u2665", "SO THIRSTY \u2665", "THAT DRINK... \u2665" }[Random.Range(0, 4)];
    }

    void OnEnable() { born = Time.time; last = transform.position; }

    // ---------- package struggle: clips made in Blender (Thief.fbx) ----------
    Transform model, handL, handR, box; Vector3 boxCenter;
    readonly Dictionary<Transform, Vector3> restPos = new();
    AnimationClip tugClip, yankClip, dragClip, shot;
    float struggleUntil, tugAt, shotAt; bool wasFighting;

    public bool CanStruggle => tugClip && handL && handR;
    // call every frame while he is fighting for the box
    public void Struggle(float height) { air = height; if (Time.time >= struggleUntil) { tugAt = Time.time; shot = null; freshFeet = true; } struggleUntil = Time.time + .1f; }
    public bool Fighting => wasFighting && isActiveAndEnabled;
    public Vector3 Grip { get; private set; } // between his gloves
    // the box stays between his gloves; center is its middle, in the box's own unscaled space
    public void Hold(Transform item, Vector3 center) { box = item; boxCenter = center; }
    // good = the player pulled well, so he is dragged forward; bad = he yanks it back
    public void Pull(bool good) { shot = good ? dragClip : yankClip; shotAt = Time.time; }

    void LoadClips() {
        foreach (var c in Resources.LoadAll<AnimationClip>("Thief/Thief")) {
            if (c.name.StartsWith("Key")) continue; // face-shape takes
            if (c.name.EndsWith("Struggle_Tug")) tugClip = c;
            else if (c.name.EndsWith("Struggle_ThiefYank")) yankClip = c;
            else if (c.name.EndsWith("Struggle_Dragged")) dragClip = c;
        }
        if (!tugClip) Debug.LogWarning("Thief struggle clips not found: reimport Resources/Thief/Thief.fbx");
    }

    // ---------- feet: planted on the ground, stepping to keep up; tucked in a jump ----------
    class Step { public Vector3 at, from; public float t = 1; }
    readonly Step[] steps = { new(), new() };
    Transform pelvis, footL, footR; float air; bool freshFeet; Vector3 velocity;

    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    void Feet() {
        if (!pelvis || !thighL || !thighR || !shinL || !shinR || !footL || !footR) return;
        Transform[] thigh = { thighL, thighR }, shin = { shinL, shinR }, foot = { footL, footR };
        var home = new[] { footL.position, footR.position }; // where the clip wants them
        var turn = new[] { footL.rotation, footR.rotation };
        float lift = Mathf.Clamp01(air / .15f), dt = Time.deltaTime;

        for (int i = 0; i < 2; i++)
            if (freshFeet || lift > 0 || Flat(home[i] - steps[i].at) > .9f) { steps[i].at = home[i]; steps[i].t = 1; }
        freshFeet = false;
        // one foot at a time: the one left furthest behind goes first
        float left = Flat(home[0] - steps[0].at), right = Flat(home[1] - steps[1].at);
        if (steps[0].t >= 1 && steps[1].t >= 1 && Mathf.Max(left, right) > .16f) {
            var s = steps[left > right ? 0 : 1]; s.from = s.at; s.t = 0;
        }

        var goal = new Vector3[2]; float over = 0;
        for (int i = 0; i < 2; i++) {
            var s = steps[i]; float arc = 0;
            if (s.t < 1) {
                s.t = Mathf.Min(1, s.t + dt / .13f);
                s.at = Vector3.Lerp(s.from, home[i] + Vector3.ClampMagnitude(velocity * .08f, .3f), Mathf.SmoothStep(0, 1, s.t));
                arc = Mathf.Sin(s.t * Mathf.PI) * .14f;
            }
            s.at.y = home[i].y;
            goal[i] = Vector3.Lerp(s.at + Vector3.up * arc, home[i] + Vector3.up * .22f, lift);
            float leg = Vector3.Distance(thigh[i].position, shin[i].position) + Vector3.Distance(shin[i].position, foot[i].position);
            over = Mathf.Max(over, Vector3.Distance(thigh[i].position, goal[i]) - leg * .995f);
        }
        if (over > 0) pelvis.position += Vector3.down * Mathf.Min(over, .2f); // bend down rather than float a foot
        for (int i = 0; i < 2; i++) {
            HandAnim.Solve(thigh[i], shin[i], foot[i], goal[i], thigh[i].position + transform.forward + transform.right * (i == 0 ? -.2f : .2f), 1);
            foot[i].rotation = turn[i];
        }
    }

    void PoseStruggle() {
        var p = model.localPosition; var r = model.localRotation; var s = model.localScale;
        var clip = tugClip; float t = Mathf.Repeat(Time.time - tugAt, tugClip.length);
        if (shot && Time.time - shotAt < shot.length) { clip = shot; t = Time.time - shotAt; }
        clip.SampleAnimation(model.gameObject, t);
        model.localPosition = p; model.localRotation = r; model.localScale = s; // keep the size and facing from Setup
        Feet();
        var grip = (handL.position + handR.position) / 2 + transform.forward * .09f;
        Grip = grip;
        if (!box) return;
        box.rotation = transform.rotation * Quaternion.Euler(0, 180, 0);
        box.position = grip - box.rotation * Vector3.Scale(boxCenter, box.localScale);
    }

    void StandUp() { foreach (var b in restPos) if (b.Key && b.Key != model) { b.Key.localPosition = b.Value; b.Key.localRotation = rest[b.Key]; } }

    void Turn(Transform t, Vector3 axis, float angle) {
        if (t) t.localRotation = Quaternion.AngleAxis(angle, t.parent.InverseTransformDirection(axis)) * rest[t];
    }

    void LateUpdate() {
        float dt = Mathf.Max(Time.deltaTime, .0001f);
        var move = transform.position - last; last = transform.position; move.y = 0;
        float speed = move.magnitude < 3 ? move.magnitude / dt : 0;
        walk = Mathf.Lerp(walk, Mathf.Clamp01(speed / 6), 1 - Mathf.Exp(-8 * dt));
        stride += dt * (3 + walk * 9);
        float swing = Mathf.Sin(stride) * 38 * walk, grab = Mathf.Sin(Time.time * 9) * 10;
        velocity = speed > 0 ? move / dt : Vector3.zero;
        bool fighting = CanStruggle && Time.time < struggleUntil;
        if (wasFighting && !fighting) StandUp();
        wasFighting = fighting;
        if (fighting) PoseStruggle();
        else {
        var right = transform.right;
        Turn(thighL, right, swing); Turn(thighR, right, -swing);
        Turn(shinL, right, Mathf.Max(0, -Mathf.Cos(stride)) * 55 * walk); Turn(shinR, right, Mathf.Max(0, Mathf.Cos(stride)) * 55 * walk);
        Turn(armL, right, -62 + grab); Turn(armR, right, -62 - grab);   // reaching for the box
        Turn(foreL, right, -22 - grab); Turn(foreR, right, -22 + grab);
        Turn(head, transform.forward, Mathf.Sin(Time.time * 3 + transform.GetSiblingIndex()) * 8); // dreamy tilt
        }

        // first he stares, then the pupils turn into hearts
        float love = alreadyInLove ? 1 : Mathf.SmoothStep(0, 1, (Time.time - born - .4f) / .45f);
        if (skin && heartEyes >= 0) skin.SetBlendShapeWeight(heartEyes, love * 100);
        if (skin && heartPulse >= 0) skin.SetBlendShapeWeight(heartPulse, love * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 5)), 4) * 100);
        if (words) words.gameObject.SetActive(love > .5f);

        var cam = Camera.main;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;
        if (cam && words) words.transform.rotation = Quaternion.LookRotation(words.transform.position - cam.transform.position);
        if (love < 1 || Time.time < nextHeart) return;
        nextHeart = Time.time + Random.Range(.25f, .5f);
        var heart = Pv.Make("Heart", null, transform.position + Vector3.up * 2.2f + Random.insideUnitSphere * .4f, .2f);
        heart.AddComponent<FloatAway>();
    }
}

// The getaway bomb: a rainbow ball, then clouds, rings and confetti in every colour.
public static class ColorBomb {
    static readonly Color[] Colors = {
        new(1, .25f, .6f), new(1, .85f, .1f), new(.15f, .85f, 1), new(.65f, .3f, 1), new(.3f, 1, .45f), new(1, .5f, .1f) };

    public static IEnumerator Drop(Transform thief) {
        var ball = Fx.Block(PrimitiveType.Sphere, null, thief.position, Vector3.one * .34f, Colors[0], null);
        var mat = ball.GetComponent<Renderer>().material; mat.EnableKeyword("_EMISSION");
        Vector3 from = thief.position + Vector3.up * 1.4f + thief.forward * .5f, to = thief.position + Vector3.up * .17f;
        for (float t = 0; t < .55f; t += Time.deltaTime) {
            float k = Mathf.Clamp01(t / .4f);
            ball.transform.position = Vector3.Lerp(from, to, k * k);
            var c = Colors[(int)(t * 18) % Colors.Length];
            mat.color = c; mat.SetColor("_EmissionColor", c);
            ball.transform.localScale = Vector3.one * (.34f + .08f * Mathf.Sin(t * 40));
            yield return null;
        }
        Object.Destroy(ball);
        Explode(to);
    }

    public static void Explode(Vector3 at) {
        for (int i = 0; i < Colors.Length; i++) {
            var offset = Quaternion.Euler(0, i * 60, 0) * Vector3.forward * .6f + Vector3.up * (.6f + (i % 3) * .5f);
            var cloud = Fx.Particles(at + offset, Colors[i], 1.3f, 1.6f, 1.5f, .35f);
            cloud.Emit(28); Object.Destroy(cloud.gameObject, 2.5f);
            Fx.Burst(at + Vector3.up, Colors[i], 22);
        }
        Fx.Ring(at + Vector3.up * .1f, Colors[0], 3.2f, .45f);
        Fx.Ring(at + Vector3.up * .7f, Colors[2], 2.4f, .55f);
        Fx.Ring(at + Vector3.up * 1.3f, Colors[1], 1.8f, .65f);
        var light = new GameObject("BombFlash").AddComponent<Light>();
        light.transform.position = at + Vector3.up; light.color = Colors[Random.Range(0, Colors.Length)];
        light.range = 9; light.intensity = 4;
        Object.Destroy(light.gameObject, .25f);
    }
}
