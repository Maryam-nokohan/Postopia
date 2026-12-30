using UnityEngine;
using UnityEngine.SceneManagement;

// The Tutorial scene: an illustrated handbook, then hands-on practice in the real city.
public class TutorialScene : MonoBehaviour {
    int page;
    static readonly string[][] Pages = {
        new[] { "THE CITY",
            "A neon city where one drink is everything: MARE DRINK.",
            "STORKS are the POSTMEN. They deliver packages. FROGS are the THIEVES.",
            "UPPER TOWN: the Post Office, the frogs' Garage and the delivery points.",
            "DOWNTOWN: cowboys love MARE DRINK and crisps and grab them from your hands.",
            "UNDERGROUND (The Sink): misty rooftops with a monster.",
            "A match is 5 minutes. The higher score wins. In the last minute points count double." },
        new[] { "POSTMEN (STORKS)",
            "Take a package at the Post Office. Follow the arrow to DELIVER HERE.",
            "Right click: FLAP just before a stone hits to send it back and dizzy the frog.",
            "E: PECK with your beak. It knocks the package loose. Grab it!",
            "R: NECK SNATCH. Get close, then win the tug-of-war.",
            "E also SNIPS a frog's tongue to save a teammate.",
            "Under a tongue attack: hit CLICK or SPACE in the green to punch it away." },
        new[] { "THIEVES (FROGS)",
            "Click: shoot your SLINGSHOT. A hit makes the postman DIZZY.",
            "E: TONGUE GRAB a carrying postman. Tap E to reel it in faster.",
            "Carry it to your GARAGE to score. You get a short head start.",
            "JUMP over a stork's beak to dodge a peck.",
            "When a stork grabs your box, win the tug-of-war.",
            "Watch for flapping wings: your own stone can come flying back!",
            "G: throw your box to a frog teammate." },
        new[] { "PACKAGES AND SCORING",
            "MARE DRINK or CRISP CHIPS: deliver 2 pts, stash 4 pts. Chips make you faster.",
            "MARE COMBO (both): deliver 3, stash 5. Heavier, so you are slower.",
            "GOLDEN PARCEL: appears every 90 seconds. 6 points for either side.",
            "Everyone can see who carries the gold.",
            "Deliveries in a row build a STREAK for a bonus point.",
            "A dropped package lies loose for a few seconds. Anyone can take it." },
        new[] { "GADGETS AND BRANDS",
            "VENDING MACHINES: E to buy, E again to take the prize, hold TAB to use it.",
            "Storks: CLAW MACHINE, 10 credits. Frogs: SHADY STASH, 15. Start with 30, +10 every 30 s.",
            "Postmen: SHIELD GUM, EMERGENCY BOOST drink, and the LAPTOP (hold Q).",
            "Thieves: SMOKE BOMB CHIPS, STICKY GUM, MARA VISION and the SIGNAL JAMMER phone.",
            "MAGNETIC SHOES (both sides): run on walls. See the next page.",
            "The phone unlocks after 3 deliveries and crashes the postmen's map.",
            "Laptop: un-hack any time, or trace thieves after a streak of 3." },
        new[] { "SHOES AND GUM",
            "MAGNETIC SHOES: win them at your machine, then put them on from TAB.",
            "Jump next to a wall, then run along it with your body sideways. SPACE leaps off.",
            "One pair works once, for 40 seconds. Then it wears out.",
            "STICKY GUM (frogs): spits a patch ahead. A stork who steps in it is stuck for 4 s.",
            "Storks can jump over the pink patch. Frogs walk straight across.",
            "SHIELD GUM (storks): 8 s of safety from stones and sticky gum." },
        new[] { "PORTALS AND DANGERS",
            "Portals can open right in front of you and pull you in.",
            "They drop you downtown or underground. Find the glowing EXIT to get back.",
            "Underground the monster lashes out: keep moving. Fall in the mist, lose the package.",
            "Cowboys: press LEFT, RIGHT or JUMP as each one lights up to keep your package.",
            "M: map and flags.   ESC: pause.   F10: back to the menu." },
    };

    void Awake() {
        var cam = new GameObject("TutorialCamera").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = PostArt.Ink; cam.cullingMask = 0;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    void Update() {
        if (Input.GetKeyDown(KeyCode.RightArrow)) page = Mathf.Min(page + 1, Pages.Length - 1);
        if (Input.GetKeyDown(KeyCode.LeftArrow)) page = Mathf.Max(page - 1, 0);
        if (Input.GetKeyDown(KeyCode.Escape)) SceneManager.LoadScene("MainMenu");
    }
    void OnGUI() {
        PostArt.Begin(PostArt.Ink);
        var p = Pages[page];
        PostArt.Sheet(new Rect(170, 24, 1332, 560), PostArt.Paper, PostArt.Box);
        PostArt.Title(new Rect(170, 36, 1332, 100), p[0]);
        for (int i = 1; i < p.Length; i++)
            PostArt.Text(new Rect(230, 90 + i * 66, 1220, 56), p[i], 30, PostArt.Ink, TextAnchor.MiddleLeft);
        PostArt.Text(new Rect(170, 540, 1332, 32), $"{page + 1} / {Pages.Length}", 24, PostArt.Blue);
        PostArt.Text(new Rect(336, 590, 1000, 30), "CLICK A CHARACTER TO PRACTICE", 26, PostArt.Tape);
        if (Character(new Rect(392, 626, 420, 306), false)) Practice(false);
        if (Character(new Rect(860, 626, 420, 306), true)) Practice(true);
        if (PostArt.Button(new Rect(70, 700, 240, 90), "BACK", 34, false, page > 0)) page--;
        if (PostArt.Button(new Rect(1362, 700, 240, 90), "NEXT", 34, false, page < Pages.Length - 1)) page++;
        if (PostArt.Button(new Rect(70, 820, 240, 80), "MENU", 34)) SceneManager.LoadScene("MainMenu");
    }
    // a big card with the menu art: the angry stork or the shocked frog
    static bool Character(Rect r, bool thief) {
        bool hover = r.Contains(Event.current.mousePosition);
        PostArt.Sheet(r, hover ? PostArt.Tape : PostArt.Paper, thief ? PostArt.Pink : PostArt.Blue);
        PostArt.Portrait(new Rect(r.x + 68, r.y + 8, 284, 248), thief);
        var label = new Rect(r.x + 8, r.yMax - 46, r.width - 16, 38);
        PostArt.Fill(label, thief ? PostArt.Pink : PostArt.Blue);
        PostArt.Text(label, thief ? "PRACTICE AS FROG" : "PRACTICE AS STORK", 30, Color.white);
        bool pressed = GUI.Button(r, GUIContent.none, GUIStyle.none);
        if (pressed) Sound.Play("ui_click");
        return pressed;
    }
    static void Practice(bool thief) {
        GameMode.Tutorial = true; GameMode.TutorialThief = thief; GameMode.Notice = null;
        GameMode.Next = Launch.Single;
        SceneManager.LoadScene("Game");
    }
}
