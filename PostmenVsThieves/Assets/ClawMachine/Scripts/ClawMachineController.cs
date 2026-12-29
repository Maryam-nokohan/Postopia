using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ClawMachineController : MonoBehaviour
{
    [Header("Moving parts")]
    public Transform bridge, carriage, head, cable;
    public Transform[] fingers;
    [Header("Markers")]
    public Transform left, right, front, back, cableTop, tray;
    [Header("Prizes")]
    public List<ClawPrize> prizes = new List<ClawPrize>();
    [Header("Tuning")]
    public int price = 10;
    public float travelSpeed = 0.45f, dropSpeed = 0.4f;
    public float openAngle = 28f, closedAngle = -14f;

    public const float Hurry = 3f; // higher = faster claw (1 = the old speed)

    public bool Busy { get; private set; }
    public ClawPrize WaitingPrize { get; private set; }
    public bool PrizeWaiting => WaitingPrize != null;

    Vector3 widthAxis, depthAxis, up;
    Vector3 bridge0, carriage0, head0, cableTop0;
    Vector3[] fingerOffset, fingerAxis;
    Quaternion[] fingerRot;
    float w, d, drop, angle;
    ClawPrize held;
    Vector3 heldOffset;

    void Awake()
    {
        up = transform.up;
        widthAxis = (right.position - left.position).normalized;
        depthAxis = (back.position - front.position).normalized;
        bridge0 = bridge.position; carriage0 = carriage.position;
        head0 = head.position; cableTop0 = cableTop.position;
        fingerOffset = new Vector3[fingers.Length];
        fingerAxis = new Vector3[fingers.Length];
        fingerRot = new Quaternion[fingers.Length];
        for (int i = 0; i < fingers.Length; i++)
        {
            fingerOffset[i] = fingers[i].position - head0;
            fingerRot[i] = fingers[i].rotation;
            fingerAxis[i] = Vector3.Cross(up, Vector3.ProjectOnPlane(fingerOffset[i], up).normalized);
        }
        Apply();
    }

    // Returns null on success, otherwise the reason.
    public string TryPlay(PlayerWallet wallet)
    {
        if (Busy) return "Machine is busy";
        if (PrizeWaiting) return "Take your prize first";
        var pool = prizes.FindAll(p => p.InMachine);
        if (pool.Count == 0)
        {
            Restock();
            pool = prizes.FindAll(p => p.InMachine);
        }
        if (pool.Count == 0) return "Machine is empty";
        if (!wallet.TrySpend(price)) return "Not enough credits";
        PlayAttempt(prizes.IndexOf(pool[Random.Range(0, pool.Count)]));
        return null;
    }

    // Multiplayer hook: the server picks the index, every client calls this with it.
    public void PlayAttempt(int index)
    {
        if (Busy || PrizeWaiting || index < 0 || index >= prizes.Count || !prizes[index].InMachine) return;
        StartCoroutine(Sequence(prizes[index]));
    }

    public void Restock()
    {
        foreach (var p in prizes) if (!p.InMachine && !p.gameObject.activeSelf) p.Restock();
    }

    public ClawPrize CollectPrize()
    {
        var p = WaitingPrize;
        WaitingPrize = null;
        return p;
    }

    IEnumerator Sequence(ClawPrize prize)
    {
        Busy = true;
        prize.Take();
        Vector3 bottom = prize.transform.position;
        Vector3 rel = bottom - head0;

        yield return Fingers(openAngle);
        yield return MovePlanar(Vector3.Dot(rel, widthAxis), Vector3.Dot(rel, depthAxis));

        float bottomH = Vector3.Dot(rel, up);   // negative: below the resting claw
        float headH = Mathf.Max(bottomH + prize.height + 0.11f, bottomH + 0.215f);
        yield return MoveDrop(Mathf.Max(0f, -headH));
        yield return new WaitForSeconds(0.25f / Hurry);

        // Grab: the item is pulled into the fingers and then follows the claw
        held = prize;
        heldOffset = prize.transform.position - head.position;
        Vector3 from = heldOffset, to = -up * (0.09f + prize.height);
        yield return Fingers(closedAngle);
        for (float t = 0; t < 1f; t += Time.deltaTime * 5f * Hurry)
        {
            heldOffset = Vector3.Lerp(from, to, t);
            Apply();
            yield return null;
        }
        heldOffset = to;

        yield return MoveDrop(0f);
        yield return MovePlanar(0f, 0f);
        yield return new WaitForSeconds(0.3f / Hurry);

        // Release: fall down the chute into the tray
        held = null;
        yield return Fingers(openAngle);
        Vector3 start = prize.transform.position;
        float distance = Vector3.Dot(start - tray.position, up), speed = 0f, fallen = 0f;
        while (fallen < distance)
        {
            speed += 4f * Hurry * Hurry * Time.deltaTime;
            fallen = Mathf.Min(distance, fallen + speed * Time.deltaTime);
            prize.transform.position = start - up * fallen;
            yield return null;
        }
        yield return Fingers(0f);
        WaitingPrize = prize;
        Busy = false;
    }

    IEnumerator MovePlanar(float tw, float td)
    {
        while (!Mathf.Approximately(w, tw) || !Mathf.Approximately(d, td))
        {
            w = Mathf.MoveTowards(w, tw, travelSpeed * Hurry * Time.deltaTime);
            d = Mathf.MoveTowards(d, td, travelSpeed * Hurry * Time.deltaTime);
            Apply();
            yield return null;
        }
    }

    IEnumerator MoveDrop(float target)
    {
        while (!Mathf.Approximately(drop, target))
        {
            drop = Mathf.MoveTowards(drop, target, dropSpeed * Hurry * Time.deltaTime);
            Apply();
            yield return null;
        }
    }

    IEnumerator Fingers(float target)
    {
        while (!Mathf.Approximately(angle, target))
        {
            angle = Mathf.MoveTowards(angle, target, 80f * Hurry * Time.deltaTime);
            Apply();
            yield return null;
        }
    }

    void Apply()
    {
        Vector3 planar = widthAxis * w + depthAxis * d;
        bridge.position = bridge0 + depthAxis * d;
        carriage.position = carriage0 + planar;
        head.position = head0 + planar - up * drop;
        for (int i = 0; i < fingers.Length; i++)
        {
            fingers[i].position = head.position + fingerOffset[i];
            fingers[i].rotation = Quaternion.AngleAxis(-angle, fingerAxis[i]) * fingerRot[i];
        }
        Vector3 a = cableTop0 + planar, b = head.position + up * 0.06f;
        cable.position = (a + b) * 0.5f;
        cable.rotation = Quaternion.FromToRotation(Vector3.up, up);
        cable.localScale = new Vector3(0.012f, Vector3.Distance(a, b) * 0.5f, 0.012f);
        if (held != null) held.transform.position = head.position + heldOffset;
    }
}
