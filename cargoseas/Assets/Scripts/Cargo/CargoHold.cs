using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// The ship's container slots. Put on the Boat. Finds every child named slot_1, slot_2... (the greybox
/// builder and the artist doc both use these names), so swapping in the real model needs no setup.
/// A slot's transform is the centre of the container that sits in it, facing along the ship.
/// Which slot is taken comes from the containers themselves, so nothing here needs syncing.
/// </summary>
public class CargoHold : MonoBehaviour
{
    public static CargoHold I { get; private set; }

    private static readonly Regex SlotName = new Regex(@"^slot_(\d+)$");

    private Transform[] slots = new Transform[0];
    private Collider[] shipColliders = new Collider[0];

    public int SlotCount => slots.Length;

    private void Awake()
    {
        I = this;
        FindSlots();
        shipColliders = GetComponentsInChildren<Collider>(true);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    /// <summary>
    /// Find all the slot_N markers under the Boat and store them in order. Called on Awake, but can be called again if the ship model changes.
    /// </summary>
    public void FindSlots()
    {
        var found = new SortedDictionary<int, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            Match m = SlotName.Match(t.name);
            if (m.Success) found[int.Parse(m.Groups[1].Value)] = t;
        }
        slots = new Transform[found.Count];
        found.Values.CopyTo(slots, 0);
        if (slots.Length == 0) Debug.LogWarning("CargoHold: no slot_N markers under the Boat. Build the greybox ship first.", this);
    }

    /// <summary>
    /// Get the transform of the i-th slot, or null if it doesn't exist.
    /// </summary>
    /// <param name="index">The index of the slot.</param>
    /// <returns>The transform of the slot, or null if it doesn't exist.</returns>
    public Transform SlotTransform(int index) => index >= 0 && index < slots.Length ? slots[index] : null;

    /// <summary>
    /// True if the i-th slot is free (no container aboard or hooked). False if a container is in it or being lifted into it.
    /// </summary>
    /// <param name="index">The index of the slot.</param>
    /// <returns>True if the slot is free, false otherwise.</returns>
    public bool IsFree(int index)
    {
        foreach (CargoContainer c in CargoContainer.All)
            if (c.Slot == index && (c.Aboard || c.State == CargoContainer.CargoState.Hooked)) return false;
        return true;
    }

    /// <summary>
    /// Find the nearest free slot to a given position, within a certain radius. Returns -1 if none are free.
    /// </summary>
    /// <param name="pos">The position to search near.</param>
    /// <param name="radius">The search radius.</param>
    /// <returns>The index of the nearest free slot, or -1 if none are free.</returns>
    public int FindFreeSlotNear(Vector3 pos, float radius)
    {
        int best = -1;
        float bestSqr = radius * radius;
        for (int i = 0; i < slots.Length; i++)
        {
            Vector3 d = slots[i].position - pos;
            d.y = 0f; // height doesn't matter much: the crane operator lowers it toward the deck
            if (d.sqrMagnitude > bestSqr || !IsFree(i)) continue;
            // Must be roughly above the slot, not dangling below the deck beside the hull
            if (pos.y < slots[i].position.y - 1f) continue;
            best = i;
            bestSqr = d.sqrMagnitude;
        }
        return best;
    }

    /// <summary>
    /// Count how many containers are aboard the ship right now (any machine).
    /// </summary>
    /// <returns>The number of containers aboard.</returns>
    public int CountAboard()
    {
        int n = 0;
        foreach (CargoContainer c in CargoContainer.All) if (c.Aboard) n++;
        return n;
    }

    /// <summary>
    /// Ignore collisions between a given collider and all the ship's colliders (the hull, deck, etc.). 
    /// Used when a container is being lifted into a slot so it doesn't collide with the ship.
    /// </summary>
    /// <param name="c">The collider to ignore collisions with.</param>
    /// <param name="ignore">True to ignore collisions, false to re-enable them.</param>
    public void IgnoreCollisionsWith(Collider c, bool ignore)
    {
        foreach (Collider s in shipColliders)
            if (s != null && !s.isTrigger) Physics.IgnoreCollision(c, s, ignore);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (Transform t in slots)
        {
            if (t == null) continue;
            Gizmos.matrix = t.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(2.44f, 2.59f, 6.06f));
        }
    }
}
