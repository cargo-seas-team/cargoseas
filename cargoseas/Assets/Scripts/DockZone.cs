using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trigger volume beside a dock. When the boat enters it, the run checks whether this is the
/// active contract's destination (and the coordinate was reached). One per island.
/// Put on an object with a trigger collider that the boat will drive into when docking.
/// </summary>
public class DockZone : MonoBehaviour
{
    [Tooltip("Unique id that contracts use to name this dock.")]
    [SerializeField] private string id = "start";
    [Tooltip("Where players are put back on this island: after arriving here, if a voyage from here fails, " +
             "or if they fall in the water nearby.")]
    [SerializeField] private Transform respawnPoint;

    public string Id => id;
    public Transform RespawnPoint => respawnPoint;

    // All DockZones in the loaded scenes, keyed by id. Used by RunManager to find the origin and destination.
    private static readonly Dictionary<string, DockZone> all = new Dictionary<string, DockZone>();

    /// <summary>
    /// Registers this DockZone in the static dictionary when it is enabled.
    /// </summary>
    /// <param name="dockId"> The unique id of the dock zone.</param>
    /// <returns> True if the dock zone was successfully registered; false if a dock zone with the same id already exists.</returns>
    public static DockZone Find(string dockId) => 
        !string.IsNullOrEmpty(dockId) && all.TryGetValue(dockId, out DockZone d) ? d : null;

    private void OnEnable()
    {
        if (string.IsNullOrEmpty(id)) { Debug.LogWarning($"DockZone '{name}' has no id.", this); return; }
        if (all.TryGetValue(id, out DockZone other) && other != this)
            Debug.LogWarning($"Two DockZones use the id '{id}': '{other.name}' and '{name}'.", this);
        all[id] = this;
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(id) && all.TryGetValue(id, out DockZone d) && d == this) all.Remove(id);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Boat>() != null)
            RunManager.I?.TryArrive(this);
    }

    private void OnDrawGizmos()
    {
        var col = GetComponent<BoxCollider>();
        if (col == null) return;
        Gizmos.color = new Color(0f, 1f, 0.4f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(col.center, col.size);
    }
}