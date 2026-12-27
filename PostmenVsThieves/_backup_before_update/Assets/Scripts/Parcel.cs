using Unity.Netcode;
using UnityEngine;
// What you carry (drink, chips or both), delivery streaks, and throwing it to a teammate.
public enum Parcel { Drink, Chips, Combo }
public partial class Player {
    public NetworkVariable<int> parcel = new(), streak = new();
    public NetworkVariable<bool> relayed = new(); // thrown by a teammate: +1 point
    const float PassRange = 25, PassAim = 40, PassFlight = .55f, PassCooldown = 4;
    double passReady; GameObject chips;

    public static string ParcelName(int p) => p == (int)Parcel.Chips ? "CRISP CHIPS" : p == (int)Parcel.Combo ? "MARE COMBO" : Brands.Drink;
    public static int DeliveryPoints(int p) => p == (int)Parcel.Combo ? 3 : 2;
    public static int DeliveryCredits(int p) => p == (int)Parcel.Chips ? 45 : p == (int)Parcel.Combo ? 60 : 30;
    public static int StashPoints(int p) => p == (int)Parcel.Combo ? 4 : 3;
    float ParcelSpeed => !carrying.Value ? 1 : parcel.Value == (int)Parcel.Chips ? 1.08f : parcel.Value == (int)Parcel.Combo ? .88f : 1;

    public void PickUp() {
        float roll = Random.value;
        TakePackage((int)(roll < .5f ? Parcel.Drink : roll < .75f ? Parcel.Chips : Parcel.Combo), false);
        sips.Value = 0;
        TellClientRpc($"Picked up: {ParcelName(parcel.Value)}  (+{DeliveryPoints(parcel.Value)})");
    }
    void TakePackage(int what, bool thrown) { parcel.Value = what; relayed.Value = thrown; carrying.Value = true; }

    [ServerRpc] void PassServerRpc(Vector3 dir) {
        var g = Game.I;
        if (!carrying.Value || !g.running.Value || InTongueFight || struggle.Value || g.Now < passReady) return;
        Player mate = null; float best = PassAim;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this || p.IsPostman != IsPostman || p.carrying.Value || p.Dizzy || p.InTongueFight) continue;
            var to = p.transform.position - transform.position; float angle = Vector3.Angle(dir, to);
            if (angle >= best || to.magnitude > PassRange) continue;
            if (Physics.Linecast(transform.position + Vector3.up, p.transform.position + Vector3.up, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            mate = p; best = angle;
        }
        if (!mate) { TellClientRpc("No free teammate in your sights (25 m)."); return; }
        passReady = g.Now + PassCooldown; carrying.Value = false;
        PassClientRpc(transform.position + Vector3.up, mate.transform.position + Vector3.up, parcel.Value);
        StartCoroutine(Land(mate, parcel.Value));
    }
    System.Collections.IEnumerator Land(Player mate, int what) {
        yield return new WaitForSeconds(PassFlight);
        if (!Game.I || !Game.I.running.Value) yield break;
        if (mate && !mate.carrying.Value) { mate.TakePackage(what, true); mate.TellClientRpc("CATCH! Deliver it for +1 bonus."); }
        else if (!carrying.Value) TakePackage(what, false); // the catcher left or grabbed another one
    }
    [ClientRpc] void PassClientRpc(Vector3 a, Vector3 b, int what) {
        var o = Model(what == (int)Parcel.Chips ? "Chips" : "MareDrink", null, a, 2.5f);
        var f = o.AddComponent<Flight>(); f.from = a; f.to = b;
    }
    // other players see the package on the carrier's back
    GameObject packDrink, packChips, safeRing;
    void ShowBackpack() {
        if (box) box.SetActive(false);
        if (!packDrink) {
            packDrink = Model("MareDrink", transform, new Vector3(.12f, .25f, -.45f), 2);
            packChips = Model("Chips", transform, new Vector3(-.14f, .2f, -.45f), 1.6f);
            safeRing = Fx.Circle(transform, 1, .08f, new Color(.25f, .9f, .5f)).gameObject;
            safeRing.transform.localPosition = Vector3.down * .9f;
        }
        bool show = carrying.Value && !IsLocal;
        packDrink.SetActive(show && parcel.Value != (int)Parcel.Chips);
        packChips.SetActive(show && parcel.Value != (int)Parcel.Drink);
        safeRing.SetActive(Safe && !IsLocal); // green ring: can't be stoned, tongued or pecked
    }
    // the right things in your hand
    void ShowParcel() {
        if (!chips) chips = Model("Chips", hand, new Vector3(-.11f, -.13f, .02f), .7f);
        bool has = carrying.Value;
        can.SetActive(has && parcel.Value != (int)Parcel.Chips);
        chips.SetActive(has && parcel.Value != (int)Parcel.Drink);
    }
}
