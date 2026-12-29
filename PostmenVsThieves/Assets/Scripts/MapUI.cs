using System.Collections.Generic;
using UnityEngine;
// Full map (M, or click the minimap) with City / Underground tabs, flags and a walking route to the flag.
public partial class Player {
    bool mapOpen, mapUnder;
    Vector2 mapCentre, pressAt; float mapZoom, routeTimer; bool pressed, dragged;
    Vector3? flag; string flagName = "", routeHint = "";
    GameObject beacon; LineRenderer routeLine; readonly List<Vector3> route = new(); Vector3 routeGoal;
    GUIStyle label;

    const float Deep = -32, CaveView = -15.5f, Cell = 3;
    static bool Below(Vector3 p) => p.y < -5;

    // ---------- camera ----------
    void CreateMap() {
        map = new GameObject("MapCamera").AddComponent<Camera>();
        map.orthographic = true; map.depth = 5; map.enabled = false; map.clearFlags = CameraClearFlags.SolidColor;
        map.transform.rotation = Quaternion.Euler(90, 0, 0);
        Camera.onPreRender += LightCave; Camera.onPostRender += UnlightCave;
    }
    Color ambient; bool lit;
    void LightCave(Camera c) { // the cave is too dark to read from above, so brighten it for the map only
        if (c != map || map.farClipPlane > 30) return;
        ambient = RenderSettings.ambientLight; RenderSettings.ambientLight = new Color(.95f, .9f, 1); lit = true;
    }
    void UnlightCave(Camera c) { if (c == map && lit) { RenderSettings.ambientLight = ambient; lit = false; } }

    void UpdateMap() {
        if (glitch) glitch.warp = Mathf.MoveTowards(glitch.warp, 0, Time.deltaTime * 1.4f);
        if (Input.GetKeyDown(KeyCode.M)) SetMap(!mapOpen);
        if (Jammed) {
            if (mapOpen) SetMap(false);
            map.enabled = false; if (routeLine) routeLine.positionCount = 0;
            return;
        }
        float size = 230 * Screen.height / 1080f;
        bool under = mapOpen ? mapUnder : Below(transform.position);
        map.enabled = true;
        map.rect = mapOpen ? new Rect(0, 0, 1, 1) : new Rect(1 - size / Screen.width - .01f, 1 - size / Screen.height - .015f, size / Screen.width, size / Screen.height);
        map.orthographicSize = mapOpen ? mapZoom : 40;
        var at = mapOpen ? new Vector3(mapCentre.x, 0, mapCentre.y) : transform.position;
        at.y = under ? CaveView : mapOpen ? 300 : transform.position.y + 60;
        map.transform.position = at;
        map.farClipPlane = under ? 25 : 700;
        map.backgroundColor = under ? new Color(.03f, .02f, .02f) : new Color(.05f, .03f, .1f);
        UpdateRoute();
    }
    void SetMap(bool open) {
        if (open && Jammed) { Say("Signal jammed!"); return; }
        if (mapOpen != open) Sound.Play(open ? "map_open" : "map_close");
        mapOpen = open; pressed = false;
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        if (open) ShowLevel(Below(transform.position));
    }
    void ShowLevel(bool under) {
        mapUnder = under;
        float aspect = (float)Screen.width / Screen.height;
        mapCentre = under ? Vector2.zero : new Vector2(0, -125);
        mapZoom = under ? Mathf.Max(110, 145 / aspect) : Mathf.Max(385, 250 / aspect);
    }
    bool OverMinimap => map && map.enabled && map.pixelRect.Contains(Input.mousePosition);

