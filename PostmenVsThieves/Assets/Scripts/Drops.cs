using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
// Every postman has their own delivery address, and no two postmen ever share one.
public partial class Player {
    public NetworkVariable<int> drop = new(); // the server picks it: Delivery_0..3
}
public partial class Game {
    const int Drops = 4; // Delivery_0..3 are in the town. 4..7 are downtown, where nobody can walk

    static List<Player> Postmen() => FindObjectsOfType<Player>().Where(p => p.IsPostman).ToList();
    static List<int> Shuffled() => Enumerable.Range(0, Drops).OrderBy(_ => Random.value).ToList();

    // the start of a match: one each (a team is never bigger than four)
    void DealDrops() {
        var spots = Shuffled(); int i = 0;
        foreach (var p in Postmen()) p.drop.Value = spots[i++ % Drops];
    }
    // after a delivery: somewhere new that no teammate has
    void NewDrop(Player p) {
        var others = Postmen().Where(o => o != p).ToList();
        int old = p.drop.Value;
        var free = Shuffled().Where(d => d != old && others.All(o => o.drop.Value != d)).ToList();
        if (free.Count > 0) { p.drop.Value = free[0]; return; }
        // four postmen use all four: trade with a teammate who isn't on the way yet
        var idle = others.Where(o => !o.carrying.Value && o.drop.Value != old).OrderBy(_ => Random.value).FirstOrDefault();
        if (!idle) return; // everyone else is already delivering, so keep this one
        p.drop.Value = idle.drop.Value; idle.drop.Value = old;
    }
    // the golden parcel appears where no postman is heading, if there is such a place
    int GoldenSpot() {
        var spots = Shuffled(); var busy = Postmen().Select(p => p.drop.Value).ToList();
        int free = spots.FindIndex(d => !busy.Contains(d));
        return spots[Mathf.Max(0, free)];
    }
}
