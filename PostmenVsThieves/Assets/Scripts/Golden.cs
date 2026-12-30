using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
public enum Stat { None, Steal, Save, Bonked }
// The Golden Parcel (every 90 seconds) and the match story shown at the end.
public partial class Game {
    public const float GoldenEvery = 90;
    public NetworkVariable<bool> goldenOut = new();       // lying on the map, waiting
    public NetworkVariable<Vector3> goldenPos = new();
    double goldenNext; GameObject goldenProp; LineRenderer goldenBeam;
    public string matchStory = "";

    // ---------- golden parcel ----------
    public void PlaceGolden(Vector3 at) {
        if (!IsServer || !running.Value) return;
        goldenPos.Value = at; goldenOut.Value = true;
    }
    bool GoldenInPlay() => goldenOut.Value || FindObjectsOfType<Player>().Any(p =>
        (p.carrying.Value && p.parcel.Value == (int)Parcel.Golden) || (p.loose.Value && p.looseParcel.Value == (int)Parcel.Golden));
    void GoldenTick() {
        if (Now >= goldenNext && !GameMode.Tutorial) {
            goldenNext += GoldenEvery;
            if (!GoldenInPlay()) {
                int spot = Arena.NextDelivery();
                for (int i = 0; i < 8 && spot == target.Value; i++) spot = Arena.NextDelivery();
                PlaceGolden(Mark("Delivery_" + spot) + Vector3.up);
                GoldenClientRpc("A GOLDEN PARCEL APPEARED! 6 points for either side!");
            }
        }
        if (!goldenOut.Value) return;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.carrying.Value || p.Busy || p.Dizzy || Vector3.Distance(p.transform.position, goldenPos.Value) > 2.5f) continue;
            goldenOut.Value = false; p.TakeGolden();
            GoldenClientRpc($"{p.storyName} HAS THE GOLDEN PARCEL!");
            Note(3, p, $"{p.storyName} grabbed the Golden Parcel", Stat.None);
            break;
        }
    }
    [ClientRpc] void GoldenClientRpc(string words) {
        foreach (var p in FindObjectsOfType<Player>()) if (p.IsLocal) { p.Say(words); Sfx.Chime(p.transform.position); }
    }
    void GoldenVisual() {
        bool on = IsSpawned && goldenOut.Value;
        if (!on) {
            if (goldenProp) Destroy(goldenProp);
            if (goldenBeam) Destroy(goldenBeam.gameObject);
            return;
        }
        if (!goldenProp) goldenProp = Pv.Package(null, goldenPos.Value, 1.5f, (int)Parcel.Golden);
        if (!goldenBeam) goldenBeam = Beam();
        var at = goldenPos.Value + Vector3.up * (Mathf.Sin(Time.time * 3) * .2f);
        goldenProp.transform.position = at; goldenProp.transform.rotation = Quaternion.Euler(0, Time.time * 60, 0);
        goldenBeam.SetPosition(0, at); goldenBeam.SetPosition(1, at + Vector3.up * 40);
    }
    public static LineRenderer Beam() {
        var l = new GameObject("GoldenBeam").AddComponent<LineRenderer>();
        l.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        l.positionCount = 2; l.startWidth = .9f; l.endWidth = .3f;
        l.startColor = new Color(1, .82f, .15f, .85f); l.endColor = new Color(1, .82f, .15f, 0);
        return l;
    }

    // ---------- match story (server collects, everyone reads) ----------
    readonly List<(int weight, string line)> moments = new();
    readonly Dictionary<(Stat, string), int> tally = new();
    void StartStory() {
        moments.Clear(); tally.Clear(); goldenOut.Value = false; goldenNext = Now + Intro + GoldenEvery;
        StoryClientRpc("");
    }
    public void Note(int weight, Player who, string line, Stat stat) {
        if (!IsServer || !running.Value) return;
        if (stat != Stat.None && who) { var key = (stat, who.storyName); tally[key] = tally.TryGetValue(key, out var n) ? n + 1 : 1; }
        if (line == null) return;
        int t = Mathf.Max(0, (int)(matchSeconds - (endTime.Value - Now)));
        moments.Add((weight, $"{t / 60}:{t % 60:00}  {line}"));
    }
    string Award(Stat stat, string title) {
        var best = tally.Where(k => k.Key.Item1 == stat).OrderByDescending(k => k.Value).FirstOrDefault();
        return best.Value > 0 ? $"{title}: {best.Key.Item2} ({best.Value})\n" : "";
    }
    void SendStory() {
        var top = moments.OrderByDescending(m => m.weight).Take(5).Select(m => m.line).ToList();
        string text = top.Count == 0 ? "A very quiet day at the post office.\n" : string.Join("\n", top) + "\n";
        text += "\n" + Award(Stat.Steal, "Stickiest tongue") + Award(Stat.Save, "Best bird") + Award(Stat.Bonked, "Ate their own stones");
        StoryClientRpc(text);
    }
    [ClientRpc] void StoryClientRpc(string text) => matchStory = text;
}
