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

        Vector3 toTarget = transform.position - boat.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;

        // Bearing relative to the bow: 0 = dead ahead, + = starboard (right), - = port (left).
        Vector3 bow = boat.forward;
        bow.y = 0f;
        float bearing = Vector3.SignedAngle(bow, toTarget, Vector3.up);
        string direction = Mathf.Abs(bearing) < 5f ? "dead ahead"
            : Mathf.Abs(bearing) > 175f ? "astern"
            : $"{Mathf.Abs(bearing):0}\u00B0 {(bearing > 0f ? "starboard" : "port")}";

        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 170, 10, 340, 30), $"Target: {dist:N0} m, {direction}", style);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, 3f);
    }
}