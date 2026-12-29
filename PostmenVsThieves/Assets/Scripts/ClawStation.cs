using System.Collections;
using System.Linq;
using UnityEngine;
// A gadget machine. Postmen have the claw machine, thieves have the Shady Stash vending machine.
// The server decides who plays and what they win; every player sees it move.
public class ClawStation : MonoBehaviour {
    public bool thieves;
    public Transform body;              // the visible machine
    public ClawMachineController claw;  // only the postman machine has one
    [System.NonSerialized] public ulong buyer;
    [System.NonSerialized] public Item prize;       // server only
    [System.NonSerialized] public double busyUntil; // server only
    GameObject waiting; Coroutine dropping; bool busy;

    public int Price => thieves ? 15 : 10;
    public bool Busy => claw ? claw.Busy : busy;
    public bool Ready => claw ? claw.PrizeWaiting : waiting && !busy;

    // same order on every computer
    static ClawStation[] cache;
    public static ClawStation[] All {
        get {
            if (cache == null || cache.Length == 0 || !cache[0]) cache = FindObjectsOfType<ClawStation>().OrderBy(s => s.transform.position.x).ThenBy(s => s.transform.position.z).ToArray();
            return cache;
        }
    }
    public static ClawStation Nearest(Vector3 p) {
        foreach (var s in All) if (s.InReach(p)) return s;
        return null;
    }
    public bool InReach(Vector3 p) {
        var d = body.position - p;
        return Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).magnitude < 2.8f;
    }
    void Empty() {
        if (claw) { if (claw.PrizeWaiting) claw.CollectPrize().Restock(); return; }
        if (dropping != null) StopCoroutine(dropping);
        busy = false;
        if (waiting) Destroy(waiting);
    }
    public void Play(Item item, ulong who) {
        Empty(); buyer = who;
        if (claw) claw.PlayAttempt(claw.prizes.FindIndex(p => p.id == item.ToString() && p.InMachine));
        else dropping = StartCoroutine(Drop(item));
    }
    // the item slides off a shelf and falls behind the TAKE flap
    IEnumerator Drop(Item item) {
        busy = true;
        var prefab = Resources.Load<GameObject>("Gadgets/" + item);
        if (prefab) {
            waiting = Instantiate(prefab, body, false); Pv.Swap(waiting, item.ToString()); // the can, not the old bottle
            var shelf = new Vector3(Random.Range(-.3f, .3f), .55f + .31f * Random.Range(1, 5), 0);
            var edge = new Vector3(shelf.x, shelf.y, -.2f);
            var tray = new Vector3(0, .2f, -.34f);
            for (float t = 0; t < 1; t += Time.deltaTime * 1.5f) { waiting.transform.localPosition = Vector3.Lerp(shelf, edge, t); yield return null; }
            for (float t = 0; t < 1; t += Time.deltaTime * 1.7f) {
                waiting.transform.localPosition = new Vector3(Mathf.Lerp(edge.x, tray.x, t), Mathf.Lerp(edge.y, tray.y, t * t), Mathf.Lerp(edge.z, tray.z, t));
                yield return null;
            }
            waiting.transform.localPosition = tray;
        } else waiting = new GameObject("Prize");
        busy = false;
    }
    public void Taken() { Empty(); buyer = ulong.MaxValue; }
}
