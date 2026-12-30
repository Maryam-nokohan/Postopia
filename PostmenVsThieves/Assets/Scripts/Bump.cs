using UnityEngine;
// Solid frogs, solid cars, and how fast you are really moving (for the speed lines).
public partial class Player {
    const float BodyGap = 1.05f, BodyTall = 2.1f, CarKnock = 16, CarLift = 8;
    Vector3 knock, lastSpot; float carSafeUntil, pace;
    static Mover[] cars; static float[] carTrack;

    void BumpTick() {
        float dt = Time.deltaTime; if (dt <= 0) return;
        var step = transform.position - lastSpot; lastSpot = transform.position; step.y = 0;
        if (step.magnitude < 3) pace = Mathf.Lerp(pace, step.magnitude / dt, 1 - Mathf.Exp(-8 * dt)); // ignore teleports
        FindCars();
        if (!(IsLocal || (IsBot && IsServer)) || !cc.enabled) return;

        foreach (var car in cars) if (car && CarHits(car)) break;
        if (knock.sqrMagnitude > .05f) { cc.Move(knock * dt); knock *= Mathf.Exp(-3.5f * dt); }
    }

    // Nobody stands inside or on top of anybody else. Unity's own capsule collisions let players
    // step up onto each other, so they are switched off between players and handled here instead.
    // Called from LateUpdate, after all walking, lunging and pulling is done.
    Vector3 freeSpot; // the last place where I was not overlapping anyone
    void KeepApart() {
        if (!cc || !cc.enabled) return;
        bool clear = true;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this) continue;
            // repeated every frame: turning a controller off and on (teleports) forgets it
            foreach (var other in p.GetComponentsInChildren<Collider>())
                if (other.enabled && !other.isTrigger) Physics.IgnoreCollision(cc, other);
            // Frogs never move a stork, and bots never move the person playing: they step out of the way
            if (IsLocal && (p.IsBot || (IsPostman && !p.IsPostman))) continue;
            if (!Overlaps(p, out var away, out float height)) continue;

            // if we passed through each other in one frame (a lunge), go back to the side I came from
            var before = Globe.Delta(p.transform.position, freeSpot); before.y = 0;
            var side = (transform.position - freeSpot).sqrMagnitude < 9 && Vector3.Dot(away, before) < 0 ? before : away;
            var dir = side.sqrMagnitude > .0001f ? side.normalized : Quaternion.Euler(0, (NetworkObjectId % 8) * 45, 0) * Vector3.forward;

