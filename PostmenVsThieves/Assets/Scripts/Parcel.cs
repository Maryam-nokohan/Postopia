using Unity.Netcode;
using UnityEngine;
// What you carry (drink, chips or both), delivery streaks, and throwing it to a teammate.
public enum Parcel { Drink, Chips, Combo, Golden }
public partial class Player {
    public NetworkVariable<int> parcel = new(), streak = new();
    public NetworkVariable<bool> relayed = new(); // thrown by a teammate: +1 point
    const float PassRange = 25, PassAim = 40, PassFlight = .55f, PassCooldown = 4;
    double passReady;

    public static string ParcelName(int p) => p == (int)Parcel.Golden ? "GOLDEN PARCEL" : p == (int)Parcel.Chips ? "CRISP CHIPS" : p == (int)Parcel.Combo ? "MARE COMBO" : Brands.Drink;
    public static int DeliveryPoints(int p) => p == (int)Parcel.Golden ? 6 : p == (int)Parcel.Combo ? 3 : 2;
    public static int DeliveryCredits(int p) => p == (int)Parcel.Golden ? 80 : p == (int)Parcel.Chips ? 45 : p == (int)Parcel.Combo ? 60 : 30;
    public static int StashPoints(int p) => p == (int)Parcel.Golden ? 6 : p == (int)Parcel.Combo ? 5 : 4;
    float ParcelSpeed => !carrying.Value ? 1 : parcel.Value == (int)Parcel.Chips ? 1.08f : parcel.Value == (int)Parcel.Combo ? .88f : parcel.Value == (int)Parcel.Golden ? .92f : 1;

    [System.NonSerialized] public string storyName = "Someone"; // server: name used in the match story
    LineRenderer carryBeam;
    public void TakeGolden() { sips.Value = 0; TakePackage((int)Parcel.Golden, false); Gesture(Act.Catch); }
    void CarryBeam() { // everyone can see who has the gold
        bool on = IsSpawned && carrying.Value && parcel.Value == (int)Parcel.Golden && !IsLocal;
        if (!on) { if (carryBeam) Destroy(carryBeam.gameObject); return; }
        if (!carryBeam) carryBeam = Game.Beam();
        carryBeam.SetPosition(0, transform.position + Vector3.up * 1.6f); carryBeam.SetPosition(1, transform.position + Vector3.up * 30);
    }

    public void PickUp() {
        float roll = Random.value;
        TakePackage((int)(roll < .5f ? Parcel.Drink : roll < .75f ? Parcel.Chips : Parcel.Combo), false);
        sips.Value = 0;
        TellClientRpc($"Picked up: {ParcelName(parcel.Value)}  (+{DeliveryPoints(parcel.Value)})");
    }
    void TakePackage(int what, bool thrown) { parcel.Value = what; relayed.Value = thrown; carrying.Value = true; }

    [ServerRpc] void PassServerRpc(Vector3 dir) {
        var g = Game.I;
        if (IsPostman || !carrying.Value || !g.running.Value || InTongueFight || struggle.Value || g.Now < passReady) return;
        Player mate = null; float best = PassAim;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this || p.IsPostman != IsPostman || p.carrying.Value || p.Dizzy || p.InTongueFight) continue;
            var to = p.transform.position - transform.position; float angle = Vector3.Angle(dir, to);
            if (angle >= best || to.magnitude > PassRange) continue;
            if (Physics.Linecast(transform.position + Vector3.up, p.transform.position + Vector3.up, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            mate = p; best = angle;
        }
        if (!mate) { TellClientRpc("No free teammate in your sights (25 m)."); return; }
        passReady = g.Now + PassCooldown; carrying.Value = false; Gesture(Act.Throw);
        PassClientRpc(transform.position + Vector3.up, mate.transform.position + Vector3.up, parcel.Value);
        StartCoroutine(Land(mate, parcel.Value));
    }
    System.Collections.IEnumerator Land(Player mate, int what) {
        yield return new WaitForSeconds(PassFlight);
        if (!Game.I || !Game.I.running.Value) yield break;
        if (mate && !mate.carrying.Value) { mate.TakePackage(what, true); mate.Gesture(Act.Catch); mate.TellClientRpc("CATCH! Deliver it for +1 bonus."); }
        else if (!carrying.Value) TakePackage(what, false); // the catcher left or grabbed another one
    }
    [ClientRpc] void PassClientRpc(Vector3 a, Vector3 b, int what) { Sound.At("package_throw", a);
        var o = Model(what == (int)Parcel.Chips ? "Chips" : "MareDrink", null, a, 2.5f);
        var f = o.AddComponent<Flight>(); f.from = a; f.to = b;
    }
    GameObject safeRing; // the boxes themselves are drawn by ShowParcel and ShowBackpack in ScreenFx.cs
}
