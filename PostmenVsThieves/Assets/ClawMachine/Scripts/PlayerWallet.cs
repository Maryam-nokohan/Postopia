using UnityEngine;

// Replace with your game's own currency by changing TrySpend.
public class PlayerWallet : MonoBehaviour
{
    public int credits = 100;

    public bool TrySpend(int amount)
    {
        if (credits < amount) return false;
        credits -= amount;
        return true;
    }
}
