using UnityEngine;

/// <summary>
/// A board on an island. Press E to accept its contract: sail through the target coordinate,
/// then dock at the destination. Put one on each island, each pointing at the other island's dock.
/// Needs a Collider (the default Cube collider is fine).
/// </summary>
public class ContractBoard : MonoBehaviour, IInteractable
{
    [Header("Contract")]
    [SerializeField] private string contractName = "Deliver cargo";
    [SerializeField] private int payout = 100;
    [SerializeField] private TargetCoordinate target;
    [SerializeField] private DockZone destination;

    [Header("Island")]
    [Tooltip("Where the player is put back if a voyage that started here fails.")]
    [SerializeField] private Transform respawnPoint;

    public Transform RespawnPoint => respawnPoint;

    /// <summary>
    /// Builds a contract object for this board. The id is assigned by the RunManager.
    /// </summary>
    /// <param name="id"> The id of the contract, assigned by the RunManager. </param>
    /// <returns> A new contract object for this board. </returns>
    public Contract BuildContract(int id) => new Contract
    {
        Id = id,
        Name = contractName,
        Payout = payout,
        Origin = this,
        Target = target,
        Destination = destination,
    };

    public string Prompt
    {
        get
        {
            RunManager run = RunManager.I;
            if (run == null) return null;
            if (run.HasContract)
                return run.ActiveContract.Origin == this ? "Contract accepted. Go to the boat" : null;
            if (run.State == RunState.Sailing) return null;
            return $"Accept: {contractName} (${payout})";
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        RunManager run = RunManager.I;
        if (run == null)
        {
            Debug.LogError("ContractBoard: no RunManager in the scene.");
            return;
        }
        if (destination == null)
        {
            Debug.LogError($"ContractBoard '{name}': no destination DockZone assigned.");
            return;
        }

        run.AcceptContract(this);
    }
}