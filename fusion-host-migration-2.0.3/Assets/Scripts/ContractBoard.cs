using Fusion.Samples.HostMigration;
using UnityEngine;


public class ContractBoard : PlayerInteractionObject
{
    [Tooltip("Index into RunManager's availableContracts list that this board offers.")]
    public int contractIndex = 0;

    public override void Interact(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        // Runs the requiredHeldItem check + onInteract event from the base class,
        // in case you want UI feedback (a popup, a sound) wired up in the Inspector.
        base.Interact(h, inventory, player);

        // This only actually executes on the state-authority copy of the object,
        // since Interact() is only ever called from an RPC targeted at state authority
        // (see PlayerInteractionRaycaster.RPC_RequestInteract) -- so it's safe to call
        // RunManager directly here without an extra authority check.
        RunManager.Instance.AcceptContract(contractIndex);
    }
}