    // ---------- what is on the map ----------
    struct Place { public Vector3 pos; public Color colour; public string name; public int size; }
    List<Place> Places() {
        var list = new List<Place>();
        void Add(Vector3 at, Color c, string n, int size = 14) => list.Add(new Place { pos = at, colour = c, name = n, size = size });
        void Mark(string mark, Color c, string n, int size = 14) { var o = GameObject.Find(mark); if (o) Add(o.transform.position, c, n, size); }
        var g = Game.I;
        Mark("PostOffice", new Color(.25f, .65f, 1), "Post Office", 20);
        Mark("Garage", new Color(1, .3f, .35f), "Thief Garage", 20);
        for (int i = 0; i < 8; i++) {
            bool target = g && g.target.Value == i;
            Mark("Delivery_" + i, target ? Color.green : new Color(.25f, .5f, .3f), target ? "DELIVER HERE" : "Drop " + (i + 1), target ? 22 : 12);
        }
        Mark("PostSpawn", Color.gray, "Postman start", 10);
        Mark("ThiefSpawn", Color.gray, "Thief start", 10);
        Mark("UndergroundExit", new Color(.7f, .3f, 1), "Underground exit", 20);
        foreach (var v in FindObjectsOfType<VendingMachine>()) if (MyMachine(v.GetComponent<ClawStation>())) Add(v.transform.position, new Color(1, .75f, .2f), v.name.Replace("Vending ", ""), 12);
        foreach (var t in FindObjectsOfType<Trap>())
            if (t.kind == TrapKind.Boost) Add(t.transform.position, Color.cyan, "Boost", 9);
            else if (t.kind == TrapKind.JumpPad) Add(t.transform.position, new Color(1, .55f, 0), "Jump", 9);
        foreach (var s in Stairs()) { Add(s, Color.white, "Stairs down", 12); Add(new Vector3(s.x - 37, Deep, s.z), Color.white, "Stairs up", 12); }
        foreach (var h in GameObject.FindGameObjectsWithTag("Respawn")) Add(h.transform.position, Color.red, "Hunter", 11);
        if (g && g.portalWarn.Value) Add(g.portalPos.Value, new Color(1, .7f, 0), "Portal opening!", 18);
        if (g && g.portalOn.Value) Add(g.portalPos.Value, Color.magenta, "PORTAL", 18);
        if (posse.Value) for (int i = 0; i < 3; i++) Add(Cow(i).Value, new Color(.6f, .35f, .15f), "Cowboy", 13);
        foreach (var p in FindObjectsOfType<Player>()) {
            if (p == this) Add(p.transform.position, Color.white, "YOU", 18);
            else if (p.IsPostman == IsPostman) Add(p.transform.position, Color.cyan, "Teammate", 14);
            else if (p.carrying.Value || Tracking) Add(p.transform.position, new Color(1, .5f, 0), p.carrying.Value ? "Has the drink!" : "Thief", 18);
        }
        return list;
    }
    static List<Vector3> Stairs() { // top of each drain stairway
        var list = new List<Vector3>();
        var city = GameObject.Find("City");
        if (city)
            foreach (Transform t in city.transform)
                if (t.name == "StairRamp" && t.TryGetComponent<BoxCollider>(out var box)) list.Add(t.position + t.right * box.size.x / 2);
        return list;
    }

