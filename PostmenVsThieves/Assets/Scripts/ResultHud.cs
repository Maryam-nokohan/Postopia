using UnityEngine;

// The end of match pop-up: victory, defeat or draw, seen from your own team.
public partial class Player {
    int myRuns, myPoints; float resultAt;
    bool ResultOpen => Game.I && !Game.I.running.Value && Game.I.endTime.Value != 0 && !intro;
    bool resultWasOpen;

    // called every frame: free the mouse for the buttons, take it back when the next match starts
    void ResultCursor() {
        bool open = ResultOpen;
        if (open && !resultWasOpen) { resultAt = Time.time; SetBag(false); }
        if (open) Cursor.lockState = CursorLockMode.None;
        else if (resultWasOpen && !paused) Cursor.lockState = CursorLockMode.Locked;
        resultWasOpen = open;
    }

    void ResultHud(float W, float H) {
        var g = Game.I;
        int post = g.postScore.Value, thief = g.thiefScore.Value;
        bool draw = post == thief, won = !draw && (post > thief) == IsPostman;
        Color accent = draw ? Gold : won ? Cyan : Pink;
        float age = Time.time - resultAt, pop = Mathf.SmoothStep(.7f, 1, age * 3);
        bool story = g.matchStory != "";
        var c = new Vector2(W / 2, H / 2 - (story ? 140 : 0)); // the pop-up moves up to make room for the story

        if (Painting) {
            CxBegin(W, H);
            Quad(Vector2.zero, new(W, 0), new(W, H), new(0, H), new Color(.02f, 0, .08f, .72f));
            for (int i = 0; i < 70; i++) { // win: confetti, lose: neon rain, draw: slow sparks
                float speed = won ? 190 : draw ? 70 : 420;
                var p = new Vector2(Rnd(i) * W, Mathf.Repeat(Rnd(i + 90) * H + Time.time * speed * (.6f + Rnd(i + 7)), H));
                var col = won ? (i % 3 == 0 ? Cyan : i % 3 == 1 ? Pink : Gold) : accent;
                var tail = won ? Dir(i + Time.time * 3) * 22 : draw ? new Vector2(10, 10) : new Vector2(-8, 40);
                SketchLine(p, p + tail, Fade(col, won ? .95f : .5f), won ? 5 : 3, i);
            }
            var half = new Vector2(430, 340) * pop;
            SketchShape(new Vector2[] { c + new Vector2(-half.x + 40, -half.y), c + new Vector2(half.x, -half.y), c + new Vector2(half.x, half.y - 40),
                c + new Vector2(half.x - 40, half.y), c + new Vector2(-half.x, half.y), c + new Vector2(-half.x, -half.y + 40) },
                new Color(.05f, .02f, .13f, .96f), accent, 21);
            SketchLine(c + new Vector2(-280, -155), c + new Vector2(280, -165), accent, 6, 33);
            CxEnd();
        }

        Words(new Rect(c.x - 400, c.y - 300, 800, 140), draw ? "DRAW!" : won ? "VICTORY!" : "DEFEAT", (int)(108 * pop), accent);
        Words(new Rect(c.x - 400, c.y - 148, 800, 50), draw ? "Nobody takes the city" : post > thief ? "The postmen win" : "The thieves win", 32, Color.white);
        Words(new Rect(c.x - 330, c.y - 90, 260, 110), $"POSTMEN\n{post}", 40, new Color(.35f, .7f, 1));
        Words(new Rect(c.x - 50, c.y - 70, 100, 70), "vs", 34, Color.white);
        Words(new Rect(c.x + 70, c.y - 90, 260, 110), $"THIEVES\n{thief}", 40, new Color(1, .35f, .5f));
        Words(new Rect(c.x - 400, c.y + 40, 800, 50), $"Your {(IsPostman ? "deliveries" : "stashes")}: {myRuns}    Your points: {myPoints}    Gadgets: {brandUses}", 27, Gold);

        if (IsServer) {
            if (ResultButton(new Rect(c.x - 360, c.y + 135, 340, 78), "PLAY AGAIN", Cyan, 61)) g.StartMatch();
            else if (g.CanReturnToLobby && ResultButton(new Rect(c.x + 20, c.y + 135, 340, 78), "BACK TO LOBBY", Gold, 62)) g.ReturnToLobby();
        } else Words(new Rect(c.x - 400, c.y + 135, 800, 78), "Waiting for the host...", 32, Color.white);
        if (ResultButton(new Rect(c.x - 170, c.y + 232, 340, 70), "MAIN MENU", Pink, 63)) FindObjectOfType<Boot>().Leave(null);
        if (story) Card(new Rect(c.x - 470, c.y + 350, 940, H - c.y - 360), "MATCH STORY\n" + g.matchStory.TrimEnd(), Gold, 19);
    }

    bool ResultButton(Rect r, string label, Color accent, int seed) {
        var e = Event.current;
        bool hover = r.Contains(e.mousePosition);
        if (Painting) {
            var b = hover ? new Rect(r.x - 8, r.y - 5, r.width + 16, r.height + 10) : r;
            CxBegin(HudWidth, 1080);
            SketchShape(new Vector2[] { new(b.x + 16, b.y), new(b.xMax, b.y), new(b.xMax - 16, b.yMax), new(b.x, b.yMax) },
                hover ? Color.Lerp(new Color(.08f, .03f, .18f), accent, .45f) : new Color(.08f, .03f, .18f), accent, seed);
            CxEnd();
        }
        Words(r, label, hover ? 36 : 32, Color.white);
        // a short wait, so a click from the fight does not press a button by accident
        if (!hover || e.type != EventType.MouseDown || e.button != 0 || Time.time - resultAt < .8f) return false;
        e.Use();
        return true;
    }
}
