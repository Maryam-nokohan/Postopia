using UnityEngine;
// Single player AI: bots buy gadgets at their own machines and use them.
public partial class Player {
    const float BotShopRange = 70;    // how far a bot will walk to a machine
    const float BotShopPause = 25;    // seconds between shopping trips
    const float BotShopGiveUp = 25;   // stop trying if the trip takes this long

    ClawStation botShop;
    float botShopAt, botShopUntil, botUseAt, botHackTime;

    void BotShopReset() { botShop = null; botHackTime = 0; botHack = 0; }

    // true = the bot is busy with a gadget errand, so it skips normal walking this frame
    bool BotGadgetUpdate(Game g, Player opponent, Vector3 goal) {
        if (BotUnhack(g)) return true;
        BotUseGadget(g, opponent);
        return BotShop(g, opponent, goal);
    }

    // one postman bot fixes the jammed signal for a human postman
    bool BotUnhack(Game g) {
        if (!Jammed || !GameMode.HumanPostman || botSlot != 0 || carrying.Value || Dizzy) { botHackTime = 0; botHack = 0; return false; }
        botHackTime += Time.deltaTime; botHack = 1;
        BotMove(Vector3.zero, false); botLastPos = transform.position;
        if (botHackTime >= OpenTime + HackTime) { botHackTime = 0; botHack = 0; HackDoneServerRpc(); }
        return true;
    }

    void BotUseGadget(Game g, Player opponent) {
        if (usingItem || item.Value != 0 || Time.time < botUseAt) return;
        botUseAt = Time.time + Random.Range(.5f, 1.2f); // thinks a moment

        var me = transform.position;
        float gap = opponent ? Vector3.Distance(opponent.transform.position, me) : float.MaxValue;

        bool cowboyClose = false; var cowDir = transform.forward;
        if (posse.Value)
            for (int i = 0; i < 3; i++) {
                var to = Cow(i).Value - me;
                if (g.Now >= stunUntil[i] && to.magnitude < 7) { cowboyClose = true; cowDir = to; break; }
            }

        bool hunted = false;
        if (IsPostman && carrying.Value)
            foreach (var p in FindObjectsOfType<Player>())
                if (!p.IsPostman && Vector3.Distance(p.transform.position, me) < 18) { hunted = true; break; }

        Item use = Item.None;
        if (IsPostman) {
            if (!Shielded && Count(Item.BubbleGum) > 0 && (hunted || cowboyClose)) use = Item.BubbleGum;
            else if (fastUntil.Value <= g.Now && Count(Item.EnergyDrink) > 0 && (carrying.Value || gap < 30)) use = Item.EnergyDrink;
        } else {
            if (cowboyClose && Count(Item.Chips) > 0) use = Item.Chips;
            else if (Count(Item.StickyGum) > 0 && gap < 12 && Vector3.Angle(transform.forward, opponent.transform.position - me) < 40) use = Item.StickyGum;
            else if (Count(Item.Phone) > 0 && PhoneReady && GameMode.HumanPostman && g.jamUntil.Value <= g.Now) use = Item.Phone;
            else if (Count(Item.FakeMare) > 0 && !Vision && !opponent) use = Item.FakeMare;
        }
        if (use == Item.None) return;
        UseItemServerRpc(use, use == Item.Chips ? cowDir : transform.forward);
        botUseAt = Time.time + Random.Range(3f, 5f);
    }

    bool BotShop(Game g, Player opponent, Vector3 goal) {
        // drop the errand when something more urgent comes up
        bool urgent = carrying.Value || (opponent && Vector3.Distance(opponent.transform.position, transform.position) < 20)
            || (FindLoose(out var drop) && Vector3.Distance(drop, transform.position) < 50)
            || (g.goldenOut.Value && Vector3.Distance(g.goldenPos.Value, transform.position) < 35);
        if (urgent) { botShop = null; return false; }

        if (!botShop) {
            if (Time.time < botShopAt || Owned().Count > 0) return false;
            botShopAt = Time.time + 3; // look again soon
            float best = BotShopRange;
            foreach (var s in ClawStation.All) {
                float d = Vector3.Distance(s.body.position, transform.position);
                if (MyMachine(s) && g.Now >= s.busyUntil && credits.Value >= s.Price && d < best) { best = d; botShop = s; }
            }
            if (!botShop) return false;
            botShopUntil = Time.time + BotShopGiveUp;
            route.Clear(); botPlanAt = 0;
        }

        int index = System.Array.IndexOf(ClawStation.All, botShop);
        bool mine = botShop.buyer == NetworkObjectId && botShop.prize != Item.None;
        bool taken = !mine && g.Now < botShop.busyUntil; // someone else is using it
        if (Time.time > botShopUntil || taken) { botShop = null; botShopAt = Time.time + BotShopPause; return false; }

        if (!botShop.InReach(transform.position)) { BotWalk(botShop.body.position); return true; }

        BotMove(Vector3.zero, false); botLastPos = transform.position; // wait at the machine
        if (mine) {
            if (botShop.Ready) { TakeClawServerRpc(index); botShop = null; botShopAt = Time.time + BotShopPause; }
        } else if (credits.Value >= botShop.Price) PlayClawServerRpc(index);
        else botShop = null;
        return true;
    }
}
