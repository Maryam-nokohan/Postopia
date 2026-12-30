using UnityEngine;
// Three separate places: the town, downtown, and The Sink under the city.
// Only portals lead from the town to the other two, and they pick one at random. A glowing exit leads back.
public static class Zones {
    public const float Border = -232;          // downtown is south of this line
    const float Thick = 4, Tall = 60;
    const int TownDeliveries = 4;              // Delivery_0..3 are in the town, 4..7 downtown
    static readonly Color Neon = new(.75f, .3f, 1);

    public static bool Sink(Vector3 p) => p.y < -5;
    public static bool Downtown(Vector3 p) => !Sink(p) && p.z < Border;
    public static bool Town(Vector3 p) => !Sink(p) && p.z >= Border;
    public static bool Same(Vector3 a, Vector3 b) => Sink(a) == Sink(b) && Downtown(a) == Downtown(b);

    // the way back to the town from here; null when you are in the town
    public static string Exit(Vector3 p) => Sink(p) ? "UndergroundExit" : Downtown(p) ? "DowntownExit" : null;
    // where a portal drops you
    public static string Random(out string say) {
        if (Arena.Small || UnityEngine.Random.value < .5f) { say = "THE SINK! Watch the monster. Find the glowing exit."; return "UndergroundSpawn"; }
        say = "DOWNTOWN! Cowboys live here. Find the glowing exit.";
        return "Delivery_" + new[] { 4, 5, 7 }[UnityEngine.Random.Range(0, 3)];
    }
    public static int NextDelivery() => UnityEngine.Random.Range(0, TownDeliveries); // nobody can walk downtown

    // ---------- called once by Globe, before it cuts and copies the city ----------
    public static void Build(Transform city) {
        Pave(city);
        RemoveCave(city);
        TheSink.Build();
        var exit = new GameObject("DowntownExit").transform; exit.SetParent(city);
        exit.position = GameObject.Find("Delivery_6").transform.position;
        // the town, seen from above: downtown in the south, and the loop used to join its far side to the town's north
        Wall(Border, "PORTALS ONLY"); Wall(Globe.MaxZ + Thick / 2, "ROAD CLOSED"); Wall(Globe.MinZ - Thick / 2, "ROAD CLOSED");
    }

    // the drain stairs left holes in the road: close them with the same asphalt
    static void Pave(Transform city) {
        var geometry = city.Find("Geometry");
        foreach (Transform t in city) {
            if (t.name != "StairRamp" || !t.TryGetComponent<BoxCollider>(out var ramp)) continue;
            var b = ramp.bounds; t.gameObject.SetActive(false);
            var size = new Vector3(11, .2f, 4); var at = new Vector3(b.max.x - 4.5f, 0, b.center.z);
            Material road = null; float top = -.03f;
            if (Physics.Raycast(at + new Vector3(0, 1.5f, -3.2f), Vector3.down, out var hit, 3, ~(1 << 2), QueryTriggerInteraction.Ignore)) {
                top = hit.point.y; if (hit.collider.TryGetComponent<Renderer>(out var r)) road = r.sharedMaterial;
            }
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "RoadPatch"; slab.transform.SetParent(geometry);
            slab.transform.position = new Vector3(at.x, top - size.y / 2 + .004f, at.z); slab.transform.localScale = size;
            if (road) slab.GetComponent<Renderer>().sharedMaterial = road;
            var mesh = slab.GetComponent<MeshFilter>().mesh; var v = mesh.vertices; var uv = new Vector2[v.Length]; // same texture grid as the street
            for (int i = 0; i < v.Length; i++) { var w = slab.transform.TransformPoint(v[i]); uv[i] = new Vector2(w.x / 4, w.z / 4); }
            mesh.uv = uv;
        }
    }
    static void RemoveCave(Transform city) {
        foreach (Transform t in city.Find("Geometry")) {
            if (!t.TryGetComponent<Renderer>(out var r)) continue;
            var b = r.bounds;
            if (t.name.StartsWith("B_DrainStair") || (b.min.y < -4 && b.max.y < 0)) t.gameObject.SetActive(false);
        }
        foreach (Transform t in city) if (t.position.y < -5 && !t.name.StartsWith("Underground") && t.name != "Geometry") t.gameObject.SetActive(false); // steam
        foreach (var l in Object.FindObjectsOfType<Light>()) if (l.type != LightType.Directional && l.transform.position.y < -3) l.gameObject.SetActive(false);
    }

    // an energy wall: solid for players, cars drive through it
    static Texture2D stripes;
    static void Wall(float z, string words) {
        const float Wide = Globe.W + 40;
        var wall = new GameObject("Edge"); wall.transform.position = new Vector3(0, Tall / 2 - 5, z); // "Edge": magnetic shoes don't stick to it
        wall.AddComponent<BoxCollider>().size = new Vector3(Wide, Tall, Thick);
        if (!stripes) {
            stripes = new Texture2D(64, 64) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) {
                float fade = Mathf.Pow(1 - y / 63f, 1.6f); bool line = (x + y) % 32 < 7;
                stripes.SetPixel(x, y, new Color(1, 1, 1, fade * (line ? .75f : .28f)));
            }
            stripes.Apply();
        }
        var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = stripes, color = Neon };
        const float High = 9;
        foreach (int side in new[] { -1, 1 }) {
            var sheet = new GameObject("Glow"); sheet.transform.SetParent(wall.transform, false);
            sheet.transform.localPosition = new Vector3(0, 5 - Tall / 2, side * Thick / 2);
            var mesh = new Mesh {
                vertices = new[] { new Vector3(-Wide / 2, 0), new Vector3(-Wide / 2, High), new Vector3(Wide / 2, High), new Vector3(Wide / 2, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(Wide / High, 1), new Vector2(Wide / High, 0) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh; sheet.AddComponent<MeshRenderer>().sharedMaterial = mat;
            for (int x = -240; x <= 240; x += 60) {
                var sign = new GameObject("Sign").AddComponent<TextMesh>(); sign.transform.SetParent(sheet.transform, false);
                sign.transform.localPosition = new Vector3(x, 4.2f, side * .15f); sign.transform.localRotation = Quaternion.Euler(0, side > 0 ? 180 : 0, 0);
                Fx.SetFont(sign); sign.text = words; sign.anchor = TextAnchor.MiddleCenter; sign.fontSize = 80; sign.characterSize = .1f; sign.color = Color.white;
            }
        }
        wall.AddComponent<Shimmer>().mat = mat;
    }
}
public class Shimmer : MonoBehaviour {
    public Material mat;
    void Update() => mat.mainTextureOffset = new Vector2(Time.time * .06f, 0);
}
