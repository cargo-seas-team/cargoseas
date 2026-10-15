using UnityEngine;

/// <summary>
/// Picks one hazard at random each time a voyage starts and stops it when the voyage ends.
/// Drag the Shark and Lightning objects into the Hazards list.
/// </summary>
public class HazardDirector : MonoBehaviour
{
    [SerializeField] private Boat boat;
    [SerializeField] private Hazard[] hazards;

    private Hazard active;

    private void Start()
    {
        if (boat == null) boat = FindObjectOfType<Boat>();
        foreach (Hazard h in hazards)
            if (h != null) h.End(); // everything starts switched off

        if (RunManager.I != null) RunManager.I.OnStateChanged += HandleStateChanged;
    }

    private void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged -= HandleStateChanged;
    }

    private void HandleStateChanged(RunState state)
    {
        if (state == RunState.Sailing)
        {
            if (hazards == null || hazards.Length == 0) return;
            active = hazards[Random.Range(0, hazards.Length)];
            Debug.Log($"Hazard this voyage: {active.DisplayName}");
            active.Begin(boat);
        }
        else if (active != null)
        {
            active.End();
            active = null;
        }
    }

    private void OnGUI()
    {
        if (active == null) return;
        GUI.Box(new Rect(10, 116, 260, 24), $"Hazard: {active.DisplayName}");
    }
}