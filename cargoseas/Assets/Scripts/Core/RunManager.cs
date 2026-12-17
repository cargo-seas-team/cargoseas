using System;
using UnityEngine;
using Unity.Netcode;

public enum RunState { AtIsland, Sailing, Arrived }

/// <summary>
/// Everything about the run that all players must agree on, packed into one struct so it
/// always arrives as a whole (no half-updated state where the contract is cleared but the
/// state hasn't changed yet).
/// </summary>
public struct RunSnapshot : INetworkSerializable, IEquatable<RunSnapshot>
{
    public RunState state;
    public int money;
    public int activeContractId; // -1 = no contract
    public bool coordinateReached;
    public int lastCompletedId; // -1 = none

    public static RunSnapshot Initial => new RunSnapshot
    {
        state = RunState.AtIsland,
        money = 0,
        activeContractId = -1,
        coordinateReached = false,
        lastCompletedId = -1,
    };

    public bool Equals(RunSnapshot other) => state == other.state
        && money == other.money
        && activeContractId == other.activeContractId
        && coordinateReached == other.coordinateReached
        && lastCompletedId == other.lastCompletedId;

    public override bool Equals(object obj) => obj is RunSnapshot other && Equals(other);

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref state);
        serializer.SerializeValue(ref money);
        serializer.SerializeValue(ref activeContractId);
        serializer.SerializeValue(ref coordinateReached);
        serializer.SerializeValue(ref lastCompletedId);
    }

    public override int GetHashCode() => HashCode.Combine(state, money, activeContractId, coordinateReached, lastCompletedId);
}

/// <summary>
/// Owns the state of the run: current contract, money, and the AtIsland -> Sailing -> Arrived loop.
/// Put exactly one in the scene.
/// </summary>
public class RunManager : NetworkBehaviour
{
    public static RunManager I { get; private set; }

    [Tooltip("Every contract in the game. A contract's network id is its index in this list.")]
    [SerializeField] private ContractDefinition[] catalog;

    private readonly NetworkVariable<RunSnapshot> run = new NetworkVariable<RunSnapshot>(RunSnapshot.Initial);

    public RunState State => run.Value.state;
    public int Money => run.Value.money;
    public bool CoordinateReached => run.Value.coordinateReached;
    public ContractDefinition ActiveContract => Lookup(run.Value.activeContractId);
    public bool HasContract => ActiveContract != null;
    public ContractDefinition LastCompletedContract => Lookup(run.Value.lastCompletedId);
    /// <summary> What the last delivery actually paid, after cargo losses and damage. Set just before OnContractCompleted fires. </summary>
    public int LastPayout { get; private set; }

