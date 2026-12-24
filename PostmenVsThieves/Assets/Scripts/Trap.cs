using UnityEngine;
public enum TrapKind { JumpPad, Boost, Mud, Fan, Teleport, Car }
public class Trap : MonoBehaviour { public TrapKind kind; public Transform destination; }
