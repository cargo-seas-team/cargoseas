using UnityEngine;

/// <summary>
/// A board on an island. Press E to accept its contract: sail through the target coordinate,
/// then dock at the destination. Put one on each island, each pointing at the other island's dock.
/// Needs a Collider (the default Cube collider is fine).
/// </summary>
public class ContractBoard : MonoBehaviour, IInteractable
{
    [Tooltip("The contract this board offers. It must also be in RunManager's Catalog.")]
    [SerializeField] private ContractDefinition contract;

    public string Prompt
    {
        get
        {
            RunManager run = RunManager.I;
            if (run == null || contract == null) return null;
            if (run.HasContract)
                return run.ActiveContract == contract ? "Contract accepted. Go to the boat" : null;
            if (run.State == RunState.Sailing) return null;
            return $"Accept: {contract.Name} (${contract.Payout})";
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        RunManager run = RunManager.I;
        if (run == null)
        {
            Debug.LogError("ContractBoard: no RunManager loaded (it lives in the Core scene).");
            return;
        }
        if (contract == null)
        {
            Debug.LogError($"ContractBoard '{name}': no contract assigned.", this);
            return;
        }

        run.AcceptContract(contract);
    }
}