using UnityEngine;
// Single player AI. Bots are host-owned Player objects driven here instead of by the keyboard.
public partial class Player {
    [System.NonSerialized] public bool IsBot, botPostman;
    [System.NonSerialized] public int botSlot;
    public bool IsLocal => IsOwner && !IsBot; // the human at this computer

    // ---------- tuning ----------
    const float BotSpeed = .85f;        // fraction of the human's speed
    const float BotReaction = .7f;      // seconds in reach before a bot grabs
    const float BotGrabCooldown = 3;
    const float BotAimError = 18;       // degrees; the stone has 14 degrees of aim assist
    const float BotKeyAccuracy = .7f;   // chance to press the right key against a cowboy

    static int lastPlanFrame;
    float botPlanAt, botCheckAt, botGrabAt, botInReachSince = -1, botKeyAt;
    int botStuck, botCue = -1;
    Vector3 botLastPos, botPlanGoal;

    void BotUpdate(Game g) {
        if (struggle.Value) { BotStruggle(g); botLastPos = transform.position; return; }
        bool playing = g.running.Value && g.endTime.Value - g.Now <= g.matchSeconds; // waits out the intro
        if (!playing) { route.Clear(); BotMove(Vector3.zero, false); botLastPos = transform.position; return; }

        if (Vector3.Distance(transform.position, Game.Mark("UndergroundExit")) < 2.5f) { Teleport(Game.Mark("ExitReturn")); route.Clear(); return; }

        var goal = BotGoal(out var opponent);
        if (opponent) BotAttack(g, opponent);
        else botInReachSince = -1;
        BotWalk(goal);
    }

    // where to go, and which opponent (if any) to act against
    Vector3 BotGoal(out Player opponent) {
        opponent = null;
        float best = float.MaxValue;
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p.IsPostman == IsPostman || !p.carrying.Value) continue;
            float d = Vector3.Distance(p.transform.position, transform.position);
            if (d < best) { best = d; opponent = p; }
        }
        if (transform.position.y < -5) return Game.Mark("UndergroundExit");

        if (IsPostman) {
            if (carrying.Value) return Game.Mark("Delivery_" + Game.I.target.Value);
            if (opponent && best < 40) return opponent.transform.position; // take it back
            return Game.Mark("PostOffice");
        }
        if (carrying.Value) return Game.Mark("Garage");
        if (opponent) return opponent.transform.position;
        var office = Game.Mark("PostOffice"); // lie in wait nearby
        return office + Quaternion.Euler(0, botSlot * 90, 0) * Vector3.forward * 8;
    }

    void BotAttack(Game g, Player target) {
        var to = target.transform.position - transform.position;
        // thieves throw stones at a carrying postman
        if (!IsPostman && !carrying.Value && !Dizzy && !target.Dizzy && !target.Shielded
            && to.magnitude > 5 && to.magnitude < 20 && Time.time >= stoneReady) {
            stoneReady = Time.time + Random.Range(6f, 9f);
            var from = transform.position + Vector3.up * .7f;
            var aim = target.transform.position + Vector3.up * .4f - from;
            StoneServerRpc(from, Quaternion.Euler(0, Random.Range(-BotAimError, BotAimError), 0) * aim.normalized);
        }
        to.y *= .5f;
        bool reach = !carrying.Value && !Dizzy && !target.Shielded && !target.struggle.Value
            && to.magnitude < (target.Dizzy ? 4.5f : 3);
        if (!reach) { botInReachSince = -1; return; }
        if (botInReachSince < 0) botInReachSince = Time.time;
        if (Time.time - botInReachSince < BotReaction || Time.time < botGrabAt) return;
        botGrabAt = Time.time + BotGrabCooldown;
        StealServerRpc();
    }

    void BotWalk(Vector3 goal) {
        var me = transform.position;
        var gap = goal - me; gap.y = 0;
        bool under = me.y < -5;

        // close and in sight: go straight, otherwise follow an A* path
        bool direct = gap.magnitude < 10 && !Physics.Linecast(me, new Vector3(goal.x, me.y, goal.z), ~(1 << 2), QueryTriggerInteraction.Ignore);
        var next = goal;
        if (!direct) {
            bool stale = route.Count == 0 || Flat(goal - botPlanGoal) > 6 || Flat(route[0] - me) > 8;
            // one bot plans per frame, so path finding never piles up
            if (stale && Time.time >= botPlanAt && lastPlanFrame != Time.frameCount) {
                lastPlanFrame = Time.frameCount; botPlanAt = Time.time + 1; botPlanGoal = goal;
                FindRoute(me, goal, under);
            }
            while (route.Count > 0 && Flat(route[0] - me) < 1.3f) route.RemoveAt(0);
            if (route.Count > 0) next = route[0];
        }

        var dir = next - me; dir.y = 0;
        bool walk = gap.magnitude > 1;

        // stuck: jump, then replan, then hop to the next path point as a last resort
        bool jumpNow = false;
        if (Time.time >= botCheckAt) {
            botCheckAt = Time.time + 1;
            botStuck = walk && Flat(me - botLastPos) < .7f && stickyUntil.Value <= Game.I.Now ? botStuck + 1 : 0;
            botLastPos = me;
            jumpNow = botStuck > 0;
            if (botStuck == 2) { route.Clear(); botPlanAt = 0; }
            if (botStuck >= 4 && route.Count > 0) {
                Teleport(new Vector3(route[0].x, route[0].y, route[0].z));
                botStuck = 0;
            }
        }
        if (botStuck >= 2) dir = Quaternion.Euler(0, botSlot % 2 == 0 ? 70 : -70, 0) * dir;

        BotMove(walk ? dir.normalized : Vector3.zero, jumpNow);
    }

    void BotMove(Vector3 dir, bool jumpNow) {
        if (dir != Vector3.zero)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10 * Time.deltaTime);
        float v = speed * BotSpeed;
        if (fastUntil.Value > Game.I.Now) v *= 1.5f;
        if (Dizzy) v *= .4f;
        if (stickyUntil.Value > Game.I.Now) v *= .35f;
        if (cc.isGrounded && vy < 0) vy = -2;
        if (jumpNow && cc.isGrounded && stickyUntil.Value <= Game.I.Now) vy = jump;
        vy -= gravity * Time.deltaTime;
        cc.Move((dir * v + Vector3.up * vy) * Time.deltaTime + Arena.Correction(transform.position));
        if (transform.position.y < -70) Teleport(Spawn);
    }

    void BotStruggle(Game g) {
        route.Clear();
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime);
        int now = cue.Value;
        if (now < 0) return;
        if (now != botCue) { botCue = now; botKeyAt = Time.time + Random.Range(.35f, .8f); }
        else if (Time.time >= botKeyAt) Pull(g, Random.value < BotKeyAccuracy);
    }
}
