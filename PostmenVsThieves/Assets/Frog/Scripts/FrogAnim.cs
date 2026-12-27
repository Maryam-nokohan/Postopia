using UnityEngine;
// Plays idle / run / jump on one frog model (body or first-person arms).
public class FrogAnim : MonoBehaviour {
    Animation anim; string state = "";
    [System.NonSerialized] public bool busy; // a gadget animation has the hands
    public void Setup(AnimationClip idle, AnimationClip run, AnimationClip jump) {
        var animator = GetComponent<Animator>(); if (animator) animator.enabled = false;
        anim = GetComponent<Animation>(); if (!anim) anim = gameObject.AddComponent<Animation>();
        anim.playAutomatically = false;
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        anim.AddClip(idle, "idle"); anim["idle"].wrapMode = WrapMode.Loop;
        anim.AddClip(run, "run"); anim["run"].wrapMode = WrapMode.Loop;
        anim.AddClip(jump, "jump"); anim["jump"].wrapMode = WrapMode.ClampForever;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
        Set(0, true);
    }
    public void Set(float speed, bool grounded) {
        if (!anim) return;
        if (busy) { state = ""; return; }
        string next = !grounded ? "jump" : speed > .5f ? "run" : "idle";
        if (next == "run") anim["run"].speed = Mathf.Clamp(speed / 6f, .6f, 1.6f);
        if (next == state) return;
        if (next == "jump") anim["jump"].time = 0;
        anim.CrossFade(next, .12f); state = next;
    }
}
