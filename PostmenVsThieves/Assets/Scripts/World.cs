using System.Collections.Generic;
using UnityEngine;
// The looping map lives in your Globe.cs. These helpers only pass through to it,
// so arrows, stones, tongue and peck measure the short way across an edge.
public static class World {
    public static Vector3 Eye; // where your camera is
    public static Vector3 Wrap(Vector3 p) => Globe.Wrap(p);
    public static Vector3 Near(Vector3 from, Vector3 to) => Globe.Near(from, to);
    public static Vector3 Delta(Vector3 from, Vector3 to) => Globe.Near(from, to) - from;
    public static float Distance(Vector3 a, Vector3 b) => Delta(a, b).magnitude;
}

public partial class Player {
    static bool hooked;
    static void HookCamera() {
        if (hooked) return;
        hooked = true;
        Camera.onPreCull += ShowAcross; Camera.onPostRender += PutBack;
    }
    void Start() => HookCamera();

    // Players and cars across an edge are drawn on your side of it for this one picture, then put back.
    static readonly List<(Transform, Vector3)> shifted = new();
    static Player[] players; static Mover[] traffic; static float nextLook;
    static void ShowAcross(Camera c) {
        if (c.name != "FPSCamera") return;
        World.Eye = c.transform.position;
        if (!Globe.On) return;
        if (Time.time >= nextLook || players == null) {
            nextLook = Time.time + .5f;
            players = Object.FindObjectsOfType<Player>(); traffic = Object.FindObjectsOfType<Mover>();
        }
        foreach (var p in players) if (p && !p.IsLocal) Shift(p.transform);
        foreach (var m in traffic) if (m) Shift(m.transform);
    }
    static void Shift(Transform t) {
        var at = t.position; var near = World.Near(World.Eye, at);
        if ((near - at).sqrMagnitude < 1) return;
        shifted.Add((t, at)); t.position = near;
    }
    static void PutBack(Camera c) {
        foreach (var (t, at) in shifted) if (t) t.position = at;
        shifted.Clear();
    }
}



