using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A contract's target point at sea. Put on an object with a trigger collider
/// (a big invisible sphere or box). Only counts when it's the active contract's target.
/// Shows a distance readout while it's the current objective.
/// </summary>
public class TargetCoordinate : MonoBehaviour
{
    [Tooltip("Unique id that contracts use to name this target.")]
    [SerializeField] private string id = "outbound";

    public string Id => id;

    private static readonly Dictionary<string, TargetCoordinate> all = new Dictionary<string, TargetCoordinate>();

    /// <summary>
    /// Finds a TargetCoordinate by its unique id. Returns null if not found.
    /// </summary>
    /// <param name="targetId"> The unique id of the target coordinate to find.</param>
    /// <returns> The TargetCoordinate with the specified id, or null if not found.</returns>
    public static TargetCoordinate Find(string targetId) =>
        !string.IsNullOrEmpty(targetId) && all.TryGetValue(targetId, out TargetCoordinate t) ? t : null;

    private Transform boat;

    private void OnEnable()
    {
        if (string.IsNullOrEmpty(id)) { Debug.LogWarning($"TargetCoordinate '{name}' has no id.", this); return; }
        if (all.TryGetValue(id, out TargetCoordinate other) && other != this)
            Debug.LogWarning($"Two TargetCoordinates use the id '{id}': '{other.name}' and '{name}'.", this);
        all[id] = this;
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(id) && all.TryGetValue(id, out TargetCoordinate t) && t == this) all.Remove(id);
    }

    private void Start()
    {
        var b = FindObjectOfType<Boat>();
        if (b != null) boat = b.transform;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Boat>() != null)
            RunManager.I?.ReachCoordinate(this);
    }

    private void OnGUI()
    {
        RunManager run = RunManager.I;
        if (run == null || boat == null) return;
        if (run.State != RunState.Sailing || run.CoordinateReached) return;
        if (run.ActiveContract == null || run.ActiveContract.TargetId != id) return;

        float dist = Vector3.Distance(
            new Vector3(boat.position.x, 0f, boat.position.z),
            new Vector3(transform.position.x, 0f, transform.position.z));

        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 120, 10, 240, 30), $"Target coordinate: {dist:0} m", style);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, 3f);
    }
}