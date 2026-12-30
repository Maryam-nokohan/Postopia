using UnityEngine;
// Code-drawn effects. Sprites/Default is always included in builds and supports transparency.
public static class Fx {
    static Material soft, flat; static Texture2D puff;
    static Material Flat => flat ? flat : flat = new Material(Shader.Find("Sprites/Default"));
    static Material Soft {
        get {
            if (soft) return soft;
            puff = new Texture2D(64, 64);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                puff.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f)));
            puff.Apply();
            return soft = new Material(Shader.Find("Sprites/Default")) { mainTexture = puff };
        }
    }
    public static LineRenderer Circle(Transform parent, float radius, float width, Color c) {
        var l = new GameObject("Circle").AddComponent<LineRenderer>();
        l.transform.SetParent(parent, false); l.useWorldSpace = false; l.loop = true; l.sharedMaterial = Flat;
        l.startWidth = l.endWidth = width; l.startColor = l.endColor = c; l.positionCount = 48;
        for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; l.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius); }
        return l;
    }
    public static void Ring(Vector3 at, Color c, float size, float life) {
        var l = Circle(null, 1, .06f, c); l.transform.position = at;
        var g = l.gameObject.AddComponent<Expand>(); g.size = size; g.life = life; g.color = c;
    }
    public static ParticleSystem Particles(Vector3 at, Color c, float size, float speed, float life, float radius) {
        var ps = new GameObject("Fx").AddComponent<ParticleSystem>(); ps.transform.position = at;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.startColor = c; m.startSize = size; m.startSpeed = speed; m.startLifetime = life; m.loop = false; m.duration = 1;
        m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 600;
        var e = ps.emission; e.rateOverTime = 0;
        var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = radius;
        var fade = ps.colorOverLifetime; fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(.8f, .7f), new GradientAlphaKey(0, 1) });
        fade.color = g;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Soft;
        ps.Play();
        return ps;
    }
    public static void Burst(Vector3 at, Color c, int count) {
        var ps = Particles(at, c, .35f, 6, .7f, .3f);
        var m = ps.main; m.gravityModifier = 1;
        ps.Emit(count); Object.Destroy(ps.gameObject, 2);
    }
    public static void Smoke(Vector3 at) {
        var ps = Particles(at + Vector3.up, new Color(1, .72f, .12f, .9f), 3.5f, .5f, 5, 2.5f);
        var m = ps.main; // chips colours: every puff is somewhere between yellow and orange
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .85f, .15f, .9f), new Color(1, .5f, .05f, .9f));
        ps.Emit(140); Object.Destroy(ps.gameObject, 6);
    }
    public static GameObject Block(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, Texture2D logo) {
        var o = GameObject.CreatePrimitive(t); var col = o.GetComponent<Collider>(); col.enabled = false; Object.Destroy(col);
        o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale;
        var m = o.GetComponent<Renderer>().material; m.color = logo ? Color.white : c; if (logo) m.mainTexture = logo;
        return o;
    }
    public static void SetFont(TextMesh t) { // a TextMesh made from code has no font of its own
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.GetComponent<MeshRenderer>().sharedMaterial = t.font.material;
    }
    public static void Star(Transform parent) {
        var l = new GameObject("Star").AddComponent<LineRenderer>();
        l.transform.SetParent(parent, false); l.useWorldSpace = false; l.loop = true; l.sharedMaterial = Flat;
        l.startWidth = l.endWidth = .045f; l.startColor = l.endColor = new Color(1, .85f, .1f); l.positionCount = 10;
        for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5 + Mathf.PI / 2; l.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (i % 2 == 0 ? .16f : .07f)); }
    }
    public static Transform Cowboy() {
        var t = new GameObject("Cowboy").transform;
        var thief = Resources.Load<GameObject>("Thief/Thief");
        if (thief) ThiefAnim.Build(t, thief);
        else { // old block cowboy, only if the model is missing
        Color coat = new(.45f, .25f, .1f), hat = new(.25f, .13f, .05f), skin = new(.95f, .72f, .5f);
        Block(PrimitiveType.Capsule, t, new Vector3(0, .8f, 0), new Vector3(.7f, .6f, .5f), coat, null);
        Block(PrimitiveType.Sphere, t, new Vector3(0, 1.6f, 0), Vector3.one * .45f, skin, null);
        Block(PrimitiveType.Cylinder, t, new Vector3(0, 1.82f, 0), new Vector3(.85f, .03f, .85f), hat, null);
        Block(PrimitiveType.Cylinder, t, new Vector3(0, 1.98f, 0), new Vector3(.4f, .14f, .4f), hat, null);
        Block(PrimitiveType.Cube, t, new Vector3(0, 1.45f, .22f), new Vector3(.34f, .14f, .06f), Color.red, null);
        foreach (int s in new[] { -1, 1 }) Block(PrimitiveType.Cube, t, new Vector3(s * .42f, 1, .3f), new Vector3(.12f, .12f, .65f), coat, null);
        }
        t.gameObject.layer = 2; // ignored by the game's raycasts
        var body = t.gameObject.AddComponent<CapsuleCollider>(); body.center = Vector3.up; body.radius = .35f; body.height = 2;
        body.isTrigger = true; // a solid cowboy moved onto you shoves you into walls or up on his head
        t.gameObject.SetActive(false);
        return t;
    }
    public static void Stone(Vector3 a, Vector3 b, float seconds = 0) {
        var o = Slingshot.MakeStone(null, .2f); o.transform.position = a;
        o.AddComponent<Spin>();
        var trail = o.AddComponent<TrailRenderer>(); trail.sharedMaterial = Flat; trail.time = .12f;
        trail.startWidth = .09f; trail.endWidth = 0;
        trail.startColor = new Color(1, .9f, .6f, .7f); trail.endColor = new Color(1, .9f, .6f, 0);
        var f = o.AddComponent<Flight>(); f.from = a; f.to = b; f.duration = seconds;
    }
    public static void Spray(Vector3 at, Vector3 dir, Color c) {
        var ps = Particles(at, c, .45f, 11, .7f, .15f);
        ps.transform.rotation = Quaternion.LookRotation(dir);
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 28;
        ps.Emit(160); Object.Destroy(ps.gameObject, 2);
    }
}
