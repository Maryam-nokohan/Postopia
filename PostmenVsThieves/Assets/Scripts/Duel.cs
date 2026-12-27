using Unity.Netcode;
using UnityEngine;
// Postman against thief: the same tug-of-war as the cowboy fight, with both sides pressing keys.
public partial class Player {
    const float DuelCooldown = 4, DuelLoserDizzy = 2.5f;

    public NetworkVariable<bool> duel = new();          // this struggle is against a player
    public NetworkVariable<Vector3> rivalPos = new();

    Player rival; bool defending; double duelReadyAt;   // server

    void StartDuel(Game g, Player defender) {
        float defenderGrip = defender.Dizzy ? .35f : .5f; // a stone hit gives the attacker a head start
        double end = g.Now + ReadyTime + FightTime;
        Join(g, defender, false, 1 - defenderGrip, end);
        defender.Join(g, this, true, defenderGrip, end);
        TellClientRpc("Fight for the drink!"); defender.TellClientRpc("They're grabbing your drink! Pull!");
    }
    void Join(Game g, Player other, bool isDefender, float startGrip, double end) {
        rival = other; defending = isDefender; duel.Value = true; rivalPos.Value = other.transform.position;
        grip.Value = startGrip; cue.Value = -1; nextCueAt = g.Now + ReadyTime; fightEnd.Value = end;
        struggle.Value = true;
    }

    void DuelServerTick(Game g) {
        var defender = defending ? this : rival;
        if (!rival || !rival.IsSpawned || !g.running.Value || !defender.carrying.Value) { CancelDuel(); return; }
        if (cue.Value < 0 && g.Now >= nextCueAt) {
            cue.Value = ++cueNumber * 3 + Random.Range(0, 3);
            cueEnd.Value = g.Now + CueTime;
        } else if (cue.Value >= 0 && g.Now > cueEnd.Value + LagGrace) Pull(g, false);
        if (rival && defending && g.Now > fightEnd.Value) EndDuel(g, grip.Value >= .5f);
    }

    // called by Pull, after this side's grip changed
    void DuelPulled(Game g) {
        rival.grip.Value = 1 - grip.Value;
        if (grip.Value >= .999f) EndDuel(g, true);
        else if (grip.Value <= .001f) EndDuel(g, false);
    }

    void EndDuel(Game g, bool iWon) {
        var winner = iWon ? this : rival; var loser = iWon ? rival : this;
        if (loser.carrying.Value) { loser.carrying.Value = false; winner.carrying.Value = true; winner.credits.Value += 15; }
        loser.dizzyUntil.Value = g.Now + DuelLoserDizzy; // time for the winner to get away
        winner.duelReadyAt = loser.duelReadyAt = g.Now + DuelCooldown;
        CancelDuel();
        winner.DuelResultClientRpc(true); loser.DuelResultClientRpc(false);
    }

    void CancelDuel() {
        if (rival) rival.LeaveDuel();
        LeaveDuel();
    }
    void LeaveDuel() { rival = null; duel.Value = false; struggle.Value = false; cue.Value = -1; }

    [ClientRpc] void DuelResultClientRpc(bool won) {
        if (!IsLocal) return;
        resultDuel = true; resultWon = won; resultUntil = Time.time + 3; msgUntil = 0;
    }
}