    public event Action<RunState> OnStateChanged;
    /// <summary>Fired when a voyage fails, before the state goes back to AtIsland. Carries the reason.</summary>
    public event Action<string> OnRunFailed;
    /// <summary>Fired when a contract is delivered, just before the state becomes Arrived.</summary>
    public event Action<ContractDefinition> OnContractCompleted;
    /// <summary>Fired on every machine when the boat reaches the active contract's target coordinate while sailing.</summary>
    public event Action OnCoordinateReached;
    /// <summary> Fired on every machine when a contract is accepted. The CargoManager spawns its cargo on the host. </summary>
    public event Action<ContractDefinition> OnContractAccepted;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Debug.LogWarning("Duplicate RunManager destroyed.");
            Destroy(gameObject);
            return;
        }
        I = this;

        if (catalog == null || catalog.Length == 0)
            Debug.LogError("RunManager: the contract Catalog is empty.");
    }

    public override void OnDestroy()
    {
        if (I == this) I = null;
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        // Fresh run every time a session starts (otherwise re-hosting keeps the old money/state).
        if (IsServer) run.Value = RunSnapshot.Initial;
        run.OnValueChanged += HandleSnapshotChanged;
    }

    public override void OnNetworkDespawn()
    {
        run.OnValueChanged -= HandleSnapshotChanged;
    }

    /// <summary>
    /// Called whenever the run snapshot changes. Fires OnStateChanged if the state changed.
    /// </summary>
    /// <param name="previous"> The previous snapshot. </param>
    /// <param name="current"> The new snapshot. </param>
    private void HandleSnapshotChanged(RunSnapshot previous, RunSnapshot current)
    {
        if (previous.state != current.state)
        {
            Debug.Log($"RunState: {previous.state} -> {current.state}");
            OnStateChanged?.Invoke(current.state);
        }

        if (previous.activeContractId < 0 && current.activeContractId >= 0)
            OnContractAccepted?.Invoke(Lookup(current.activeContractId));

        if (!previous.coordinateReached && current.coordinateReached && current.state == RunState.Sailing)
        {
            OnCoordinateReached?.Invoke();
        }
    }

    /// <summary>
    /// Called by a ContractBoard when the player accepts a contract.
    /// </summary>
    /// <param name="contract"> The contract being accepted. </param>
    public void AcceptContract(ContractDefinition contract)
    {
        if (!InSession() || HasContract || State == RunState.Sailing) return;
        int id = Array.IndexOf(catalog, contract);
        if (id < 0)
        {
            Debug.LogError($"RunManager: contract '{contract.name}' isn't in the Catalog.");
            return;
        }
        AcceptContractServerRpc(id);
    }

    /// <summary>
    /// ServerRpc called by AcceptContract. 
    /// Only the host can accept contracts, and only if no contract is active and the player isn't sailing.
    /// </summary>
    /// <param name="id"> The id of the contract being accepted. </param>
    [ServerRpc(RequireOwnership = false)]
    private void AcceptContractServerRpc(int id)
    {
        RunSnapshot s = run.Value;
        ContractDefinition c = Lookup(id);
        if (c == null || s.activeContractId >= 0 || s.state == RunState.Sailing) return;

        // Catch id typos early instead of finding out at the end of a voyage.
        if (DockZone.Find(c.DestinationDockId) == null)
            Debug.LogWarning($"Contract '{c.name}': no DockZone with id '{c.DestinationDockId}' is loaded.");
        if (c.HasTarget && TargetCoordinate.Find(c.TargetId) == null)
            Debug.LogWarning($"Contract '{c.name}': no TargetCoordinate with id '{c.TargetId}' is loaded.");

        s.activeContractId = id;
        s.coordinateReached = !c.HasTarget;
        if (s.state == RunState.Arrived) s.state = RunState.AtIsland; // ready for the next voyage
        run.Value = s;

        Debug.Log($"Contract accepted: {c.Name} (${c.Payout}). Head to the boat.");
    }

    /// <summary>
    /// Called by the boat when the player starts sailing. 
    /// Only works if a contract is active and the player is at an island.
    /// </summary>
    public void StartVoyage()
    {
        if (!InSession() || !HasContract || State != RunState.AtIsland) return;
        StartVoyageServerRpc();
    }

    /// <summary>
    /// ServerRpc called by StartVoyage. 
    /// Only starts a voyage if a contract is active.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    private void StartVoyageServerRpc() => ServerStartVoyage();

    /// <summary>
    /// Called by VoyageDirector when the player starts sailing.
    /// </summary>
    public void BeginVoyage()
    {
        if (IsServer && IsSpawned) ServerStartVoyage();
    }

    private void ServerStartVoyage()
    {
        RunSnapshot s = run.Value;
        if (s.state != RunState.AtIsland || s.activeContractId < 0) return;
        s.state = RunState.Sailing;
        run.Value = s;
    }

    /// <summary>
    /// Called by a TargetCoordinate when the player reaches it. 
    /// Only counts if it's the active contract's target and the player is sailing.
    /// </summary>
    /// <param name="target"> The TargetCoordinate that was reached. </param>
    public void ReachCoordinate(TargetCoordinate target)
    {
        if (!InSession() || State != RunState.Sailing || !HasContract || CoordinateReached) return;
        if (target.Id != ActiveContract.TargetId) return;
        ReachCoordinateServerRpc(run.Value.activeContractId);
    }

    /// <summary>
    /// ServerRpc called by ReachCoordinate. 
    /// Only counts if it's the active contract's target and the player is sailing.
    /// </summary>
    /// <param name="contractId"> The id of the contract whose target was reached. </param>
    [ServerRpc(RequireOwnership = false)]
    private void ReachCoordinateServerRpc(int contractId)
    {
        RunSnapshot s = run.Value;
        if (s.state != RunState.Sailing || s.activeContractId != contractId || s.coordinateReached) return;
        s.coordinateReached = true;
        run.Value = s;
        Debug.Log("Target coordinate reached. Head for the destination.");
    }

    /// <summary>
    /// Called by a DockZone when the player arrives. 
    /// Only counts if it's the active contract's destination, the player is sailing, and the target coordinate has been reached.
    /// </summary>
    /// <param name="dock"> The DockZone that was arrived at. </param>
    public void TryArrive(DockZone dock)
    {
        if (!InSession() || State != RunState.Sailing || !HasContract || !CoordinateReached) return;
        if (dock.Id != ActiveContract.DestinationDockId) return;
        ArriveServerRpc(run.Value.activeContractId);
    }

    /// <summary>
    /// ServerRpc called by TryArrive. 
    /// Only counts if it's the active contract's destination, the player is sailing, and the target coordinate has been reached.
    /// </summary>
    /// <param name="contractId">= The id of the contract whose destination was arrived at. </param>
    [ServerRpc(RequireOwnership = false)]
    private void ArriveServerRpc(int contractId) => ServerArrive(contractId);

    /// <summary>
    /// Called by VoyageDirector when the player delivers the cargo.
    /// </summary>
    public void CompleteDelivery()
    {
        if (IsServer && IsSpawned) ServerArrive(run.Value.activeContractId);
    }

    private void ServerArrive(int contractId)
    {
        RunSnapshot s = run.Value;
        if (s.state != RunState.Sailing || s.activeContractId != contractId || !s.coordinateReached) return;

        ContractDefinition done = Lookup(contractId);
        int pay = CargoManager.I != null ? CargoManager.I.ServerSettle(done) : done.Payout;
        s.money += pay;
        s.lastCompletedId = contractId;
        s.activeContractId = -1;
        s.coordinateReached = false;
        s.state = RunState.Arrived;
        run.Value = s;

        Debug.Log($"Delivered: {done.Name}. +${pay} of ${done.Payout} (total ${s.money})");
        ContractCompletedClientRpc(contractId, pay);

    }

    [ClientRpc]
    private void ContractCompletedClientRpc(int contractId, int paid)
    {
        LastPayout = paid; // sent with the RPC: the synced snapshot can arrive after it
        ContractDefinition c = Lookup(contractId);
        if (c != null) OnContractCompleted?.Invoke(c);
    }

    /// <summary>
    /// Called by the boat when the player fails the voyage.
    /// </summary>
    /// <param name="reason"> The reason the voyage failed, for logging and display to the player. </param>
    public void FailRun(string reason)
    {
        if (!InSession() || State != RunState.Sailing) return;
        FailRunServerRpc(reason);
    }

    /// <summary>
    /// ServerRpc called by FailRun.
    /// Resets the run state to AtIsland and clears the active contract.
    /// </summary>
    /// <param name="reason"> The reason the voyage failed, for logging and display to the player. </param>
    [ServerRpc(RequireOwnership = false)]
    private void FailRunServerRpc(string reason)
    {
        RunSnapshot s = run.Value;
        if (s.state != RunState.Sailing) return;

        s.activeContractId = -1;
        s.coordinateReached = false;
        s.state = RunState.AtIsland;
        run.Value = s;

        Debug.Log($"Run failed: {reason}");
        RunFailedClientRpc(reason);
    }

    /// <summary>
    /// ClientRpc called by FailRun. Fires OnRunFailed on all clients.
    /// </summary>
    /// <param name="reason"> The reason the voyage failed, for logging and display to the player. </param>
    [ClientRpc]
    private void RunFailedClientRpc(string reason)
    {
        OnRunFailed?.Invoke(reason);
    }

    /// <summary>
    /// Returns true if the RunManager is spawned and in a session. If not, logs a warning.
    /// </summary>
    /// <returns> True if the RunManager is spawned and in a session; false otherwise. </returns>
    private bool InSession()
    {
        if(IsSpawned) return true;
        Debug.LogWarning("RunManager: not in a session yet. Host or Join first.");
        return false;
    }

    /// <summary>
    /// Looks up a contract by its id in the catalog. Returns null if the id is invalid or the catalog is empty.
    /// </summary>
    /// <param name="id"> The id of the contract to look up. </param>
    /// <returns> The ContractDefinition with the specified id, or null if not found. </returns>
    private ContractDefinition Lookup(int id) =>
        catalog != null && id >= 0 && id < catalog.Length ? catalog[id] : null;
}