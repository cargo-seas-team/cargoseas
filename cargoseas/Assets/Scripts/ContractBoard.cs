using UnityEngine;

/// <summary>
/// The board on the island. Press E to accept a contract.
/// Needs a Collider (the default Cube collider is fine).
/// </summary>
public class ContractBoard : MonoBehaviour, IInteractable
{
    public string Prompt
    {
        get
        {
            if (RunManager.I == null) return null;
            if (RunManager.I.hasContract) return "Contract already accepted";
            return RunManager.I.state == RunState.AtIsland ? "Accept contract" : null;
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (RunManager.I == null)
        {
            Debug.LogError("ContractBoard: no RunManager in the scene.");
            return;
        }
        RunManager.I.AcceptContract();
    }
}