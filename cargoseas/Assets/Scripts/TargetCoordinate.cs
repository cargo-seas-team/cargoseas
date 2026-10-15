using UnityEngine;

/// <summary>
/// A contract's target point at sea. Put on an object with a trigger collider
/// (a big invisible sphere or box). Only counts when it's the active contract's target.
/// Shows a distance readout while it's the current objective.
/// </summary>
public class TargetCoordinate : MonoBehaviour
{
    private Transform boat;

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
        if (run.ActiveContract == null || run.ActiveContract.Target != this) return;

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