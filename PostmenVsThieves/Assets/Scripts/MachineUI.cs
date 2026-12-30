using System.Collections.Generic;
using UnityEngine;

// A floating neon sign over every vending machine, drawn for the local player.
public partial class Player {
    void MachineHud(float W, float H) {
        var view = cam;
        foreach (var other in Camera.allCameras) if (other.name == "FPSCamera") view = other;
        var near = new List<(float d, ClawStation s, Vector3 top)>();
        foreach (var s in ClawStation.All) {
            if (!s || !s.body || !s.gameObject.activeInHierarchy) continue;
            var glow = s.GetComponent<MachineGlow>();
            if (!glow) glow = s.gameObject.AddComponent<MachineGlow>();
            bool mine = MyMachine(s);
            var at = Globe.Near(transform.position, s.body.position);
            glow.Set(at, mine);
            float d = Vector3.Distance(transform.position, at);
            // no text at all on the other team's machines
            if (!mine || d > 55) continue;
            near.Add((d, s, new Vector3(at.x, at.y + glow.Height + .9f, at.z)));
        }
        near.Sort((a, b) => b.d.CompareTo(a.d)); // nearest is drawn last, on top

        foreach (var (d, s, top) in near) {
            var p = view.WorldToScreenPoint(top);
            if (p.z <= 0) continue;
            float k = H / Screen.height;
            var c = new Vector2(p.x * k, (Screen.height - p.y) * k + Mathf.Sin(Time.time * 3 + top.x) * 6);
            if (c.x < -100 || c.x > W + 100 || c.y < -100 || c.y > H + 100) continue;
            c.y = Mathf.Max(c.y, 190); // stay on screen when you stand right under it

            bool mine = MyMachine(s), ready = mine && s.Ready && s.buyer == NetworkObjectId;
            float size = Mathf.Lerp(1, .55f, Mathf.InverseLerp(8, 45, d));
            string title = s.thieves ? "GADGETS" : "CLAW PRIZE";
            string note = !mine ? $"{d:0} m" : ready ? "TAKE IT!  [E]" : s.Busy ? "wait..." : s.InReach(transform.position) ? $"[E]  {s.Price} credits" : $"{s.Price} cr   {d:0} m";
            Color accent = !mine ? new Color(.6f, .45f, 1) : ready ? Cyan : Gold;
            float w = (mine ? 112 : 88) * size, h = (mine ? 44 : 34) * size;

            if (Painting) {
                CxBegin(W, H);
                SketchShape(new Vector2[] { c + new Vector2(-w, -h), c + new Vector2(w, -h), c + new Vector2(w, h), c + new Vector2(13, h),
                    c + new Vector2(0, h + 18 * size), c + new Vector2(-13, h), c + new Vector2(-w, h) },
                    new Color(.05f, .02f, .13f, .9f), accent, (int)(top.x + top.z));
                CxEnd();
            }
            Words(new Rect(c.x - w, c.y - h + 2, w * 2, h), title, Mathf.RoundToInt((mine ? 28 : 21) * size), Color.white);
            Words(new Rect(c.x - w, c.y - 2, w * 2, h), note, Mathf.RoundToInt((mine ? 24 : 18) * size), accent);
        }
    }
}

// Ring on the floor and a light beam, so a machine can be spotted from far away.
public class MachineGlow : MonoBehaviour {
    public float Height { get; private set; } = 2.4f;
    Transform art, ring;
    Material ringMat, beamMat;
    Texture2D[] rings;
    bool mine;

    void Awake() {
        var body = GetComponent<ClawStation>().body;
        float top = float.MinValue;
        foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) {
            if (r.name == "Sign") r.enabled = false; // the old floating name
            else top = Mathf.Max(top, r.bounds.max.y);
        }
        foreach (var text in GetComponentsInChildren<TextMesh>())
            if (text.name == "Sign") text.GetComponent<MeshRenderer>().enabled = false;
        if (top > float.MinValue) Height = Mathf.Clamp(top - body.position.y, 1.5f, 4.5f);

        rings = new[] { GoalMarker.Load("marker_0"), GoalMarker.Load("marker_1"), GoalMarker.Load("marker_2") };
        art = new GameObject("MachineGlow").transform;
        ring = GoalMarker.Quad(art, rings[0], 4, 4, true, out ringMat);
        var fade = new Texture2D(1, 32) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++) fade.SetPixel(0, y, new Color(1, 1, 1, .45f * (1 - y / 31f)));
        fade.Apply();
        var beam = GoalMarker.Quad(art, fade, 1, 9, false, out beamMat);
        beam.localPosition = Vector3.up * (Height + 4.5f);
    }
    public void Set(Vector3 at, bool yours) { art.position = at + Vector3.up * .12f; mine = yours; }
    void Update() {
        float t = Time.time;
        ringMat.mainTexture = rings[(int)(t * 8) % 3];
        var color = mine ? new Color(1, .8f, .15f) : new Color(.6f, .4f, 1, .6f);
        ringMat.color = color;
        beamMat.color = new Color(color.r, color.g, color.b, mine ? .7f + .3f * Mathf.Sin(t * 4) : .25f);
        ring.localRotation = Quaternion.Euler(0, -t * 30, 0);
        ring.localScale = Vector3.one * (mine ? 1 + .1f * Mathf.Sin(t * 4) : .85f);
        var cam = Camera.main;
        foreach (var c in Camera.allCameras) if (c.name == "FPSCamera") cam = c;
        if (!cam) return;
        var look = art.position - cam.transform.position; look.y = 0;
        if (look.sqrMagnitude > .01f) art.GetChild(1).rotation = Quaternion.LookRotation(look);
    }
    void OnDestroy() { if (art) Destroy(art.gameObject); }
}
