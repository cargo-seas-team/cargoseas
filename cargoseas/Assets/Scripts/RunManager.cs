using System;
using UnityEngine;

public enum RunState
{
    AtIsland,
    Sailing,
    Arrived
}

/// <summary>
/// Owns the current state of the run. Put exactly one in the scene.
/// Other scripts read RunManager.I.State or subscribe to OnStateChanged.
/// </summary>
public class RunManager : MonoBehaviour
{
    public static RunManager I { get; private set; }

    public RunState state { get; private set; } = RunState.AtIsland;
    public bool hasContract { get; private set; }
    /// <summary>
    /// True once the boat has passed through the contract's target coordinate this voyage.
    /// </summary>
    public bool coordinateReached { get; private set; }

    public event Action<RunState> OnStateChanged;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }
        I = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    /// <summary>
    /// Called by the contract board
    /// Returns false if the player is not at the island or already has a contract.
    /// </summary>
    public bool AcceptContract()
    {
        if (state != RunState.AtIsland || hasContract) return false;
        hasContract = true;
        Debug.Log("Contract accepted.");
        return true;
    }

    public void SetState(RunState newState)
    {
        if (newState == state) return;
        Debug.Log($"RunState: {state} -> {newState}");
        state = newState;
        OnStateChanged?.Invoke(newState);
    }

    /// <summary>
    /// Called when the player takes the helm. Only starts a voyage if a contract is active.
    /// </summary>
    public void StartVoyage()
    {
        if (state == RunState.AtIsland && hasContract)
            SetState(RunState.Sailing);
    }

    /// <summary>
    /// Called by the TargetCoordinate trigger when the boat passes through it. Only fires once per voyage.
    /// </summary>
    public void ReachCoordinate()
    {
        if (state != RunState.Sailing || coordinateReached) return;
        coordinateReached = true;
        Debug.Log("Target coordinate reached. Head for the end island.");
    }

    /// <summary>
    /// Called by a DockZone. Only counts if the coordinate was reached first.
    /// </summary>
    public void TryArrive()
    {
        if (state == RunState.Sailing && coordinateReached)
            SetState(RunState.Arrived);
    }
}
