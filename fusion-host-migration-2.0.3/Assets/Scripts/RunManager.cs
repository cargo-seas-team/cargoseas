using System;
using UnityEngine;
using Fusion;

/// <summary>
/// Lightweight contract data. Expand into a ScriptableObject later if you want
/// a pool of pre-authored contracts to pick from instead of hardcoding one.
/// </summary>
[Serializable]
public class Contract
{
    public string contractName;
    public float dangerLevel;       // fed into OceanEventManager.BeginVoyage
    public Transform destination;   // the destination island's arrival point
    public int reward;
}

/// <summary>
/// Drives one full run: AtIsland -> Sailing -> Arrived -> back to AtIsland.
/// Networked so every client agrees on the current stage. Only the state
/// authority actually advances the state; everyone else reacts to it.
/// </summary>
public class RunManager : NetworkBehaviour
{
    public enum RunState { AtIsland, Sailing, Arrived }

    public static RunManager Instance;

    [Header("Setup")]
    [SerializeField] private Contract[] availableContracts;
    [SerializeField] private Transform departureIsland;

    [Networked] public RunState State { get; private set; }
    [Networked] private int _activeContractIndex { get; set; } = -1;

    public override void Spawned()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        if (HasStateAuthority)
        {
            State = RunState.AtIsland;
        }
    }

    // ---- Beginning ----------------------------------------------------

    /// <summary>
    /// Call this from your contract-board UI / interactable when a player
    /// accepts a contract at the island.
    /// </summary>
    public void AcceptContract(int contractIndex)
    {
        if (!HasStateAuthority) return;
        if (State != RunState.AtIsland) return;
        if (contractIndex < 0 || contractIndex >= availableContracts.Length) return;

        _activeContractIndex = contractIndex;
        StartVoyage();
    }

    // ---- Middle ---------------------------------------------------------

    private void StartVoyage()
    {
        Contract contract = availableContracts[_activeContractIndex];

        State = RunState.Sailing;

        // Hands off to your existing event system.
        OceanEventManager.Instance.BeginVoyage(contract.dangerLevel);

        // TODO: point the boat's nav target / autopilot at contract.destination
        // so players have something guiding them toward the endpoint.
    }

    /// <summary>
    /// Call this from a trigger volume placed at the destination island.
    /// One trigger, checked for state authority, calling this once, is enough --
    /// no need to network the trigger itself.
    /// </summary>
    public void OnReachedDestination()
    {
        if (!HasStateAuthority) return;
        if (State != RunState.Sailing) return;

        State = RunState.Arrived;
        OceanEventManager.Instance.EndVoyage();

        // TODO: show contract-complete UI / hand out reward here.
    }

    // ---- End / loop back -------------------------------------------------

    /// <summary>
    /// Call this once the "contract complete" UI is dismissed, or after a
    /// short delay, to reset the run back to the beginning.
    /// </summary>
    public void CompleteContractAndReturn()
    {
        if (!HasStateAuthority) return;
        if (State != RunState.Arrived) return;

        _activeContractIndex = -1;
        State = RunState.AtIsland;

        // TODO: respawn/teleport players back to departureIsland via
        // PlayerSpawnPointManager once it supports multiple spawn contexts
        // (see note below).
    }
}