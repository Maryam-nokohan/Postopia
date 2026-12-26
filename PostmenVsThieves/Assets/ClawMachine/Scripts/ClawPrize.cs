using UnityEngine;

// Pivot of this object is the bottom centre of the item.
public class ClawPrize : MonoBehaviour
{
    public string id;
    public string label;
    public float height = 0.1f;
    public bool InMachine { get; private set; } = true;

    Vector3 homePos; Quaternion homeRot; Transform homeParent; Vector3 homeScale;

    void Awake()
    {
        homePos = transform.position; homeRot = transform.rotation;
        homeParent = transform.parent; homeScale = transform.localScale;
    }

    public void Take() { InMachine = false; }

    public void Restock()
    {
        transform.SetParent(homeParent);
        transform.SetPositionAndRotation(homePos, homeRot);
        transform.localScale = homeScale;
        gameObject.SetActive(true);
        InMachine = true;
    }
}
