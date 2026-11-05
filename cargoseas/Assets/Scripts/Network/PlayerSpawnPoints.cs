using UnityEngine;

/// <summary>
/// Where players appear when they join. 
/// Each player gets a different point based on their client id.
/// </summary>
public class PlayerSpawnPoints : MonoBehaviour
{
    public static PlayerSpawnPoints I { get; private set; }

    [SerializeField] private Transform[] points;

    private void Awake()
    {
        I = this;
        // Convenience: if the list is empty, use the children.
        if (points == null || points.Length == 0)
        {
            points = new Transform[transform.childCount];
            for (int i = 0; i < transform.childCount; i++) points[i] = transform.GetChild(i);
        }
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    /// <summary>
    /// Returns a spawn point for the given client id. If there are no points, returns this transform.
    /// </summary>
    /// <param name="clientId"> The client id of the player to spawn. Used to pick a point from the list.</param>
    /// <returns> A spawn point for the given client id. If there are no points, returns this transform.</returns>
    public Transform Get(ulong clientId)
    {
        if (points == null || points.Length == 0) return transform;
        return points[(int)(clientId % (ulong)points.Length)];
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        foreach (Transform t in transform)
        {
            Gizmos.DrawWireSphere(t.position + Vector3.up, 0.5f);
            Gizmos.DrawLine(t.position + Vector3.up, t.position + Vector3.up + t.forward);
        }
    }
}

