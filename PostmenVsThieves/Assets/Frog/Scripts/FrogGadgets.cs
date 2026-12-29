using System.Collections;
using UnityEngine;
// First-person gadget animations: take out, hold, use, put away. Sits on the frog arms.
public class FrogGadgets : MonoBehaviour {
    public const string HandCan = "HandCan"; // the drink can, put in place of the bottle by FrogVisual
    Animation anim; FrogAnim movement; Player player; Transform rightProp, leftSide;
    Item held = Item.None; string family; bool busy; Vector3 rightHome;
    public bool Busy => busy;
    Transform can; Vector3 home; Quaternion homeTurn; float sip; // sip: 0 = held out, 1 = at the mouth

    public static bool Has(Item i) => Family(i) != null;
    static string Family(Item i) =>
        i == Item.Chips ? "ChipsPacket" : i == Item.StickyGum ? "StickyGum" : i == Item.FakeMare ? "FakeMare" : i == Item.Phone ? "Smartphone" : null;
    static string Prefix(string f) =>
        f == "ChipsPacket" ? "Item_Chips|FX_Smoke" : f == "StickyGum" ? "Item_Gum|FX_GumBlob" : f == "FakeMare" ? "Item_Bottle" : "Item_Phone|FX_Signal";

    public void Setup(Player owner, AnimationClip[] clips, Transform rightHand, Transform leftHand) {
        player = owner; movement = GetComponent<FrogAnim>(); anim = GetComponent<Animation>();
        rightProp = rightHand; leftSide = leftHand; if (rightProp) rightHome = rightProp.localPosition;
        foreach (var c in clips) {
            var n = c.name.Substring(c.name.LastIndexOf('|') + 1);
            if (n.StartsWith("FP_") || n.StartsWith("__")) continue;
            anim.AddClip(c, n);
            anim[n].wrapMode = n.EndsWith("Idle_Hold") || n.EndsWith("Loop") ? WrapMode.Loop : WrapMode.ClampForever;
        }
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == HandCan) can = t;
        home = transform.localPosition; homeTurn = transform.localRotation;
        Show(null);
    }
    // drinking: the clips only hold the can out, so the arms bring it up to the mouth and tip it
    void LateUpdate() {
        if (sip <= 0 || !can) return;
        transform.localPosition = home; transform.localRotation = homeTurn;
        var eye = player.GetComponentInChildren<Camera>().transform;
        float k = Mathf.SmoothStep(0, 1, sip);
        transform.RotateAround(can.position, eye.right, -45 * k);
        transform.position += (eye.TransformPoint(0, -.12f, .34f) - can.position) * k;
    }
    IEnumerator Sip(float to, float time) {
        for (float from = sip, t = 0; t < time; t += Time.deltaTime) { sip = Mathf.Lerp(from, to, t / time); yield return null; }
        sip = to;
        if (to == 0) { transform.localPosition = home; transform.localRotation = homeTurn; }
    }
    void Show(string f) {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) {
            if (!r.name.StartsWith("Item_") && !r.name.StartsWith("FX_")) continue;
            bool on = false;
            if (f != null) foreach (var p in Prefix(f).Split('|')) on |= r.name.StartsWith(p);
            r.enabled = on;
        }
        if (can) can.gameObject.SetActive(f == "FakeMare");
        // the gadget takes the right hand, so a carried drink moves to the left side
        if (rightProp && leftSide) rightProp.localPosition = f != null ? leftSide.localPosition : rightHome;
    }
    IEnumerator Play(string clip, float speed) {
        if (!anim[clip]) yield break;
        anim[clip].time = 0; anim[clip].speed = speed;
        anim.CrossFade(clip, .1f);
        yield return new WaitForSeconds(anim[clip].length / speed);
    }
    void Update() {
        if (busy || !player || !anim) return;
        if (player.Held != held) { StartCoroutine(Change(player.Held)); return; }
        if (held == Item.FakeMare && Input.GetKeyDown(KeyCode.F)) StartCoroutine(Inspect());
    }
    IEnumerator Change(Item next) {
        busy = true;
        if (family != null) yield return Play(family + "_Unequip", 1.4f);
        held = next; family = Family(next); Show(family);
        movement.busy = family != null;
        if (family != null) {
            yield return Play(family + "_Equip", 1.3f);
            anim.CrossFade(family + "_Idle_Hold", .12f);
        }
        busy = false;
    }
    IEnumerator Inspect() {
        busy = true;
        yield return Play("FakeMare_Inspect_Bottle", 1.2f);
        anim.CrossFade("FakeMare_Idle_Hold", .12f);
        busy = false;
    }
    public void Use(Item item) { if (Has(item)) { StopAllCoroutines(); StartCoroutine(UseRoutine(item)); } }
    IEnumerator UseRoutine(Item item) {
        busy = true; movement.busy = true; held = Item.None; family = Family(item); Show(family);
        // speeds are matched to Player.UseTime, so the effect happens when the hands do it
        if (item == Item.Chips) {
            yield return Play("ChipsPacket_Open_Packet", 1.6f);
            yield return Play("ChipsPacket_Smoke_Burst", 1.6f);
            yield return Play("ChipsPacket_Throw_or_Deploy", 1.6f); // no Unequip after this: it would mend the torn bag
        } else if (item == Item.StickyGum) {
            yield return Play("StickyGum_Open_Package", 1.6f);
            yield return Play("StickyGum_Take_Gum", 1.6f);
            yield return Play("StickyGum_Eat_Gum", 1.6f);
            // then Player.ThrowGum spits it out, with the throwing gesture
        } else if (item == Item.FakeMare) {
            if (anim["FakeMare_Equip"]) yield return Play("FakeMare_Equip", anim["FakeMare_Equip"].length / .5f); // half a second
            anim.CrossFade("FakeMare_Idle_Hold", .1f);
            yield return Sip(1, .35f);
            yield return new WaitForSeconds(.6f);
            yield return Sip(0, .25f); // then it is empty and gone
        } else {
            yield return Play("Smartphone_Activate_Screen", 1.4f);
            yield return Play("Smartphone_Signal_Jam", 1.4f);
            yield return Play("Smartphone_Deactivate", 1.6f);
            yield return Play("Smartphone_Unequip", 1.4f);
        }
        family = null; Show(null); movement.busy = false;
        while (player.Held == item) yield return null; // the server is a moment behind: don't take it out again
        busy = false;
    }

    // Unity imports these materials flat or too dark, so set them here.
    public static void Paint(GameObject model) {
        var skin = Resources.Load<Texture2D>("Frog/FrogHands_Painted");
        var jacket = Resources.Load<Texture2D>("Frog/frog_basecolor");
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.materials) {
                var n = m.name;
                if (n.StartsWith("Frog_Hand_Painted") && skin) { m.mainTexture = skin; m.color = Color.white; m.SetFloat("_Glossiness", .12f); }
                else if (n.StartsWith("tripo") && jacket) { m.mainTexture = jacket; m.color = Color.white; m.SetFloat("_Glossiness", .12f); }
                else if (n.StartsWith("ART_") && n.Length >= 10 && ColorUtility.TryParseHtmlString("#" + n.Substring(4, 6), out var c)) m.color = c;
                else if (n.StartsWith("FX_Smoke")) m.color = new Color(1, .68f, .12f);
                else if (n.StartsWith("FX_Gum")) m.color = new Color(1, .45f, .75f);
                else if (n.StartsWith("FX_Signal")) { m.color = Color.cyan; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.cyan * 1.5f); }
            }
    }
}
