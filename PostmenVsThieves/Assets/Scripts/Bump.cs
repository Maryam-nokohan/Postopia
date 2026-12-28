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
        if (Time.time > carSafeUntil) foreach (var car in cars) if (car && CarHits(car)) break;
        if (knock.sqrMagnitude > .05f) { cc.Move(knock * dt); knock *= Mathf.Exp(-3.5f * dt); }
    }

    bool CarHits(Mover car) {
        var parts = car.GetComponentsInChildren<Renderer>();
        Bounds b = default; bool any = false;
        foreach (var r in parts) {
            if (r is TrailRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        var p = transform.position;
        if (!any || p.y - 1 > b.max.y - .4f || p.y + 1 < b.min.y) return false; // jumping over or riding is fine
        if (p.x < b.min.x - .5f || p.x > b.max.x + .5f || p.z < b.min.z - .5f || p.z > b.max.z + .5f) return false;
        // direction of travel along its track, and a shove off to the side so you leave its path
        var nm = Unity.Netcode.NetworkManager.Singleton;
        float t = (float)nm.ServerTime.Time;
        var travel = car.offset.normalized * (Mathf.Repeat(t * 2 / car.period, 2) < 1 ? 1 : -1);
        var side = Vector3.Cross(Vector3.up, travel);
        if (Vector3.Dot(p - b.center, side) < 0) side = -side;
        knock = (travel + side).normalized * CarKnock; vy = CarLift; carSafeUntil = Time.time + .8f;
        if (IsLocal) { Flash(new Color(1, .3f, .2f), "HONK! YOU GOT HIT!"); }
        Fx.Burst(p, new Color(1, .8f, .2f), 30);
        return true;
    }

    static void FindCars() {
        if (cars != null && (cars.Length == 0 || cars[0])) return;
        cars = System.Array.FindAll(FindObjectsOfType<Mover>(), m => m.name.StartsWith("CAR_"));
        foreach (var c in cars) CarStreaks(c);
    }
    // neon speed streaks behind the traffic
    static void CarStreaks(Mover car) {
        var parts = car.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return;
        var b = parts[0].bounds; foreach (var r in parts) b.Encapsulate(r.bounds);
        var across = Vector3.Cross(Vector3.up, car.offset.normalized);
        float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(across.x), 0, Mathf.Abs(across.z))));
        for (int i = -1; i <= 1; i++) {
            var go = new GameObject("Streak");
            go.transform.position = b.center + across * (i * half * .85f) + Vector3.up * (i == 0 ? b.extents.y * .6f : -b.extents.y * .3f);
            go.transform.SetParent(car.transform, true);
            var tr = go.AddComponent<TrailRenderer>();
            tr.material = new Material(Shader.Find("Sprites/Default"));
            tr.time = .5f; tr.startWidth = .25f; tr.endWidth = 0;
            tr.startColor = i == 0 ? new Color(1, 1, 1, .7f) : new Color(.2f, .9f, 1, .8f); tr.endColor = new Color(1, .2f, .7f, 0);
        }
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
