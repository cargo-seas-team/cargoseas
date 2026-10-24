using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Picks one hazard at random each time a voyage starts and stops it when the voyage ends.
///
/// Networking: the host rolls the hazard and stores its index in a NetworkVariable.
/// Every machine starts/stops the same hazard when that changes (late joiners included).
/// </summary>
public class HazardDirector : NetworkBehaviour
{
    [SerializeField] private Boat boat;
    [SerializeField] private Hazard[] hazards;

    private readonly NetworkVariable<int> activeIndex = new NetworkVariable<int>(-1);

    private Hazard active;

    private void Start()
    {
        if (boat == null) boat = FindObjectOfType<Boat>();
        foreach (Hazard h in hazards)
            if (h != null) h.End(); // everything starts switched off

        if (RunManager.I != null) RunManager.I.OnStateChanged += HandleStateChanged;
    }

    public override void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged -= HandleStateChanged;
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        activeIndex.OnValueChanged += HandleActiveChanged;
        Apply(activeIndex.Value); // joining mid-voyage: start whatever is already running
    }

    public override void OnNetworkDespawn()
    {
        activeIndex.OnValueChanged -= HandleActiveChanged;
        Apply(-1);
    }

    /// <summary>
    /// Called on all machines when the host rolls a new hazard or ends the voyage.
    /// </summary>
    /// <param name="state"> The new hazard index, or -1 if none.</param>
    private void HandleStateChanged(RunState state)
    {
        if (!IsServer) return;

        if (state == RunState.Sailing && hazards != null && hazards.Length > 0)
        {
            int i = Random.Range(0, hazards.Length);
            Debug.Log($"Hazard this voyage: {hazards[i].DisplayName}");
            activeIndex.Value = i;
        }
        else
        {
            activeIndex.Value = -1;
        }
    }

    /// <summary>
    /// Called on all machines when the host rolls a new hazard or ends the voyage.
    /// </summary>
    /// <param name="previous"> The previous hazard index, or -1 if none.</param>
    /// <param name="current"> The new hazard index, or -1 if none.</param>
    private void HandleActiveChanged(int previous, int current) => Apply(current);

    /// <summary>
    /// Applies the hazard at the given index, stopping the previous one if any.
    /// </summary>
    /// <param name="index"> The index of the hazard to apply, or -1 to stop all hazards.</param>
    private void Apply(int index)
    {
        Hazard next = hazards != null && index >= 0 && index < hazards.Length ? hazards[index] : null;
        if (next == active) return;

        if (active != null) active.End();
        active = next;
        if (active != null) active.Begin(boat);
    }

    private void OnGUI()
    {
        if (active == null) return;
        GUI.Box(new Rect(10, 116, 260, 24), $"Hazard: {active.DisplayName}");
    }
}