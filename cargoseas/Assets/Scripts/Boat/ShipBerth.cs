using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the ship is placed when the VoyageDirector brings it into this scene.
/// One per island (id = that island's dock id, e.g. "start") and one in the ocean scene (id "ocean").
/// The blue arrow (Z) is the direction the bow faces. Height is ignored: the ship always sits at water level.
/// </summary>
public class ShipBerth : MonoBehaviour
{
    [Tooltip("Matches a dock id in contracts ('start', 'end'), or the VoyageDirector's ocean berth id ('ocean').")]
    [SerializeField] private string id = "start";
    [Tooltip("Only for the scene-view outline: the ship's width and length in metres.")]
    [SerializeField] private Vector2 gizmoSize = new Vector2(21f, 106f);

    public string Id => id;

    private static readonly Dictionary<string, ShipBerth> all = new Dictionary<string, ShipBerth>();

    /// <summary>
    /// Finds a loaded ShipBerth by id. Returns null if none is loaded.
    /// </summary>
    /// <param name="berthId"> The id to look for.</param>
    /// <returns> The ShipBerth with that id, or null.</returns>
    public static ShipBerth Find(string berthId) =>
        !string.IsNullOrEmpty(berthId) && all.TryGetValue(berthId, out ShipBerth b) ? b : null;

    private void OnEnable()
    {
        if (string.IsNullOrEmpty(id)) { Debug.LogWarning($"ShipBerth '{name}' has no id.", this); return; }
        if (all.TryGetValue(id, out ShipBerth other) && other != this)
            Debug.LogWarning($"Two ShipBerths use the id '{id}': '{other.name}' and '{name}'.", this);
        all[id] = this;
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(id) && all.TryGetValue(id, out ShipBerth b) && b == this) all.Remove(id);
    }

    private void OnDrawGizmos()
    {
        // Ship footprint, so you can see whether it fits beside the dock.
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.6f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(gizmoSize.x, 1f, gizmoSize.y));
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * (gizmoSize.y * 0.5f + 5f)); // bow
    }
}