using UnityEngine;

/// <summary>
/// Trigger volume beside a dock. When the boat enters it, the run checks whether this is the
/// active contract's destination (and the coordinate was reached). One per island.
/// Put on an object with a trigger collider that the boat will drive into when docking.
/// </summary>
public class DockZone : MonoBehaviour
{
    [Tooltip("Where the player is put back if they fall in the water near this island.")]
    [SerializeField] private Transform respawnPoint;

    public Transform RespawnPoint => respawnPoint;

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