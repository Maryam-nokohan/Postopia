using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Listens to the game's synced values and plays sounds when they change.
// Every computer runs this for itself, so it adds no network traffic.
public class SoundWatch : MonoBehaviour {
    class Seen {
        public bool ready, carrying, dizzy, sticky, shield, loose, posse, struggle, licking;
        public long tongued = -1; public int punches, stunned, cue = -1, credits;
        public Vector3 spot; public float walked;
    }
    readonly Dictionary<Player, Seen> seen = new();
    Player[] players = new Player[0]; Mover[] cars; AudioSource[] engines;
    Player me; float nextFind;
    bool running, rush, warn, portal, jammed, tracked, counted;
    int posts, thefts, delivered, tick;

    void Update() {
        var g = Game.I;
        bool live = g && g.IsSpawned;
        if (Time.unscaledTime >= nextFind) {
            nextFind = Time.unscaledTime + .3f;
            players = live ? FindObjectsOfType<Player>() : new Player[0];
            me = System.Array.Find(players, p => p && p.IsSpawned && p.IsLocal);
            var gone = new List<Player>();
            foreach (var p in seen.Keys) if (!p) gone.Add(p);
            foreach (var p in gone) seen.Remove(p);
        }
        var view = me ? me.transform : LobbyStage.View ? LobbyStage.View.transform : Camera.main ? Camera.main.transform : null;
        Sound.Ears(view);

        if (SceneManager.GetActiveScene().name == "MainMenu") { Sound.Music("menu"); running = counted = false; return; }
        if (!live) return;
        Match(g);
        if (!me) return;
        Mine(g);
        foreach (var p in players) if (p && p.IsSpawned) Watch(p, g);
        if (g.running.Value) Engines();
    }

    void Match(Game g) {
        bool run = g.running.Value;
        if (g.inLobby.Value) { Sound.Music("lobby"); counted = false; }
        else if (run) Sound.Music(g.Rush ? "rush" : "match");

        if (run && !running) { Sound.Play("match_start"); posts = g.postScore.Value; thefts = g.thiefScore.Value; delivered = g.deliveries.Value; counted = true; }
        if (!run && running && counted && !g.inLobby.Value && me) {
            int mine = me.IsPostman ? g.postScore.Value : g.thiefScore.Value, theirs = me.IsPostman ? g.thiefScore.Value : g.postScore.Value;
            Sound.Music(mine > theirs ? "win" : mine < theirs ? "lose" : "draw");
        }
        running = run;

        bool r = g.Rush;
        if (r && !rush) Sound.Play("rush_start");
        rush = r;
        if (run) {
            int left = Mathf.CeilToInt((float)(g.endTime.Value - g.Now));
            if (left <= 10 && left > 0 && left != tick) Sound.Play("countdown_tick");
            tick = left;
            if (g.deliveries.Value > delivered) Sound.Play(me && !me.IsPostman && Sound.Has("delivery_enemy") ? "delivery_enemy" : "delivery_done");
            if (g.thiefScore.Value > thefts) Sound.Play("stash_done");
            posts = g.postScore.Value; thefts = g.thiefScore.Value; delivered = g.deliveries.Value;
        }

        var at = g.portalPos.Value;
        if (g.portalWarn.Value && !warn) Sound.At("portal_warning", at);
        if (g.portalOn.Value && !portal) Sound.At("portal_open", at);
        if (g.portalOn.Value) Sound.Keep("portal_loop", at);
        warn = g.portalWarn.Value; portal = g.portalOn.Value;
    }

    // things only the person at this computer should hear
    void Mine(Game g) {
        bool jam = me.IsPostman && g.jamUntil.Value > g.Now;
        if (jam && !jammed) Sound.Play("hacked");
        if (!jam && jammed && g.running.Value) Sound.Play("signal_restored");
        if (jam) Sound.Keep("hacked_loop");
        jammed = jam;
        bool trace = me.IsPostman && me.trackUntil.Value > g.Now;
        if (trace && !tracked) Sound.Play("trace_complete");
        tracked = trace;
        if (g.running.Value) Sound.Keep(me.transform.position.y < -5 ? "ambient_underground" : "ambient_city");
    }

