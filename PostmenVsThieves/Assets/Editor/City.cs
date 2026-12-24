using UnityEditor;
using UnityEngine;
public static class City {
    static Transform root;
    static Color C(float r, float g, float b) => new(r, g, b);
    static readonly Color Asphalt = C(.13f, .13f, .15f), Walk = C(.55f, .55f, .55f), Line = C(.8f, .8f, .7f), Orange = C(1, .5f, 0),
        Purple = C(.5f, 0, 1), Brown = C(.35f, .2f, .05f), Teal = C(0, .55f, .55f), Sky = C(.6f, .8f, 1), Wall = C(.3f, .3f, .36f);
    static void Area(string n) => root = new GameObject(n).transform;
    static GameObject Box(string n, Vector3 p, Vector3 s, Color c) {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n;
        g.transform.SetParent(root); g.transform.position = p; g.transform.localScale = s;
        var path = "Assets/Materials/" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Standard")) { color = c }; AssetDatabase.CreateAsset(m, path); }
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static Transform Point(string n, Vector3 p) { var g = new GameObject(n); g.transform.SetParent(root); g.transform.position = p; return g.transform; }
    static void Mark(string n, Vector3 p, Color c) {
        var t = Point(n, p);
        var b = Box("Beacon", p + Vector3.up * 5, V(.4f, 4, .4f), c);
        Object.DestroyImmediate(b.GetComponent<Collider>()); b.transform.SetParent(t);
    }
    // Road from a to b (also used for ramps), with a dashed centre line and two sidewalks.
    static void Road(Vector3 a, Vector3 b) {
        var rot = Quaternion.LookRotation(b - a); float len = Vector3.Distance(a, b);
        void Strip(string n, float side, float at, float y, Vector3 size, Color c) =>
            Box(n, a + rot * V(side, y, at), size, c).transform.rotation = rot;
        Strip("Road", 0, len / 2, -.2f, V(8, .5f, len), Asphalt);
        foreach (int s in new[] { -1, 1 }) Strip("Sidewalk", s * 4.6f, len / 2, -.12f, V(1.2f, .5f, len), Walk);
        for (float d = 3; d < len; d += 6) Strip("Lane", 0, d, .07f, V(.25f, .02f, 2.5f), Line);
    }
    static void Pad(TrapKind kind, Vector3 p, Vector3 size, Color c, Transform to = null) {
        var g = Box(kind.ToString(), p, size, c);
        g.GetComponent<Collider>().isTrigger = true;
        var t = g.AddComponent<Trap>(); t.kind = kind; t.destination = to;
    }
    static void Shock(Vector3 p) { var g = Box("ShockPlate", p, V(3, .15f, 3), Color.red); g.tag = "Respawn"; }
    static void Move(GameObject g, Vector3 offset, float period) { var m = g.AddComponent<Mover>(); m.offset = offset; m.period = period; }
    static void Car(Vector3 from, Vector3 to, float period, bool alongX) {
        var g = Box("Car", from + Vector3.up * .9f, alongX ? V(4, 1.5f, 2) : V(2, 1.5f, 4), Color.white);
        g.GetComponent<Collider>().isTrigger = true; g.AddComponent<Trap>().kind = TrapKind.Car;
        Move(g, to - from, period);
    }
    static void Tower(Vector3 basePos, float w, float h, float d, Color c) {
        Box("Building", basePos + V(0, h / 2, 0), V(w, h, d), c);
    }
    public static void Build() {
        Downtown(); UpperTown(); Underground(); LowerCity();
    }
    static void PostOffice() {
        Box("PO_Back", V(-53, 3, -15), V(1, 6, 16), Color.blue);
        Box("PO_Side", V(-47, 3, -23), V(12, 6, 1), Color.blue);
        Box("PO_Side", V(-47, 3, -7), V(12, 6, 1), Color.blue);
        Box("PO_Roof", V(-47, 6.2f, -15), V(13, .4f, 17), Color.white);
        Box("PO_Counter", V(-49, .6f, -15), V(1, 1.2f, 6), Color.white);
        for (int k = -2; k <= 2; k++) Box("Can", V(-49, 1.5f, -15 + k), V(.3f, .6f, .3f), Color.green);
    }
    static void Garage(Vector3 p) {
        Box("GarageWall", p + V(0, 2.5f, 9), V(16, 5, 1), Wall);
        foreach (int s in new[] { -8, 8 }) Box("GarageWall", p + V(s, 2.5f, 3), V(1, 5, 12), Wall);
        Box("GarageRoof", p + V(0, 5.2f, 3), V(17, .4f, 13), Color.red);
    }
    static void Downtown() {
        Area("Downtown");
        Box("Ground", V(0, -.55f, 0), V(120, 1, 120), C(.25f, .3f, .28f));
        foreach (float k in new[] { -30f, 0, 30 }) { Road(V(k, 0, -60), V(k, 0, 60)); Road(V(-60, .01f, k), V(60, .01f, k)); }
        var rng = new System.Random(7);
        float[] at = { -45, -15, 15, 45 };
        for (int i = 0; i < 16; i++) {
            var p = V(at[i % 4], 0, at[i / 4]);
            var tint = Color.HSVToRGB(.55f + i * .012f, .35f, .45f + i % 3 * .12f);
            if (i == 4) { PostOffice(); continue; }
            if (i == 15) { Garage(p); continue; }
            if (i == 5) { // plaza with jump pads up to a billboard
                Pad(TrapKind.JumpPad, p + V(-5, .2f, 0), V(3, .3f, 3), Orange);
                Box("AdSlot_Plaza", p + V(2, 7, 0), V(8, .5f, 8), Color.magenta); continue; }
            if (i == 10) { // park: mud ponds and a fan
                Pad(TrapKind.Mud, p + V(-4, .2f, 3), V(9, .3f, 6), Brown);
                Pad(TrapKind.Fan, p + V(5, 5, -4), V(3, 10, 3), Sky); continue; }
            float h = 4 + rng.Next(8), w = 9 + rng.Next(8);
            if (i % 3 == 0) { Tower(p + V(-5, 0, 0), 7, h, w, tint); Tower(p + V(5, 0, 0), 7, h * .6f, 10, tint); Box("Bridge", p + V(0, h * .6f, 0), V(4, .3f, 2), Wall); }
            else if (i % 3 == 1) { Tower(p, w, h * .5f, w, tint); Box("Penthouse", p + V(2, h * .5f + 1, 2), V(5, 2, 5), Wall); }
            else Tower(p, w, h, 8 + rng.Next(7), tint);
        }
        Pad(TrapKind.Boost, V(-15, .15f, 0), V(8, .15f, 4), Color.cyan);
        Pad(TrapKind.Boost, V(30, .15f, 15), V(4, .15f, 8), Color.cyan);
        Shock(V(0, .15f, -18)); Shock(V(18, .15f, 30));
        Car(V(-55, 0, 2), V(55, 0, 2), 16, true); Car(V(55, 0, -32), V(-55, 0, -32), 12, true);
        Car(V(-28, 0, 55), V(-28, 0, -55), 14, false); Car(V(32, 0, -55), V(32, 0, 55), 19, false);
        Mark("PostOffice", V(-46, 1, -15), Color.blue); Mark("Garage", V(45, 1, 45), C(.5f, 0, 0));
        Point("PostSpawn", V(-45, 0, -19)); Point("ThiefSpawn", V(38, 0, 45)); Point("ExitReturn", V(3, 0, 15));
        Mark("Delivery_0", V(45, 1, -45), Color.green); Mark("Delivery_1", V(-45, 1, 45), Color.green);
        Vector3[] portals = { V(-30, .1f, -30), V(30, .1f, 30), V(0, .1f, 0), V(-30, .1f, 30), V(30, .1f, -30) };
        for (int i = 0; i < 5; i++) Point("PortalSpot_" + i, portals[i]);
    }
    static void UpperTown() { // terraces, skybridges, fans
        Area("UpperTown");
        Road(V(0, 0, 60), V(0, 12, 120));
        Box("Ground", V(0, 11.45f, 170), V(120, 1, 100), C(.7f, .65f, .6f));
        Road(V(0, 12, 120), V(0, 12, 215)); Road(V(-55, 12.01f, 165), V(55, 12.01f, 165));
        for (int i = 0; i < 4; i++) {
            float x = -45 + i * 12, h = 3 + i * 2;
            Tower(V(x, 12, 140), 8, h, 8, C(.85f, .6f + i * .08f, .55f));
            if (i < 3) Box("SkyBridge", V(x + 6, 12 + h, 140), V(4, .3f, 2), Wall);
        }
        for (int i = 0; i < 5; i++) Box("Terrace", V(14 + i * 8, 13 + i, 190), V(8, 2 + i * 2, 18 - i * 2), C(.6f, .5f + i * .08f, .75f));
        Box("ClockTower", V(-35, 27, 195), V(8, 30, 8), Wall);
        Pad(TrapKind.Fan, V(-27, 27, 195), V(5, 30, 5), Sky);
        Box("AdSlot_Sky", V(35, 24, 135), V(16, 8, .5f), Color.magenta);
        Pad(TrapKind.JumpPad, V(8, 12.2f, 150), V(3, .3f, 3), Orange);
        Shock(V(-8, 12.15f, 185)); Car(V(-52, 12, 167), V(52, 12, 167), 15, true);
        Mark("Delivery_2", V(46, 23, 190), Color.green); Mark("Delivery_3", V(-35, 43, 195), Color.green);
    }
    static void Underground() { // stacked maze; climb the roofs to the exit teleporter
        Area("Underground");
        Road(V(-60, 0, 0), V(-130, -20, 0));
        Box("Ground", V(-180, -20.55f, 0), V(100, 1, 100), C(.07f, .06f, .1f));
        Road(V(-130, -20, 0), V(-225, -20, 0));
        for (int i = 0; i < 9; i++) {
            float h = 1.5f * (i + 1), x = -145 - i * 8, z = 14 + i % 2 * 5;
            Box("StackedHouse", V(x, -20 + h / 2, z), V(6, h, 6), Color.HSVToRGB(.07f, .6f, .3f + i * .05f));
        }
        for (int i = 0; i < 10; i++) Box("PipeBlock", V(-140 - i * 9, -18 + i % 3, -16 - i * 13 % 25), V(5, 4 + i % 3 * 2, 7 + i % 4 * 3), Wall);
        for (int i = 0; i < 5; i++) Box("VanishingPlatform", V(-205 + i * 7, -6.5f, 6), V(4, .4f, 4), Teal).AddComponent<Blink>().phase = i * .8f;
        Pad(TrapKind.Mud, V(-175, -19.8f, 0), V(8, .3f, 8), Brown);
        Shock(V(-200, -19.85f, 0));
        Point("UndergroundSpawn", V(-138, -20, 8)); Mark("UndergroundExit", V(-209, -5.5f, 14), Purple);
        Mark("Delivery_4", V(-220, -19, -46), Color.green); Mark("Delivery_5", V(-177, -5, 6), Color.green);
        var up = Point("ToDowntown", V(-6, 0, -6)); var down = Point("ToUnderground", V(-138, -20, -8));
        Pad(TrapKind.Teleport, V(-54, .3f, -8), V(3, .4f, 3), Purple, down);
        Pad(TrapKind.Teleport, V(-224, -19.7f, 8), V(3, .4f, 3), Purple, up);
        var sky = Point("ToUpperTown", V(8, 12, 128)); var back = Point("FromUpperTown", V(8, 0, 50));
        Pad(TrapKind.Teleport, V(8, .3f, 56), V(3, .4f, 3), Purple, sky);
        Pad(TrapKind.Teleport, V(8, 12.3f, 122), V(3, .4f, 3), Purple, back);
    }
    static void LowerCity() { // industrial danger zone with hunters
        Area("LowerCity");
        Road(V(60, 0, 0), V(100, -8, 0));
        Box("Ground", V(150, -8.55f, 0), V(100, 1, 100), C(.22f, .17f, .14f));
        Road(V(100, -8, 0), V(195, -8, 0));
        for (int i = 0; i < 6; i++) {
            Box("Container", V(112 + i * 15, -6.5f, 16 + i % 2 * 8), V(10, 3, 4), C(.45f, .25f + i * .04f, .15f));
            var h = Box("Hunter", V(110 + i * 14, -7, -18), V(1, 2, 1), Color.red);
            h.tag = "Respawn"; Object.DestroyImmediate(h.GetComponent<Collider>()); Move(h, V(0, 0, 12), 6 + i);
        }
        Tower(V(130, -8, -36), 20, 9, 12, Wall); Tower(V(175, -8, 36), 12, 14, 12, C(.35f, .3f, .25f));
        Box("CraneArm", V(155, 4, 0), V(3, .5f, 40), Wall);
        Pad(TrapKind.JumpPad, V(155, -7.8f, 22), V(3, .3f, 3), Orange);
        Pad(TrapKind.Mud, V(140, -7.8f, -6), V(10, .3f, 4), Brown);
        Mark("Delivery_6", V(190, -7, -38), Color.green); Mark("Delivery_7", V(175, 7, 36), Color.green);
    }
}
