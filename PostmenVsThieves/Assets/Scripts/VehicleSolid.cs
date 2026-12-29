using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Anything big that is moving (cars, buses, the train) pushes and throws the local player.
// It looks for movement itself, so object names and movement scripts don't matter.
// Creates itself; nothing to add in the scene.
public class VehicleSolid : MonoBehaviour {
    class Part { public Renderer r; public Transform group; public Vector3 last; }
    readonly List<Part> moving = new();
    readonly Dictionary<Transform, (Bounds bounds, Vector3 travel)> groups = new();
    Player me;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() => DontDestroyOnLoad(new GameObject("Solid Vehicles", typeof(VehicleSolid)));

    IEnumerator Start() {
        while (true) {
            me = Player.LocalForFx();
            if (!me) { yield return new WaitForSeconds(1); continue; }
            // look twice: whatever changed place in between is moving
            var all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var before = new Vector3[all.Length];
            for (int i = 0; i < all.Length; i++) before[i] = all[i].bounds.center;
            yield return new WaitForSeconds(.25f);
            moving.Clear();
            var names = new HashSet<string>();
            for (int i = 0; i < all.Length; i++) {
                var r = all[i];
                if (!r || r is TrailRenderer || r is LineRenderer || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                float moved = (b.center - before[i]).magnitude;
                if (moved < .3f || moved > 30 || Mathf.Max(b.size.x, b.size.z) < 1.5f || r.GetComponentInParent<Player>()) continue;
                var mover = r.GetComponentInParent<Mover>();
                var group = mover ? mover.transform : r.transform;
                moving.Add(new Part { r = r, group = group, last = b.center });
                names.Add(group.name);
            }
            Debug.Log($"Solid vehicles: {string.Join(", ", names)} ({moving.Count} parts)");
            yield return new WaitForSeconds(4);
        }
    }

    void LateUpdate() {
        if (!me || Time.deltaTime <= 0) return;
        var p = me.transform.position;
        groups.Clear();
        var touched = new HashSet<Transform>();
        foreach (var part in moving) {
            if (!part.r) continue;
            var b = part.r.bounds;
            var step = b.center - part.last; part.last = b.center;
            step.y = 0;
            if (step.magnitude > 10) continue; // it jumped, it didn't drive
            var travel = step / Time.deltaTime;
            if (groups.TryGetValue(part.group, out var g)) { g.bounds.Encapsulate(b); if (travel.sqrMagnitude > g.travel.sqrMagnitude) g.travel = travel; }
            else g = (b, travel);
            groups[part.group] = g;

            b.center += Globe.Near(p, b.center) - b.center; // the map loops
            if (p.y - 1 > b.max.y - .4f || p.y + 1 < b.min.y) continue; // jumping over it, riding it, or below it
            if (p.x > b.min.x - .5f && p.x < b.max.x + .5f && p.z > b.min.z - .5f && p.z < b.max.z + .5f) touched.Add(part.group);
        }
        foreach (var group in touched) {
            var (b, travel) = groups[group];
            if (travel.magnitude < .5f) continue;
            me.HitByVehicle(b, travel.normalized, group.name);
        }
    }
}

public partial class Player {
    public void HitByVehicle(Bounds b, Vector3 travel, string what) {
        if (!cc || !cc.enabled) return;
        var centre = Globe.Near(transform.position, b.center);
        var side = Vector3.Cross(Vector3.up, travel).normalized;
        var from = transform.position - centre;
        if (Vector3.Dot(from, side) < 0) side = -side;
        // step clear of its side at once, so it can't drive through you
        float half = Mathf.Abs(side.x) * b.extents.x + Mathf.Abs(side.z) * b.extents.z;
        float outBy = half + .6f - Vector3.Dot(from, side);
        if (outBy > 0) cc.Move(side * outBy);

        if (Time.time <= carSafeUntil) return;
        knock = (travel * .6f + side).normalized * CarKnock; vy = CarLift; carSafeUntil = Time.time + .8f;
        Flash(new Color(1, .3f, .2f), "HONK! YOU GOT HIT!");
        Fx.Burst(transform.position, new Color(1, .8f, .2f), 30);
        Debug.Log($"Hit by {what}");
    }
}
