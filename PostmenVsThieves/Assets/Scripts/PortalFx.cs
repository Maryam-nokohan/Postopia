using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
// Swirling rings, sparks and light for the random portal and the way back to the town.
public class PortalFx : MonoBehaviour {
    Transform portal, exit; float nextSpark; Game hidden;
    static readonly Color Violet = new(.7f, .2f, 1), Pink = new(1, .2f, .8f);
    internal static Transform Make(string name) {
        var t = new GameObject(name).transform;
        for (int i = 0; i < 5; i++) {
            var ring = Fx.Circle(t, 2.2f - i * .4f, .14f - i * .018f, i % 2 == 0 ? Violet : Pink);
            ring.transform.localPosition = Vector3.up * i * .22f;
        }
        var l = t.gameObject.AddComponent<Light>(); l.type = LightType.Point; l.color = Violet; l.range = 12; l.intensity = 3;
        return t;
    }
    const float WarnSeconds = 3; // how long the warning light blinks before the portal opens
    static readonly Color Amber = new(1, .7f, 0);
    Transform warn; Light warnLight; float warnedAt; bool wasWarning;
    void Start() {
        portal = Make("PortalFx"); exit = Make("ExitFx");
        warn = new GameObject("PortalWarning").transform;
        Fx.Circle(warn, 2.2f, .18f, Amber); Fx.Circle(warn, 1.1f, .12f, Amber);
        var bulb = new GameObject("Light"); bulb.transform.SetParent(warn, false); bulb.transform.localPosition = Vector3.up * 1.5f;
        warnLight = bulb.AddComponent<Light>(); warnLight.type = LightType.Point; warnLight.color = Amber; warnLight.range = 16;
        warn.gameObject.SetActive(false);
    }
    void Warning(Game g) {
        bool on = g && g.portalWarn.Value;
        warn.gameObject.SetActive(on);
        if (on && !wasWarning) {
            warnedAt = Time.time;
            foreach (var p in FindObjectsOfType<Player>())
                if (p.IsLocal && Vector3.Distance(p.transform.position, g.portalPos.Value) < 10) p.Say("WARNING! A portal is opening near you!");
        }
        wasWarning = on;
        if (!on) return;
        float t = Time.time - warnedAt;
        bool lit = Mathf.Repeat(t * (2 + t), 1) < .6f; // blinks faster and faster
        warn.position = g.portalPos.Value + Vector3.up * .15f;
        warnLight.intensity = lit ? 8 : 1;
        warn.localScale = Vector3.one * (lit ? 1 : .85f);
    }
    internal static void Spin(Transform t) {
        for (int i = 0; i < t.childCount; i++) {
            var c = t.GetChild(i);
            c.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2 + i) * 9, Time.time * (60 + i * 30), 0);
            c.localScale = Vector3.one * (1 + Mathf.Sin(Time.time * 5 - i) * .08f);
        }
    }
    float nextOpen = -1, openAt, closeAt; bool open, warning; Vector3 spot;
    // Server: overrides Game's portal timing. Rare, and a few metres ahead of one player.
    void LateUpdate() {
        var g = Game.I;
        if (!g || !g.IsServer) return;
        if (GameMode.Tutorial) return; // the coach decides when you travel
        if (!g.running.Value) { open = warning = false; nextOpen = -1; g.portalOn.Value = g.portalWarn.Value = false; due.Clear(); return; }
        if (nextOpen < 0) nextOpen = Time.time + Random.Range(35, 55);
        if (open && Time.time > closeAt) { open = false; nextOpen = Time.time + Random.Range(45, 75); }
        if (warning && Time.time > openAt) { warning = false; open = true; closeAt = Time.time + 6; }
        if (!open && !warning && Time.time > nextOpen) {
            var all = System.Array.FindAll(FindObjectsOfType<Player>(), x => !x.IsBot && Zones.Town(x.transform.position));
            var p = all.Length > 0 ? all[Random.Range(0, all.Length)] : null;
            const int solid = ~(1 << 2);
            if (p) {
                var chest = p.transform.position; var dir = p.transform.forward;
                if (!Physics.Raycast(chest, dir, 4.5f, solid, QueryTriggerInteraction.Ignore)
                    && Physics.Raycast(chest + dir * 4, Vector3.down, out var floor, 4, solid, QueryTriggerInteraction.Ignore)) {
                    warning = true; openAt = Time.time + WarnSeconds; spot = floor.point + Vector3.up * .05f;
                }
            }
            if (!warning) nextOpen = Time.time + 3;
        }
        g.portalPos.Value = spot; g.portalOn.Value = open; g.portalWarn.Value = warning;
        Surprise(g);
    }
    // ---------- the surprise portal: exactly once per match for every human player ----------
    const float SurpriseFrom = 20, SurpriseTo = 100; // seconds after the intro (or after joining)
    readonly Dictionary<ulong, float> due = new(); // when each player gets it; -1 = already had it
    void Surprise(Game g) {
        float played = g.matchSeconds - (float)(g.endTime.Value - g.Now);
        if (played < 0 || open || warning) return; // not during the intro or a normal portal
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.IsBot || !p.IsSpawned) continue;
            if (!due.TryGetValue(p.NetworkObjectId, out var when)) due[p.NetworkObjectId] = when = played + Random.Range(SurpriseFrom, SurpriseTo);
            if (when < 0 || played < when || !Zones.Town(p.transform.position)) continue; // already away: wait
            due[p.NetworkObjectId] = -1;
            p.AmbushClientRpc();
        }
    }
    // a portal that snaps open with no warning, then disappears by itself
    public static void Flash(Vector3 at) { Sound.At("portal_ambush", at);
        var t = Make("SurprisePortal");
        t.position = at + Vector3.up * .15f;
        t.gameObject.AddComponent<SurprisePortal>();
        var ps = Fx.Particles(t.position, Violet, .3f, 3, 1.2f, 1.8f);
        ps.Emit(60); Destroy(ps.gameObject, 2);
    }
    static string LocalPlace() { foreach (var p in FindObjectsOfType<Player>()) if (p.IsLocal) return Zones.Exit(p.transform.position); return null; }
    void Update() {
        var g = Game.I;
        Warning(g);
        bool open = g && g.portalOn.Value;
        portal.gameObject.SetActive(open); exit.gameObject.SetActive(g);
        if (!g) return;
        if (hidden != g) { // replace the plain placeholder disc made by Game
            var disc = typeof(Game).GetField("portal", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(g) as GameObject;
            if (disc && disc.TryGetComponent<Renderer>(out var r)) { r.enabled = false; hidden = g; }
        }
        if (open) { portal.position = g.portalPos.Value + Vector3.up * .15f; Spin(portal); }
        exit.position = Game.Mark(LocalPlace() ?? "UndergroundExit") + Vector3.down * .8f; Spin(exit);
        if (Time.time < nextSpark) return;
        nextSpark = Time.time + .4f;
        foreach (var t in new[] { portal, exit })
            if (t.gameObject.activeSelf) {
                var ps = Fx.Particles(t.position, Violet, .25f, 1.5f, 1.2f, 1.8f);
                var m = ps.main; m.gravityModifier = -.3f; ps.Emit(14); Destroy(ps.gameObject, 2);
            }
    }
}
public class SurprisePortal : MonoBehaviour {
    void Start() { Destroy(gameObject, 2.5f); }
    void Update() { PortalFx.Spin(transform); }
}