    void Watch(Player p, Game g) {
        if (!seen.TryGetValue(p, out var s)) seen[p] = s = new Seen { spot = p.transform.position };
        bool mine = p == me;
        Vector3 at = p.transform.position;
        void Cue(string id) { if (mine) Sound.Play(id); else Sound.At(id, at); }

        bool carrying = p.carrying.Value, dizzy = p.Dizzy, sticky = p.stickyUntil.Value > g.Now, shield = p.Shielded,
             loose = p.loose.Value, posse = p.posse.Value, struggle = p.struggle.Value, licking = p.licking.Value >= 0;
        long tongued = p.tonguedBy.Value;
        int punches = p.punches.Value, stunned = p.cowStunned.Value, cue = p.cue.Value, credits = p.credits.Value;

        if (s.ready && g.running.Value) {
            if (carrying && !s.carrying && !Sound.Recently("package_catch")) Cue("package_pickup");
            if (loose && !s.loose) { Cue("peck_hit"); Cue("package_lost"); }
            if (dizzy && !s.dizzy) Cue("dizzy");
            if (sticky && !s.sticky) Cue("gum_stuck");
            if (shield != s.shield) Cue(shield ? "bubble_shield" : "bubble_pop");
            if (tongued >= 0 && s.tongued < 0) Cue("tongue_attach");
            if (tongued < 0 && s.tongued >= 0) Cue(carrying ? "tongue_break" : "tongue_steal");
            if (punches > s.punches) Cue("punch_hit");
            if (mine) {
                if (posse && !s.posse) Sound.Play("cowboy_ambush");
                if (struggle && !s.struggle) Sound.Play("struggle_start");
                if (!struggle && s.struggle) Sound.Play(carrying ? "struggle_win" : "struggle_lose");
                if (cue >= 0 && cue != s.cue) Sound.Play("struggle_cue");
                if ((stunned & ~s.stunned) != 0) Sound.Play("cowboy_stunned");
                if (credits > s.credits) Sound.Play("credits");
            }
        }
        if (mine && struggle) Sound.Keep("struggle_loop");
        if (mine && (licking || tongued >= 0)) Sound.Keep("tongue_reel");

        // footsteps: one every few metres travelled on roughly level ground
        var step = at - s.spot; s.spot = at;
        float flat = new Vector2(step.x, step.z).magnitude;
        if (flat < 3 && Mathf.Abs(step.y) <= flat * .6f + .002f) s.walked += flat; // ignores teleports and jumps
        if (s.walked > 3.2f) { s.walked = 0; if (mine) Sound.Play("footstep"); else Sound.At("footstep", at + Vector3.down); }

        s.ready = true; s.carrying = carrying; s.dizzy = dizzy; s.sticky = sticky; s.shield = shield; s.loose = loose;
        s.posse = posse; s.struggle = struggle; s.licking = licking; s.tongued = tongued; s.punches = punches;
        s.stunned = stunned; s.cue = cue; s.credits = credits;
    }

    void Engines() {
        if (!Sound.Has("car_engine")) return;
        if (cars == null || cars.Length == 0 || !cars[0]) {
            cars = System.Array.FindAll(FindObjectsOfType<Mover>(), m => m.name.StartsWith("CAR_") || m.name == "Train");
            engines = new AudioSource[cars.Length];
        }
        for (int i = 0; i < cars.Length; i++) {
            if (!cars[i]) continue;
            if (!engines[i]) engines[i] = Sound.Engine(cars[i].transform);
            if (engines[i]) engines[i].volume = Sound.SfxVolume * .5f;
        }
    }
}
