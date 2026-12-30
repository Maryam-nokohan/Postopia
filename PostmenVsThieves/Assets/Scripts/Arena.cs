using UnityEngine;
// Small map: a compact play area around the Post Office. The server picks it; every computer applies it.
public static class Arena {
    static readonly int[] Deliveries = { 0, 2, 3 };       // the three closest to the Post Office
    const float MinX = -145, MaxX = 50, MinZ = -115, MaxZ = 170;

    public static bool Small => Game.I && Game.I.smallMap.Value;

    public static int NextDelivery() => Small ? Deliveries[Random.Range(0, Deliveries.Length)] : Zones.NextDelivery();

    // how far to push a player back inside the area (town only: portals still lead downtown and to The Sink)
    public static Vector3 Correction(Vector3 p) {
        if (!Small || !Zones.Town(p)) return Vector3.zero;
        return new Vector3(Mathf.Clamp(p.x, MinX, MaxX) - p.x, 0, Mathf.Clamp(p.z, MinZ, MaxZ) - p.z);
    }

    // moves the thief Garage and start next to the middle of the area, and back again
    static Vector3 garage, start; static bool moved;
    public static void Apply(bool small) {
        if (small == moved || !GameObject.Find("Garage")) return;
        var g = GameObject.Find("Garage").transform; var s = GameObject.Find("ThiefSpawn").transform;
        if (small) {
            garage = g.position; start = s.position;
            var spot = GameObject.Find("ExitReturn").transform.position; // open street, known to be walkable
            g.position = spot + Vector3.up; s.position = spot;
        } else { g.position = garage; s.position = start; }
        moved = small;
    }
}
