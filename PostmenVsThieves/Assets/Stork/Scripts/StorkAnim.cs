using UnityEngine;
// Plays the stork's Legacy clips (whole body or first-person arms) and puts things in its hands.
// It only watches the player: the lunge, movement and hits stay in the gameplay scripts.
public class StorkAnim : MonoBehaviour {
    // how a box and a small item sit on their sockets, in metres (right, up, forward)
    static readonly Vector3 BodyBox = new(0, -.08f, .02f), ArmsBox = new(0, -.07f, .02f);
    const float BodyBoxWidth = .4f, ArmsBoxWidth = .3f, BodyItem = 1.3f, ArmsItem = 1;
    const float PeckLength = .65f; // the clip is as long as the lunge: wind-up + dash

    public static readonly Quaternion Upright = Quaternion.Euler(90, 0, 0); // the sockets point up along their own forward axis
    [System.NonSerialized] public float raise; // 0 to 1: brings the first-person hands up to the mouth

    Animation anim; Player player; Transform view, parcelSocket, itemSocket; bool firstPerson;
    float neckFrom = -1;
    string state = ""; float boxGrip, itemGrip, looseUntil;

    public void Setup(Player owner, Transform frame, bool local) {
        player = owner; view = frame; firstPerson = local;
        anim = GetComponent<Animation>();
        anim.playAutomatically = false; anim.Stop();
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        foreach (AnimationState s in anim) s.wrapMode = s.name == "Jump" || s.name == "Peck" || s.name == "NeckStretch" ? WrapMode.ClampForever : WrapMode.Loop;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
        parcelSocket = Bone("ParcelSocket"); itemSocket = Bone("SmallItemSocket");
        // jumping or pecking must not shake the load out of the hands, so these keep the arms in place
        Grip("Carry_Idle", "BoxGrip", "Left", "Right"); Grip("OneHand_Idle", "ItemGrip", "Right");
        Set(0, true);
    }
    Transform Bone(string end) {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith(end)) return t;
        return null;
    }
    void Grip(string clip, string name, params string[] sides) {
        anim.AddClip(anim[clip].clip, name);
        var s = anim[name]; s.layer = 1; s.wrapMode = WrapMode.Loop; s.weight = 0; s.enabled = false;
        foreach (var side in sides) { var arm = Bone(side + "Shoulder"); s.AddMixingTransform(arm ? arm : Bone(side + "Arm")); }
    }

    public void Set(float speed, bool grounded) {
        if (!anim) return;
        bool box = player && player.ShowsBox, item = player && player.ShowsItem, moving = speed > .5f;
        float lunge = player ? player.LungeAge : 99;
        string load = box ? "Carry_" : item ? "OneHand_" : "";
        bool neck = player && player.NeckOut; // neck snatch holds the peck at full stretch
        if (!neck) neckFrom = -1; else if (neckFrom < 0) neckFrom = Time.time;
        bool clips = anim["NeckStretch"] != null && anim["Tug"] != null;
        anim["Peck"].speed = neck && !clips ? 0 : 1;
        string next = neck && clips ? (Time.time - neckFrom < .22f ? "NeckStretch" : "Tug")
            : neck || (lunge >= 0 && lunge < PeckLength) ? "Peck" : !grounded ? "Jump"
            : moving ? (load == "" ? "Run" : load + "Sprint") : load + "Idle";
        if (moving && next != "Peck" && next != "Jump") anim[next].speed = Mathf.Clamp(speed / 6f, .6f, 1.6f);
        if (next != state) {
            if (next == "Peck") anim[next].time = neck ? .35f : lunge;
            else if (next == "Jump" || next == "NeckStretch" || next == "Tug") anim[next].time = 0;
            else if (Strides(next) && Strides(state)) anim[next].normalizedTime = anim[state].normalizedTime; // keep the feet in step
            anim.CrossFade(next, next == "Peck" ? .06f : .15f); state = next;
        }
        if (firstPerson) transform.localPosition = new Vector3(-.1f, .07f, -.04f) * raise;
        if (state == "Jump" || state == "Peck") looseUntil = Time.time + .25f; // hold on until the landing has blended in
        bool loose = Time.time < looseUntil;
        Blend("BoxGrip", ref boxGrip, loose && box); Blend("ItemGrip", ref itemGrip, loose && item);
    }
    static bool Strides(string s) => s == "Run" || s.EndsWith("Sprint");
    void Blend(string name, ref float weight, bool on) {
        weight = Mathf.MoveTowards(weight, on ? 1 : 0, Time.deltaTime * (on ? 20 : 8));
        anim[name].enabled = weight > 0; anim[name].weight = weight;
    }

    // ---------- things in the hands ----------
    public void HoldBox(GameObject box) {
        var h = Hold(box, parcelSocket, firstPerson ? ArmsBoxWidth : BodyBoxWidth, firstPerson ? ArmsBox : BodyBox);
        h.level = view; h.turn = firstPerson ? Quaternion.Euler(-14, 180, 0) : Quaternion.identity;
    }
    public HeldBox HoldItem(GameObject item) {
        var middle = Vector3.zero; bool any = false; Bounds b = default;
        foreach (var r in item.GetComponentsInChildren<Renderer>()) { if (!r.enabled) continue; if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
        if (any) middle = item.transform.InverseTransformPoint(b.center); // hold it round the middle
        var h = Hold(item, itemSocket, item.transform.lossyScale.x * (firstPerson ? ArmsItem : BodyItem), Vector3.zero);
        h.turn = Upright * Quaternion.Euler(0, 180, 0); h.middle = middle;
        return h;
    }
    HeldBox Hold(GameObject o, Transform socket, float size, Vector3 offset) {
        if (firstPerson) foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer; // drawn with the arms
        o.transform.SetParent(socket, false);
        var h = o.AddComponent<HeldBox>(); h.socket = socket; h.size = size; h.offset = offset;
        return h;
    }
}
