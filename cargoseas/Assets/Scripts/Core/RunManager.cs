using System;
using UnityEngine;

public enum RunState { AtIsland, Sailing, Arrived }

/// <summary>
/// Owns the current state of the run. Put exactly one in the scene.
/// Other scripts read RunManager.I.State or subscribe to OnStateChanged.
/// </summary>
public class RunManager : MonoBehaviour
{
    public static RunManager I { get; private set; }

    public RunState State { get; private set; } = RunState.AtIsland;
    public bool HasContract { get; private set; }
    /// <summary>True once the boat has passed through the contract's target coordinate this voyage.</summary>
    public bool CoordinateReached { get; private set; }

    public event Action<RunState> OnStateChanged;
    /// <summary>Fired when a voyage fails, before the state goes back to AtIsland. Carries the reason.</summary>
    public event Action<string> OnRunFailed;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Debug.LogWarning("Duplicate RunManager destroyed.");
            Destroy(gameObject);
            return;
        }
        I = this;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    /// <summary>Called by the contract board. Returns false if a contract can't be taken right now.</summary>
    public bool AcceptContract()
    {
        if (State != RunState.AtIsland || HasContract) return false;
        HasContract = true;
        CoordinateReached = false;
        Debug.Log("Contract accepted. Head to the boat.");
        return true;
    }

    /// <summary>Called when the player takes the helm. Only starts a voyage if a contract is active.</summary>
    public void StartVoyage()
    {
        if (State == RunState.AtIsland && HasContract)
            SetState(RunState.Sailing);
    }

    /// <summary>Called by the TargetCoordinate trigger.</summary>
    public void ReachCoordinate()
    {
        if (State != RunState.Sailing || CoordinateReached) return;
        CoordinateReached = true;
        Debug.Log("Target coordinate reached. Head for the end island.");
    }

    /// <summary>Called by a DockZone. Only counts if the coordinate was reached first.</summary>
    public void TryArrive()
    {
        if (State == RunState.Sailing && CoordinateReached)
            SetState(RunState.Arrived);
    }

    /// <summary>Ends the current voyage as a failure. Listeners reset the boat and player.</summary>
    public void FailRun(string reason)
    {
        if (State != RunState.Sailing) return;
        Debug.Log($"Run failed: {reason}");
        HasContract = false;
        CoordinateReached = false;
        OnRunFailed?.Invoke(reason);
        SetState(RunState.AtIsland);
    }

    public void SetState(RunState next)
    {
        if (next == State) return;
        Debug.Log($"RunState: {State} -> {next}");
        State = next;
        OnStateChanged?.Invoke(next);
    }
}