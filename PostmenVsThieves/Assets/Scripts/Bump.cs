using UnityEngine;
// Solid frogs, solid cars, and how fast you are really moving (for the speed lines).
public partial class Player {
    const float BodyGap = .95f, CarKnock = 16, CarLift = 8;
    Vector3 knock, lastSpot; float carSafeUntil, pace;
    static Mover[] cars; static float[] carTrack;

    void BumpTick() {
        float dt = Time.deltaTime; if (dt <= 0) return;
        var step = transform.position - lastSpot; lastSpot = transform.position; step.y = 0;
        if (step.magnitude < 3) pace = Mathf.Lerp(pace, step.magnitude / dt, 1 - Mathf.Exp(-8 * dt)); // ignore teleports
        FindCars();
        if (!(IsLocal || (IsBot && IsServer)) || !cc.enabled) return;

        // nobody stands inside or on top of anybody else
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this) continue;
            var away = transform.position - p.transform.position;
            float height = away.y; away.y = 0;
            if (Mathf.Abs(height) > 2.1f || away.magnitude >= BodyGap) continue;
            var dir = away.sqrMagnitude > .0001f ? away.normalized : Quaternion.Euler(0, (NetworkObjectId % 8) * 45, 0) * Vector3.forward;
            float push = Mathf.Min(BodyGap - away.magnitude, (height > .7f ? 9 : 6) * dt);
            cc.Move(dir * push);
        }
        foreach (var car in cars) if (car && CarHits(car)) break;
        if (knock.sqrMagnitude > .05f) { cc.Move(knock * dt); knock *= Mathf.Exp(-3.5f * dt); }
    }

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