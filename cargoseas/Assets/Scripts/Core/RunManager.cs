using System;
using System.Linq;
using UnityEngine;
using Unity.Netcode;

public enum RunState { AtIsland, Sailing, Arrived }

/// <summary>One delivery job: from the board's island, through a target coordinate, to a destination dock.</summary>
public class Contract
{
    public int Id; // assigned by the RunManager
    public string Name;
    public int Payout;
    public ContractBoard Origin;
    public TargetCoordinate Target; // may be null = no coordinate required
    public DockZone Destination;
}

/// <summary>
/// Everything about the run that all players must agree on, packed into one struct so it
/// always arrives as a whole (no half-updated state where the contract is cleared but the
/// state hasn't changed yet).
/// </summary>
public struct RunSnapshot : INetworkSerializable, IEquatable<RunSnapshot>
{
    public RunState State;
    public int Money;
    public int ActiveContractId; // -1 = no contract
    public bool CoordinateReached;
    public int LastCompletedId; // -1 = none

    public static RunSnapshot Initial => new RunSnapshot
    {
        State = RunState.AtIsland,
        Money = 0,
        ActiveContractId = -1,
        CoordinateReached = false,
        LastCompletedId = -1,
    };

    public bool Equals(RunSnapshot other) => State == other.State
        && Money == other.Money
        && ActiveContractId == other.ActiveContractId
        && CoordinateReached == other.CoordinateReached
        && LastCompletedId == other.LastCompletedId;

    public override bool Equals(object obj) => obj is RunSnapshot other && Equals(other);

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref State);
        serializer.SerializeValue(ref Money);
        serializer.SerializeValue(ref ActiveContractId);
        serializer.SerializeValue(ref CoordinateReached);
        serializer.SerializeValue(ref LastCompletedId);
    }

    public override int GetHashCode() => HashCode.Combine(State, Money, ActiveContractId, CoordinateReached, LastCompletedId);
}

/// <summary>
/// Owns the state of the run: current contract, money, and the AtIsland -> Sailing -> Arrived loop.
/// Put exactly one in the scene.
/// </summary>
public class RunManager : NetworkBehaviour
{
    public static RunManager I { get; private set; }

    [Tooltip("Every contract board in the scene. A contract's network id is its index in this list. " +
            "Leave empty to auto-fill (sorted by object name, so give boards unique names).")]
    [SerializeField] private ContractBoard[] boards;

    private readonly NetworkVariable<RunSnapshot> run = new NetworkVariable<RunSnapshot>(RunSnapshot.Initial);
    private Contract[] contracts; // built from boards, indexed by id