            // straight out first, then round the sides in case a wall is in the way
            foreach (float turn in new[] { 0f, 60, -60, 120, -120, 180 }) {
                if (!Overlaps(p, out away, out height)) break;
                var step = Quaternion.Euler(0, turn, 0) * dir * BodyGap - away;
                if (height > .8f) step = Vector3.ClampMagnitude(step, 12 * Time.deltaTime); // slide off a head
                Nudge(step);
                if (height > .8f) break;
            }
            // boxed in (a tight corner): go back to where I was, so I simply can't walk into them
            if (Overlaps(p, out _, out height) && height <= .8f && (transform.position - freeSpot).sqrMagnitude < 9) {
                var back = freeSpot - transform.position; back.y = 0;
                Nudge(back);
            }
            if (Overlaps(p, out _, out _)) clear = false;
        }
        if (clear) freeSpot = transform.position;
    }
    bool Overlaps(Player p, out Vector3 away, out float height) {
        away = Globe.Delta(p.transform.position, transform.position);
        height = away.y; away.y = 0;
        return Mathf.Abs(height) < BodyTall && away.magnitude < BodyGap - .02f;
    }
    // the tiny push down keeps cc.isGrounded true, so you can still jump while touching someone
    void Nudge(Vector3 step) => cc.Move(vy <= 0 ? step + Vector3.down * .05f : step);

    // Moving cars and the train are solid: they always push you out of their way, and a hit throws you.
    bool CarHits(Mover car) {
        var parts = car.GetComponentsInChildren<Renderer>();
        Bounds all = default; bool any = false;
        foreach (var r in parts) {
            if (r is TrailRenderer) continue;
            if (!any) { all = r.bounds; any = true; } else all.Encapsulate(r.bounds);
        }
        if (!any) return false;
        var p = transform.position;
        var shift = Globe.Near(p, all.center) - all.center; // the map loops, so measure the short way
        bool touched = false;
        foreach (var r in parts) {
            if (r is TrailRenderer) continue;
            var b = r.bounds; b.center += shift;
            if (p.y - 1 > b.max.y - .4f || p.y + 1 < b.min.y) continue; // above it (jumping, riding) or below it
            if (p.x < b.min.x - .5f || p.x > b.max.x + .5f || p.z < b.min.z - .5f || p.z > b.max.z + .5f) continue;
            touched = true; break;
        }
        if (!touched) return false;

        var nm = Unity.Netcode.NetworkManager.Singleton;
        float t = nm && nm.IsListening ? (float)nm.ServerTime.Time : Time.time;
        var travel = car.offset.normalized * (Mathf.Repeat(t * 2 / car.period, 2) < 1 ? 1 : -1);
        var side = Vector3.Cross(Vector3.up, travel).normalized;
        var from = p - (all.center + shift);
        if (Vector3.Dot(from, side) < 0) side = -side;
        // get clear of its side straight away, so it can never drive through you
        float half = Mathf.Abs(side.x) * all.extents.x + Mathf.Abs(side.z) * all.extents.z;
        float outBy = half + .6f - Vector3.Dot(from, side);
        if (outBy > 0) cc.Move(side * outBy);

        if (Time.time > carSafeUntil) {
            knock = (travel * .6f + side).normalized * CarKnock; vy = CarLift; carSafeUntil = Time.time + .8f;
            if (IsLocal) { Flash(new Color(1, .3f, .2f), "HONK! YOU GOT HIT!"); }
            if (IsLocal) Sound.Play("car_honk"); else Sound.At("car_honk", transform.position);
            Fx.Burst(transform.position, new Color(1, .8f, .2f), 30);
        }
        return true;
    }

    static void FindCars() {
        if (cars != null && cars.Length > 0 && cars[0]) return;
        cars = System.Array.FindAll(FindObjectsOfType<Mover>(), m => m.name.StartsWith("CAR_") || m.name == "Train");
    }

    // ---------- anime speed lines ----------
    static Texture2D lineTexture;
    void SpeedLines(float W, float H) {
        float k = Mathf.InverseLerp(speed * .7f, speed * 1.4f, pace);
        if (k <= .02f) return;
        if (!lineTexture) {
            lineTexture = new Texture2D(128, 16) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++) for (int x = 0; x < 128; x++) {
                float u = x / 127f, v = Mathf.Abs(y - 7.5f) / 7.5f; // needle: thin inside, thick outside
                lineTexture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((u - v) * 3) * u));
            }
            lineTexture.Apply();
        }
        var keep = GUI.matrix; var old = GUI.color;
        float s = Screen.height / 1080f, far = new Vector2(W, H).magnitude / 2;
        var mid = new Vector2(W / 2, H / 2);
        int count = 30 + (int)(60 * k), frame = (int)(Time.time * 18); // redraw in steps, like drawn animation
        for (int i = 0; i < count; i++) {
            float n = Mathf.Repeat(Mathf.Sin(i * 12.9898f + frame * 78.233f) * 43758.55f, 1);
            float inner = far * Mathf.Lerp(.72f, .45f, k) + n * far * .2f;
            GUI.color = new Color(1, 1, 1, (.25f + .55f * k) * (.5f + n * .5f));
            GUIUtility.RotateAroundPivot(i * 360f / count + n * 8, mid * s);
            GUI.DrawTexture(new Rect(mid.x + inner, mid.y - 6, far - inner + 60, 4 + n * 14), lineTexture);
            GUI.matrix = keep;
        }
        GUI.color = old;
    }
}