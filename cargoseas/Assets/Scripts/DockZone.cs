using UnityEngine;

/// <summary>
/// Trigger volume beside a dock. When the boat enters it after reaching the target
/// coordinate, the run switches to Arrived.
/// Put on an object with a trigger collider that the boat will drive into when docking.
/// </summary>
public class DockZone : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Boat>() != null)
            RunManager.I?.TryArrive();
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
