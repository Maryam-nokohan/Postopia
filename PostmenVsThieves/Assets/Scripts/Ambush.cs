using Unity.Netcode;
using UnityEngine;
// The surprise portal: it opens right in front of you and drags you in. No warning, no escape.
public partial class Player {
    const float PullSeconds = .9f, PortalAhead = 2.5f;
    bool ambushQueued; float pull = -1; Vector3 pullFrom, pullTo;

    [ClientRpc] public void AmbushClientRpc() { if (IsLocal) ambushQueued = true; }

    // true while the portal has control of you: keys, mouse and pause are all ignored
    bool AmbushUpdate(Game g) {
        if (!g.running.Value) { // the match ended
            if (pull >= 0) cc.enabled = true;
            pull = -1; ambushQueued = false;
            return false;
        }
        if (pull < 0) {
            if (!ambushQueued || intro) return false;
            ambushQueued = false; BeginAmbush();
        }
        pull += Time.deltaTime / PullSeconds;
        // it opens first, then drags you in
        transform.position = Vector3.Lerp(pullFrom, pullTo, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, pull)));
        pitch = Mathf.Lerp(pitch, 30, 1 - Mathf.Exp(-8 * Time.deltaTime));
        cam.transform.localEulerAngles = new Vector3(pitch, 0, 0);
        if (pull < 1) return true;
        pull = -1; cc.enabled = true;
        pitch = 0; cam.transform.localEulerAngles = Vector3.zero;
        Go("UndergroundSpawn", "SURPRISE PORTAL! Find the glowing exit.");
        return true;
    }

    void BeginAmbush() {
        // close everything and get off the wall
        SetPause(false); SetBag(false); if (mapOpen) SetMap(false);
        EndWallWalk(Vector3.zero, true);
        laptopOut = false; laptopTime = 0; if (laptop) laptop.gameObject.SetActive(false);
        knock = Vector3.zero; vy = 0; pending = null; camEase = 1;

        const int solid = ~(1 << 2);
        var ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        var from = transform.position;
        float reach = PortalAhead;
        if (Physics.Raycast(from, ahead, out var wall, reach + .6f, solid, QueryTriggerInteraction.Ignore))
            reach = Mathf.Max(.3f, wall.distance - .6f); // keep it on this side of the wall
        var spot = from + ahead * reach;
        spot.y = Physics.Raycast(spot, Vector3.down, out var floor, 6, solid, QueryTriggerInteraction.Ignore) ? floor.point.y + .05f : from.y - 1;

        pullFrom = from; pullTo = spot + Vector3.up; pull = 0; cc.enabled = false;
        PortalFx.Flash(spot);
        AmbushServerRpc(spot);
    }

    [ServerRpc] void AmbushServerRpc(Vector3 spot) {
        // nobody can stone or tongue you while the portal is pulling
        safeUntilTime.Value = System.Math.Max(safeUntilTime.Value, Game.I.Now + 2);
        AmbushSeenClientRpc(spot);
    }
    [ClientRpc] void AmbushSeenClientRpc(Vector3 spot) { if (!IsLocal) PortalFx.Flash(spot); }
}
