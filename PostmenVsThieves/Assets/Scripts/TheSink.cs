using System.IO;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
// The Sink: misty rooftops deep under the city, built from Resources/Sink/TheSink.bytes (Postopia "The Sink V2").
public static class TheSink {
    public const float Y = -200;               // far below the city, so neither can see the other
    public const float Fallen = Y - 7;         // lower than this and you fell off the roofs
    public static readonly Vector3 Start = new(-2, Y, 0), Exit = new(12, Y + 3, 39), Middle = new(5, Y, 20);
    static readonly Color Mist = new(.12f, .31f, .235f);
    static readonly Vector3 Body = new(5, -1, 7), Head = new(5, .25f, 7.05f); // where the package put the monster

    static Vector3 Read3(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    public static void Build() {
        GameObject.Find("UndergroundSpawn").transform.position = Start;
        GameObject.Find("UndergroundExit").transform.position = Exit;
        var data = Resources.Load<TextAsset>("Sink/TheSink");
        if (!data) { Debug.LogError("Resources/Sink/TheSink.bytes is missing"); return; }
        var paint = new Material(Resources.Load<Shader>("Sink/SinkMist")); paint.SetFloat("_Floor", Y);
        var root = new GameObject("TheSink").transform; root.position = Vector3.up * Y;
        var monster = new GameObject("Clinger").AddComponent<Clinger>(); monster.paint = paint;
        monster.transform.position = root.position + Body;
        using var r = new BinaryReader(new MemoryStream(data.bytes));
        for (int part = r.ReadInt32(); part > 0; part--) {
            string label = Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()));
            bool skull = label is "Clinger head" or "Clinger fins", creature = label.StartsWith("Clinger");
            var pivot = skull ? Head : creature ? Body : Vector3.zero;
            int size = r.ReadInt32(), len = r.ReadInt32();
            var v = new Vector3[size]; var c = new Color32[size]; var tri = new int[len];
            for (int i = 0; i < size; i++) { v[i] = Read3(r) - pivot; var p = Read3(r); c[i] = new Color(p.x, p.y, p.z, 1); }
            for (int i = 0; i < len; i++) tri[i] = r.ReadInt32();
            var mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32, vertices = v, colors32 = c, triangles = tri };
            mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            var o = new GameObject(label); o.transform.SetParent(creature ? monster.transform : root); o.transform.position = root.position + pivot;
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = o.AddComponent<MeshRenderer>(); look.sharedMaterial = paint; look.shadowCastingMode = ShadowCastingMode.Off;
            if (label == "Clinger head") monster.head = o.transform;
            if (label == "Clinger fins") o.transform.SetParent(monster.head, true);
        }
        for (int box = r.ReadInt32(); box > 0; box--) {
            Vector3 at = Read3(r), size = Read3(r), forward = Read3(r);
            var o = new GameObject(size.y < 1 ? "Plank" : "Roof"); o.transform.SetParent(root, false);
            o.transform.localPosition = at; o.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            o.AddComponent<BoxCollider>().size = size;
        }
        Resources.UnloadAsset(data);
    }
    // green mist instead of the sky, and nothing drawn beyond it
    public static void View(Camera cam, bool under) {
        if ((cam.clearFlags == CameraClearFlags.SolidColor) == under) return;
        cam.clearFlags = under ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
        cam.backgroundColor = Mist; cam.farClipPlane = under ? 170 : 700;
    }
}

public partial class Player {
    void SinkUpdate() {
        bool under = Zones.Sink(transform.position);
        TheSink.View(cam, under);
        if (!under || pull >= 0 || transform.position.y > TheSink.Fallen) return;
        Teleport(Game.Mark("UndergroundSpawn")); knock = Vector3.zero; WarpFx();
        Say("You fell into the mist!"); FellServerRpc();
    }
    [ServerRpc] void FellServerRpc() {
        if (!carrying.Value) return;
        carrying.Value = false; streak.Value = 0;
        TellClientRpc("You fell into the mist and lost your package!");
    }
    [ClientRpc] public void LashedClientRpc(Vector3 away) {
        if (!IsLocal || pull >= 0) return;
        EndWallWalk(Vector3.zero, true);
        knock = away * 13; vy = 5;
        Flash(new Color(1, .15f, .2f), "LASHED!"); Sound.Play("dizzy");
    }
}

// What the monster is doing. The server decides, every computer draws it from these four values.
public struct ClingerState : INetworkSerializable, System.IEquatable<ClingerState> {
    public int phase, den, next; public double since; public Vector3 aim;
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter {
        s.SerializeValue(ref phase); s.SerializeValue(ref den); s.SerializeValue(ref next); s.SerializeValue(ref since); s.SerializeValue(ref aim);
    }
    public bool Equals(ClingerState o) => phase == o.phase && den == o.den && next == o.next && since == o.since && aim == o.aim;
}
public partial class Game { public NetworkVariable<ClingerState> clinger = new(); }
