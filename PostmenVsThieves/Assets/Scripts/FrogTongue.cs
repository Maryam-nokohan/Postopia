using UnityEngine;
// Plays the Blender "TongueShoot" animation (mouth gapes, tongue fires out) and aims it at the target.
[DefaultExecutionOrder(260)]
public class FrogTongue : MonoBehaviour {
    GameObject model; AnimationClip clip; Transform aim, shaft, tip, frog, head, body;
    Quaternion aimRest, fix = Quaternion.identity; Vector3 aimPos, aimAxis, end, shift; Vector3? from; int axis; float time, full = 1, rest = 1;

    public static FrogTongue Make() => new GameObject("FrogTongue").AddComponent<FrogTongue>();

    void Awake() {
        var prefab = Resources.Load<GameObject>("PvT/Anim/TongueShoot");
        clip = System.Array.Find(Resources.LoadAll<AnimationClip>("PvT/Anim/TongueShoot"), c => !c.name.StartsWith("__"));
        if (!prefab || !clip) { Debug.LogError("FrogTongue: Resources/PvT/Anim/TongueShoot is missing or has no animation."); return; }
        model = Instantiate(prefab, transform, false);
        var animator = model.GetComponent<Animator>(); if (animator) animator.enabled = false;
        clip.SampleAnimation(model, clip.length);
        Renderer cavity = null;
        foreach (var t in model.GetComponentsInChildren<Transform>()) {
            if (t.name == "Aim") aim = t; else if (t.name == "Shaft") shaft = t; else if (t.name == "Tip") tip = t;
            else if (t.name == "Cavity") cavity = t.GetComponent<Renderer>();
        }
        if (!aim || !shaft || !tip || !cavity) { Debug.LogError("FrogTongue: parts missing in TongueShoot.fbx"); model = null; return; }
        // measure the imported model, so the importer's axis choice doesn't matter
        var forward = (tip.position - aim.position).normalized;
        var down = Vector3.ProjectOnPlane(cavity.bounds.center - model.transform.position, forward);
        fix = Quaternion.Inverse(Quaternion.LookRotation(forward, -down.normalized));
        aimRest = aim.localRotation; aimPos = aim.localPosition; aimAxis = aim.InverseTransformDirection(forward);
        var d = shaft.InverseTransformDirection(forward);
        axis = Mathf.Abs(d.x) > .7f ? 0 : Mathf.Abs(d.y) > .7f ? 1 : 2;
        rest = shaft.localScale[axis]; full = Vector3.Distance(aim.position, tip.position);
    }

    // start == null means: come out of that frog's mouth
    public void Show(Transform owner, Vector3 worldShift, Vector3? start, Vector3 target, float seconds) {
        if (owner != frog) {
            frog = owner; head = body = null;
            var anim = owner.GetComponentInChildren<FrogAnim>();
            if (anim) {
                body = anim.transform.parent;
                foreach (var t in anim.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("Head")) head = t;
            }
        }
        shift = worldShift; from = start; end = target; time = seconds;
        gameObject.SetActive(true);
    }
    public void Hide() => gameObject.SetActive(false);

    void LateUpdate() {
        if (!model || !frog) return;
        bool mouth = !from.HasValue && head && body;
        float s = mouth ? (head.position.y - body.position.y) / 1.38f : 1; // model units: head bone at 1.38
        var forward = frog.forward;
        transform.position = mouth ? head.position + shift + (Vector3.up * .175f + forward * .328f) * s : (from ?? frog.position + shift + Vector3.up * .55f);
        transform.rotation = Quaternion.LookRotation(forward) * fix;
        transform.localScale = Vector3.one * s;
        aim.localRotation = aimRest; aim.localPosition = aimPos;
        clip.SampleAnimation(model, Mathf.Clamp(time, 0, clip.length));
        foreach (var r in model.GetComponentsInChildren<Renderer>()) if (r.name == "Cavity" || r.name.EndsWith("Lip")) r.enabled = mouth;
        if (from.HasValue) aim.position = from.Value;
        var to = end - aim.position;
        if (to.sqrMagnitude < .0001f) to = forward * .01f;
        aim.rotation = Quaternion.FromToRotation(aim.TransformDirection(aimAxis), to) * aim.rotation;
        var size = shaft.localScale;
        float k = size[axis] / rest; // how far out the Blender animation has the tongue
        float thin = from.HasValue ? .45f : 1; // slimmer in your own view
        size *= thin; size[axis] = k * to.magnitude / (full * s) * rest;
        shaft.localScale = size; tip.localScale *= thin;
        tip.position = aim.position + to * k;
    }
}
