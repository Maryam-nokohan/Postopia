using UnityEngine;
// The Post Office shop: shelves stocked with every drink and crisp, using the same models as the package.
public static class Shop {
    static GameObject root;
    public static void Build() {
        if (root) return;
        var mark = GameObject.Find("PostOffice"); if (!mark) return;
        var from = mark.transform.position + Vector3.up * .8f;
        // stand the shelves against the nearest wall
        Vector3 wall = from + Vector3.forward * 5, normal = Vector3.back; float best = 16;
        for (int i = 0; i < 16; i++) {
            var d = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward;
            if (Physics.Raycast(from, d, out var hit, best, ~(1 << 2), QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < .2f) {
                best = hit.distance; wall = hit.point; normal = hit.normal;
            }
        }
        float ground = Physics.Raycast(wall + normal * .6f, Vector3.down, out var g, 5, ~(1 << 2), QueryTriggerInteraction.Ignore) ? g.point.y : 0;
        root = new GameObject("PostOfficeShop");
        root.transform.position = new Vector3(wall.x, ground, wall.z) + normal * .45f;
        root.transform.rotation = Quaternion.LookRotation(normal);
        var wood = new Color(.35f, .18f, .5f); var lit = new Color(.2f, .9f, 1);
        Block(new Vector3(0, 1.35f, -.34f), new Vector3(4.6f, 2.7f, .08f), wood);
        foreach (int s in new[] { -1, 1 }) Block(new Vector3(s * 2.3f, 1.35f, 0), new Vector3(.1f, 2.7f, .75f), wood);
        float[] shelf = { .5f, 1.25f, 2f };
        foreach (var y in shelf) { Block(new Vector3(0, y, 0), new Vector3(4.6f, .07f, .75f), wood); Block(new Vector3(0, y, .39f), new Vector3(4.6f, .05f, .02f), lit); }
        string[] cans = { "CanMare", "CanFake", "CanBoost" }, bags = { "ChipsCheese", "ChipsOnion", "ChipsChili" };
        for (int i = 0; i < 12; i++) {
            float x = -2.05f + i * .372f;
            Pv.Make(cans[i / 4], root.transform, new Vector3(x, shelf[1] + .035f, .08f), .42f, false, false);
            Pv.Make("CanMare", root.transform, new Vector3(x, shelf[0] + .035f, .08f), .42f, false, false);
        }
        for (int i = 0; i < 9; i++) Pv.Make(bags[i / 3], root.transform, new Vector3(-1.9f + i * .475f, shelf[2] + .035f, .05f), .55f, false, false);
        var sign = new GameObject("Sign").AddComponent<TextMesh>();
        sign.transform.SetParent(root.transform, false); sign.transform.localPosition = new Vector3(0, 3.05f, 0);
        sign.transform.localRotation = Quaternion.Euler(0, 180, 0);
        Fx.SetFont(sign); sign.text = "MARE & CRISPS"; sign.anchor = TextAnchor.MiddleCenter; sign.fontSize = 80; sign.characterSize = .06f; sign.color = new Color(.8f, 1, .2f);
        var solid = root.AddComponent<BoxCollider>(); solid.center = new Vector3(0, 1.35f, 0); solid.size = new Vector3(4.7f, 2.7f, .8f);
    }
    static void Block(Vector3 at, Vector3 size, Color c) => Fx.Block(PrimitiveType.Cube, root.transform, at, size, c, null);
}