    public RunState State => run.Value.State;
    public int Money => run.Value.Money;
    public bool CoordinateReached => run.Value.CoordinateReached;
    public Contract ActiveContract => Lookup(run.Value.ActiveContractId);
    public bool HasContract => ActiveContract != null;
    public Contract LastCompletedContract => Lookup(run.Value.LastCompletedId);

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
        BuildContracts();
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
        if (previous.State != current.State)
        {
            Debug.Log($"RunState: {previous.State} -> {current.State}");
            OnStateChanged?.Invoke(current.State);
        }
    }

    /// <summary>
    /// Called by a ContractBoard when the player accepts a contract. 
    /// Only the host can accept contracts, and only if no contract is active and the player isn't sailing.
    /// </summary>
    /// <param name="board"> The board whose contract is being accepted. </param>
    public void AcceptContract(ContractBoard board)
    {
        if (!InSession() || HasContract || State == RunState.Sailing) return;
        int id = Array.IndexOf(boards, board);
        if (id < 0)
        {
            Debug.LogError($"RunManager: board '{board.name}' isn't in the boards list.");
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
        Contract c = Lookup(id);
        if (c == null || s.ActiveContractId >= 0 || s.State == RunState.Sailing) return;

        s.ActiveContractId = id;
        s.CoordinateReached = c.Target == null;
        if (s.State == RunState.Arrived) s.State = RunState.AtIsland; // ready for the next voyage
        run.Value = s;

        Debug.Log($"Contract accepted: {c.Name} (${c.Payout}). Head to the boat.");
    }

    /// <summary>
    /// Called by the boat when the player starts sailing. 
    /// Only works if a contract is active and the player is at an island.
    /// </summary>
    public void StartVoyage()
    {
        if (!InSession() || !HasContract || State == RunState.Sailing) return;
        StartVoyageServerRpc();
    }

    /// <summary>
    /// ServerRpc called by StartVoyage. 
    /// Only starts a voyage if a contract is active.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    private void StartVoyageServerRpc()
    {
        RunSnapshot s = run.Value;
        if (s.State != RunState.AtIsland || s.ActiveContractId < 0) return;
        s.State = RunState.Sailing;
        run.Value = s;
        Debug.Log("Voyage started. Head for the target coordinate.");
    }

    /// <summary>
    /// Called by a TargetCoordinate when the player reaches it. 
    /// Only counts if it's the active contract's target and the player is sailing.
    /// </summary>
    /// <param name="target"> The TargetCoordinate that was reached. </param>
    public void ReachCoordinate(TargetCoordinate target)
    {
        if (!InSession() || State != RunState.Sailing || !HasContract || CoordinateReached) return;
        if (target != ActiveContract.Target) return;
        ReachCoordinateServerRpc(ActiveContract.Id);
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
        if (s.State != RunState.Sailing || s.ActiveContractId != contractId || s.CoordinateReached) return;
        s.CoordinateReached = true;
        run.Value = s;
        Debug.Log("Target coordinate reached. Head for the destination dock.");
    }

    /// <summary>
    /// Called by a DockZone when the player arrives. 
    /// Only counts if it's the active contract's destination, the player is sailing, and the target coordinate has been reached.
    /// </summary>
    /// <param name="dock"> The DockZone that was arrived at. </param>
    public void TryArrive(DockZone dock)
    {
        if (!InSession() || State != RunState.Sailing || !HasContract || !CoordinateReached) return;
        if (dock != ActiveContract.Destination) return;
        ArriveServerRpc(ActiveContract.Id);
    }

    /// <summary>
    /// ServerRpc called by TryArrive. 
    /// Only counts if it's the active contract's destination, the player is sailing, and the target coordinate has been reached.
    /// </summary>
    /// <param name="contractId">= The id of the contract whose destination was arrived at. </param>
    [ServerRpc(RequireOwnership = false)]
    private void ArriveServerRpc(int contractId)
    {
        RunSnapshot s = run.Value;
        if (s.State != RunState.Sailing || s.ActiveContractId != contractId || !s.CoordinateReached) return;
        
        Contract done = Lookup(contractId);
        s.Money += done.Payout;
        s.LastCompletedId = contractId;
        s.ActiveContractId = -1;
        s.CoordinateReached = false;
        s.State = RunState.Arrived;
        run.Value = s;

        Debug.Log($"Delivered: {done.Name}. +${done.Payout} (total ${s.Money})");
        ContractCompletedClientRpc(contractId);
    }

    [ClientRpc]
    private void ContractCompletedClientRpc(int contractId)
    {
        Contract done = Lookup(contractId);
        if (done != null) OnContractCompleted?.Invoke(done);
    }

    /// <summary>
    /// Called by the boat when the player fails a voyage (sinks, runs out of time, etc.).
    /// </summary>
    /// <param name="reason"> The reason the voyage failed, for logging and display to the player. </param>
    public void FailRun(string reason)
    {
        RunSnapshot s = run.Value;
        if (s.State != RunState.Sailing) return;

        s.ActiveContractId = -1;
        s.CoordinateReached = false;
        s.State = RunState.AtIsland;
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
    /// Looks up a contract by its id. Returns null if the id is invalid or the contracts array isn't built yet.
    /// </summary>
    /// <param name="id"> The id of the contract to look up. </param>
    /// <returns> The contract with the given id, or null if the id is invalid. </returns>
    private Contract Lookup(int id) => contracts != null && id >= 0 && id < contracts.Length ? contracts[id] : null;

    /// <summary>
    /// Builds the contracts array from the boards array. 
    /// If boards is empty, finds all ContractBoards in the scene and sorts them by name.
    /// </summary>
    private void BuildContracts()
    {
        if (boards == null || boards.Length == 0)
        {
            // Every machine loads the same scene, so sorting by name gives everyone the same order.
            boards = FindObjectsOfType<ContractBoard>().OrderBy(b => b.name, StringComparer.Ordinal).ToArray();
            if (boards.Select(b => b.name).Distinct().Count() != boards.Length)
                Debug.LogError("RunManager: two ContractBoards share a name. Rename them or fill the Boards list by hand.");
        }
        contracts = new Contract[boards.Length];
        for (int i = 0; i < boards.Length; i++)
            contracts[i] = boards[i].BuildContract(i);
    }
}