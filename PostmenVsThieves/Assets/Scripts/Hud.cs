using UnityEngine;
// HUD, minimap and full map (M).
public partial class Player {
    Camera map; bool fullMap;
    static readonly Color Dark = new(0, 0, 0, .7f), Orange = new(1, .5f, 0), Purple = new(.5f, 0, 1),
        Brown = new(.35f, .2f, .05f), Teal = new(0, .55f, .55f), Sky = new(.6f, .8f, 1);
    void CreateMap() {
        map = new GameObject("MapCamera").AddComponent<Camera>();
        map.transform.SetParent(null); map.orthographic = true; map.depth = 5;
        map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = new Color(.05f, .07f, .1f);
        map.transform.rotation = Quaternion.Euler(90, 0, 0);
    }
    void UpdateMap() {
        if (Input.GetKeyDown(KeyCode.M)) fullMap = !fullMap;
        float w = 220f / Screen.width, h = 220f / Screen.height;
        map.rect = fullMap ? new Rect(0, 0, 1, 1) : new Rect(1 - w - .01f, 1 - h - .015f, w, h);
        map.orthographicSize = fullMap ? Mathf.Max(240, 240 / map.aspect) : 35;
        map.farClipPlane = 500;
        map.transform.position = fullMap ? new Vector3(0, 250, 0) : transform.position + Vector3.up * 90;
    }
    static void Fill(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
    static void Card(Rect r, string text, Color accent) {
        Fill(r, Dark); Fill(new Rect(r.x, r.y, 5, r.height), accent);
        var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        st.normal.textColor = Color.white; GUI.Label(r, text, st);
    }
    void Dot(Vector3 world, Color c, string label) {
        var p = map.WorldToScreenPoint(world);
        if (p.z < 0 || !map.pixelRect.Contains(p)) return;
        var at = new Vector2(p.x, Screen.height - p.y);
        Fill(new Rect(at.x - 6, at.y - 6, 12, 12), Color.black); Fill(new Rect(at.x - 4, at.y - 4, 8, 8), c);
        if (fullMap) GUI.Label(new Rect(at.x + 8, at.y - 10, 160, 22), label);
    }
    void OnDisable() { if (map) Destroy(map.gameObject); }
    void OnGUI() {
        var g = Game.I;
        if (!IsOwner || !g) return;
        if (intro) { Card(new Rect(Screen.width / 2f - 200, Screen.height - 90, 400, 40), "Pick up the drink... the thieves are getting ready!", Color.green); return; }
        string help = IsPostman ? "E take back   V drink   H plug leak   G wall shoes" : "E steal   V drink   H plug leak   T puncture can";
        Card(new Rect(10, Screen.height - 100, 330, 28), help, Color.green);
        if (leaking.Value) Card(new Rect(10, 84, 280, 28), "LEAKING! Hold H", Color.magenta);
        bool jam = IsPostman && g.jamUntil.Value > g.Now;
        Color team = IsPostman ? new Color(.2f, .5f, 1) : new Color(1, .25f, .25f);
        string goalMark = IsPostman ? (carrying.Value ? "Delivery_" + g.target.Value : "PostOffice") : carrying.Value ? "Garage" : null;
        if (!jam) {
            if (goalMark != null) Dot(Game.Mark(goalMark), Color.green, "OBJECTIVE");
            foreach (var p in FindObjectsOfType<Player>())
                if (p != this && p.IsPostman == IsPostman) Dot(p.transform.position, team, "Teammate");
        }
        if (fullMap)
            foreach (var t in FindObjectsOfType<Trap>())
                if (t.kind != TrapKind.Car) Dot(t.transform.position, t.kind == TrapKind.JumpPad ? Orange : t.kind == TrapKind.Boost ? Color.cyan : Sky, "");
        Dot(transform.position, Color.white, "YOU");
        if (fullMap) {
            string[] names = { "Jump pad", "Speed boost", "Geyser (lifts you)", "Hunter (drop package)", "Moving car / train (knocks up)", "Delivery" };
            Color[] cols = { Orange, Color.cyan, Sky, Color.red, Color.white, Color.green };
            Fill(new Rect(10, 10, 230, 30 + names.Length * 20), Dark); GUI.Label(new Rect(20, 14, 200, 22), "LEGEND  (M to close)");
            for (int i = 0; i < names.Length; i++) { Fill(new Rect(20, 40 + i * 20, 12, 12), cols[i]); GUI.Label(new Rect(40, 35 + i * 20, 200, 22), names[i]); }
            return;
        }
        double left = g.running.Value ? System.Math.Max(0, g.endTime.Value - g.Now) : 0;
        float mid = Screen.width / 2f;
        Card(new Rect(mid - 160, 10, 100, 36), $"POST  {g.postScore.Value}", Color.blue);
        Card(new Rect(mid - 55, 10, 110, 36), $"{(int)left / 60}:{(int)left % 60:00}", Color.white);
        Card(new Rect(mid + 60, 10, 100, 36), $"THIEF  {g.thiefScore.Value}", Color.red);
        string goal = jam ? "NAVIGATION JAMMED" : goalMark == null ? "Steal the drink (E)" : $"{goalMark.Replace('_', ' ')}  •  {Vector3.Distance(transform.position, Game.Mark(goalMark)):0} m";
        Card(new Rect(10, 10, 280, 36), goal, team);
        if (carrying.Value) Card(new Rect(10, 52, 280, 28), "CARRYING THE DRINK", Color.green);
        string[] gadgets = IsPostman ? new[] { "Q  Shield", "F  Booster", "R  Alarm" } : new[] { "Q  Jammer", "F  Smoke", "R  Tracker" };
        for (int i = 0; i < 3; i++) {
            float wait = Mathf.Max(0, cool[i] - Time.time);
            var r = new Rect(mid - 190 + i * 130, Screen.height - 50, 120, 36);
            Card(r, wait > 0 ? $"{gadgets[i]}  {wait:0}" : gadgets[i], wait > 0 ? Color.gray : team);
            Fill(new Rect(r.x, r.yMax, r.width * (1 - wait / 15), 3), team);
        }
        Fill(new Rect(mid - 100, Screen.height - 64, 200 * stamina, 5), Color.cyan);
        if (Time.time < msgUntil) Card(new Rect(mid - 180, 56, 360, 28), msg, Color.yellow);
        if (Time.time < trackUntil)
            foreach (var p in FindObjectsOfType<Player>())
                if (p != this && p.carrying.Value) Dot(p.transform.position, Color.magenta, "PACKAGE");
        if (!g.running.Value) {
            int a = g.postScore.Value, b = g.thiefScore.Value;
            string result = g.endTime.Value == 0 ? "Waiting for players" : a > b ? "POSTMEN WIN" : b > a ? "THIEVES WIN" : "DRAW";
            Card(new Rect(mid - 170, Screen.height / 2f - 60, 340, 44), result + (IsServer ? "  —  Enter to start" : "  —  host starts"), team);
        }
        GUI.Label(new Rect(mid - 4, Screen.height / 2f - 10, 20, 20), "+");
    }
}
