using System;
using UnityEngine;

public enum RunState { AtIsland, Sailing, Arrived }

/// <summary>One delivery job: from the board's island, through a target coordinate, to a destination dock.</summary>
public class Contract
{
    public string Name;
    public int Payout;
    public ContractBoard Origin;
    public TargetCoordinate Target;   // may be null = no coordinate required
    public DockZone Destination;
}

/// <summary>
/// Owns the state of the run: current contract, money, and the AtIsland -> Sailing -> Arrived loop.
/// Put exactly one in the scene.
/// </summary>
public class RunManager : MonoBehaviour
{
    public static RunManager I { get; private set; }

    public RunState State { get; private set; } = RunState.AtIsland;
    public Contract ActiveContract { get; private set; }
    public bool HasContract => ActiveContract != null;
    /// <summary>True once the boat has passed through the active contract's target coordinate.</summary>
    public bool CoordinateReached { get; private set; }
    public int Money { get; private set; }

    public Contract LastCompletedContract { get; private set; }
    public Contract LastFailedContract { get; private set; }

    public event Action<RunState> OnStateChanged;
    /// <summary>Fired when a voyage fails, before the state goes back to AtIsland. Carries the reason.</summary>
    public event Action<string> OnRunFailed;
    /// <summary>Fired when a contract is delivered, just before the state becomes Arrived.</summary>
    public event Action<Contract> OnContractCompleted;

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

    /// <summary>Called by a contract board. Returns false if a contract can't be taken right now.</summary>
    public bool AcceptContract(Contract contract)
    {
        if (contract == null || HasContract || State == RunState.Sailing) return false;

        ActiveContract = contract;
        CoordinateReached = contract.Target == null;
        Debug.Log($"Contract accepted: {contract.Name} (${contract.Payout}). Head to the boat.");

        if (State == RunState.Arrived) SetState(RunState.AtIsland); // ready for the next voyage
        return true;
    }

    /// <summary>Called when the player takes the helm. Only starts a voyage if a contract is active.</summary>
    public void StartVoyage()
    {
        if (State == RunState.AtIsland && HasContract)
            SetState(RunState.Sailing);
    }

    /// <summary>Called by a TargetCoordinate trigger. Only the active contract's target counts.</summary>
    public void ReachCoordinate(TargetCoordinate target)
    {
        if (State != RunState.Sailing || !HasContract || CoordinateReached) return;
        if (target != ActiveContract.Target) return;

        CoordinateReached = true;
        Debug.Log("Target coordinate reached. Head for the destination.");
    }

    /// <summary>Called by a DockZone. Only the active contract's destination counts, and only after the coordinate.</summary>
    public void TryArrive(DockZone dock)
    {
        if (State != RunState.Sailing || !HasContract || !CoordinateReached) return;
        if (dock != ActiveContract.Destination) return;

        Contract done = ActiveContract;
        Money += done.Payout;
        LastCompletedContract = done;
        ActiveContract = null;
        CoordinateReached = false;

        Debug.Log($"Delivered: {done.Name}. +${done.Payout} (total ${Money})");
        OnContractCompleted?.Invoke(done);
        SetState(RunState.Arrived);
    }

    /// <summary>Ends the current voyage as a failure. Listeners reset the boat and player.</summary>
    public void FailRun(string reason)
    {
        if (State != RunState.Sailing) return;
        Debug.Log($"Run failed: {reason}");

        LastFailedContract = ActiveContract;
        ActiveContract = null;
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