    // ---------- full map screen ----------
    void DrawFullMap() {
        float s = Screen.height / 1080f, W = Screen.width / s;
        label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
        var button = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
        Fill(new Rect(0, 0, W, 76), new Color(.05f, .03f, .1f, .92f));
        GUI.backgroundColor = mapUnder ? Color.gray : Color.green;
        if (GUI.Button(new Rect(20, 14, 180, 48), "CITY", button)) ShowLevel(false);
        GUI.backgroundColor = mapUnder ? Color.green : Color.gray;
        if (GUI.Button(new Rect(212, 14, 230, 48), "UNDERGROUND", button)) ShowLevel(true);
        GUI.backgroundColor = Color.white;
        if (GUI.Button(new Rect(W - 380, 14, 180, 48), "CLEAR FLAG", button)) ClearFlag();
        if (GUI.Button(new Rect(W - 190, 14, 170, 48), "CLOSE (M)", button)) { SetMap(false); return; }
        label.fontSize = 18; label.normal.textColor = Color.white;
        GUI.Label(new Rect(450, 26, Mathf.Max(100, W - 840), 40), "Click: flag   Right click: remove   Drag: move   Wheel: zoom", label);

        var places = Places();
        places.RemoveAll(e => Below(e.pos) != mapUnder);
        if (flag.HasValue && Below(flag.Value) == mapUnder) places.Add(new Place { pos = flag.Value, colour = Color.yellow, name = "FLAG", size = 24 });
        if (Below(transform.position) == mapUnder)
            foreach (var p in route) Fill(Centred(ScreenOf(p), 6), new Color(1, .9f, .1f, .9f));
        foreach (var p in places) {
            var at = ScreenOf(p.pos);
            if (at.y < 80 || at.y > 1080 || at.x < 0 || at.x > W) continue;
            Fill(Centred(at, p.size + 5), Color.black); Fill(Centred(at, p.size), p.colour);
            if (p.size < 10 && mapZoom > 150) continue; // small things get names when zoomed in
            label.fontSize = p.size >= 18 ? 18 : 13;
            var r = new Rect(at.x - 100, at.y + p.size / 2 + 2, 200, 26);
            label.normal.textColor = Color.black; GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), p.name, label);
            label.normal.textColor = Color.white; GUI.Label(r, p.name, label);
        }
        MapMouse(places, s);
    }
    static Rect Centred(Vector2 p, float size) => new(p.x - size / 2, p.y - size / 2, size, size);
    Vector2 ScreenOf(Vector3 world) {
        var p = map.WorldToScreenPoint(world); float s = Screen.height / 1080f;
        return new Vector2(p.x / s, (Screen.height - p.y) / s);
    }
    void MapMouse(List<Place> places, float s) {
        var e = Event.current;
        if (e.type == EventType.ScrollWheel) { mapZoom = Mathf.Clamp(mapZoom * (e.delta.y > 0 ? 1.15f : .87f), 30, 550); e.Use(); }
        else if (e.type == EventType.MouseDown && e.mousePosition.y > 80) {
            if (e.button == 1) ClearFlag();
            else { pressed = true; dragged = false; pressAt = e.mousePosition; }
        } else if (e.type == EventType.MouseDrag && pressed) {
            if ((e.mousePosition - pressAt).magnitude > 8) dragged = true;
            if (dragged) mapCentre += new Vector2(-e.delta.x, e.delta.y) * (2 * mapZoom / 1080f);
        } else if (e.type == EventType.MouseUp && pressed) {
            pressed = false;
            if (dragged) return;
            foreach (var p in places) // snap to an icon
                if (p.name != "YOU" && p.name != "FLAG" && (ScreenOf(p.pos) - e.mousePosition).magnitude < 20) { SetFlag(p.pos, p.name); return; }
            var w = map.ScreenToWorldPoint(new Vector3(e.mousePosition.x * s, Screen.height - e.mousePosition.y * s, 10));
            SetFlag(new Vector3(w.x, mapUnder ? Deep : 0, w.z), "Marked place");
        }
    }

    // ---------- flag and route ----------
    void SetFlag(Vector3 p, string name) { Sound.Play("flag_set");
        p.y = Below(p) ? Deep : 0;
        flag = p; flagName = name; route.Clear(); routeTimer = 0;
        if (!beacon) {
            beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var col = beacon.GetComponent<Collider>(); col.enabled = false; Destroy(col);
            var m = beacon.GetComponent<Renderer>().material; m.color = Color.yellow;
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.yellow * 2);
        }
        float h = Below(p) ? 7 : 20;
        beacon.transform.localScale = new Vector3(.5f, h, .5f); beacon.transform.position = p + Vector3.up * h;
        beacon.SetActive(true);
    }
    void ClearFlag() {
        flag = null; route.Clear(); routeHint = "";
        if (beacon) beacon.SetActive(false);
        if (routeLine) routeLine.positionCount = 0;
    }
    void UpdateRoute() {
        if (!flag.HasValue) return;
        var me = transform.position; bool under = Below(me);
        var goal = flag.Value; routeHint = "";
        if (under != Below(goal)) { // first get to the other level
            if (under) { var exit = GameObject.Find("UndergroundExit"); if (exit) goal = exit.transform.position; routeHint = "Go to the exit first"; }
            else {
                float best = float.MaxValue;
                foreach (var top in Stairs()) if ((top - me).magnitude < best) { best = (top - me).magnitude; goal = top + Vector3.right * 2; }
                routeHint = best < float.MaxValue ? "Go down the stairs first" : "Find a portal to get down";
            }
        }
        var gap = flag.Value - me; gap.y = 0;
        if (under == Below(flag.Value) && gap.magnitude < 4) { Say($"You reached your flag: {flagName}"); Sound.Play("flag_reached"); ClearFlag(); return; }
        // drop points already passed
        while (route.Count > 1 && Flat(route[1] - me) <= Flat(route[0] - me) + 1) route.RemoveAt(0);
        routeTimer -= Time.deltaTime;
        if (routeTimer <= 0) {
            routeTimer = 1;
            if (route.Count == 0 || Flat(route[0] - me) > 8 || Flat(goal - routeGoal) > 1 || Below(route[0]) != under) { routeGoal = goal; FindRoute(me, goal, under); }
        }
        if (!routeLine) {
            routeLine = new GameObject("RouteLine").AddComponent<LineRenderer>();
            routeLine.material = new Material(Shader.Find("Sprites/Default"));
            routeLine.startColor = routeLine.endColor = new Color(1, .9f, .1f, .8f); routeLine.widthMultiplier = .35f;
        }
        float floor = under ? Deep : 0;
        routeLine.positionCount = route.Count;
        for (int i = 0; i < route.Count; i++) routeLine.SetPosition(i, new Vector3(route[i].x, floor + .35f, route[i].z));
    }
    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    // A* over a 3 m grid, checking the real colliders
    static readonly Dictionary<Vector3Int, bool> freeCells = new();
    static Vector3 CellPos(Vector3Int c) => new(c.x * Cell, c.y == 1 ? Deep : 0, c.z * Cell);
    static bool Free(Vector3Int c) {
        if (freeCells.TryGetValue(c, out var f)) return f;
        var p = CellPos(c);
        return freeCells[c] = !Physics.CheckCapsule(p + Vector3.up * .9f, p + Vector3.up * 1.6f, .5f, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }
    static bool Clear(Vector3Int a, Vector3Int b) {
        Vector3 p = CellPos(a) + Vector3.up, q = CellPos(b) + Vector3.up;
        return !Physics.Linecast(p, q, ~(1 << 2), QueryTriggerInteraction.Ignore) && !Physics.Linecast(q, p, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }
    void FindRoute(Vector3 from, Vector3 to, bool under) {
        int level = under ? 1 : 0;
        Vector3Int At(Vector3 p) => new(Mathf.RoundToInt(p.x / Cell), level, Mathf.RoundToInt(p.z / Cell));
        Vector3Int start = At(from), end = At(to);
        float Guess(Vector3Int c) => Vector2.Distance(new Vector2(c.x, c.z), new Vector2(end.x, end.z));
        var open = new SortedSet<(float f, int n, int x, int z)>(); int n = 0;
        var cost = new Dictionary<Vector3Int, float> { [start] = 0 };
        var parent = new Dictionary<Vector3Int, Vector3Int>();
        var closest = start;
        open.Add((Guess(start), n++, start.x, start.z));
        for (int steps = 0; open.Count > 0 && steps < 20000; steps++) {
            var top = open.Min; open.Remove(top);
            var c = new Vector3Int(top.x, level, top.z);
            if (Guess(c) < Guess(closest)) closest = c;
            if (Guess(c) < 1.5f) break;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++) {
                    if (dx == 0 && dz == 0) continue;
                    var next = c + new Vector3Int(dx, 0, dz);
                    float g = cost[c] + (dx != 0 && dz != 0 ? 1.414f : 1);
                    if (cost.TryGetValue(next, out var old) && old <= g) continue;
                    if (!Free(next) || !Clear(c, next)) continue;
                    if (dx != 0 && dz != 0 && (!Free(c + new Vector3Int(dx, 0, 0)) || !Free(c + new Vector3Int(0, 0, dz)))) continue;
                    cost[next] = g; parent[next] = c;
                    open.Add((g + Guess(next), n++, next.x, next.z));
                }
        }
        route.Clear();
        for (var c = closest; c != start; c = parent[c]) route.Add(CellPos(c));
        route.Reverse();
        if (Guess(closest) < 1.5f) route.Add(new Vector3(to.x, under ? Deep : 0, to.z));
    }

    void CloseMapAll() {
        Camera.onPreRender -= LightCave; Camera.onPostRender -= UnlightCave;
        if (beacon) Destroy(beacon);
        if (routeLine) Destroy(routeLine.gameObject);
    }
}
