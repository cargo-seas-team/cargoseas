using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// interaction objects that "lock" the player into some sort of activity. inherits from PlayerInteractionObject.
/// </summary>
public class Interactable : PlayerInteractionObject
{
    //is either lock used?
    private bool lockInteraction;

    //should the player be able to move while interacting? (usually no)
    public bool lockMovement;

    //should the player be able to look while interacting?
    public bool lockLook;

    //can multiple people use this at once?
    public bool multiUse;

    //reference to player currently locked to this
    [Networked] public FPSPlayerController currentPlayer { get; set; }

    //PlayerInteractionObject only has onInteract
    public UnityEvent<PlayerInventory.PlayerHand, PlayerInventory, FPSPlayerController> onEndInteract;

    public override void Spawned()
    {
        lockInteraction = lockMovement || lockLook;
        if (lockInteraction)
        {
            onInteract.AddListener(LockOnInteraction);
            onEndInteract.AddListener(UnlockOnEndInteract);
        }
    }

    public override void Interact(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        //protect against multiple people using this same interactable if it locks interaction and isnt multiuse
        if (!player.interacting && ((lockInteraction && currentPlayer == null) || !lockInteraction || multiUse))
        {
            base.Interact(h, inventory, player);
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (currentPlayer != null && currentPlayer.GetInput(out PlayerInput input))
        {
            if (input.holsterLeft || input.holsterRight)
            {
                //TODO - wrap this in RPC
                onEndInteract.Invoke(PlayerInventory.PlayerHand.Left, null, currentPlayer);
            }
        }
    }


    public void LockOnInteraction(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        if (lockMovement)
        {
            player.LockMovement(true);
        }
        if (lockLook)
        {
            player.LockLook(true);
        }

        player.interacting = true;
        currentPlayer = player;
    }

    public void UnlockOnEndInteract(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        if (lockMovement)
        {
            player.LockMovement(false);
        }
        if (lockLook)
        {
            player.LockLook(false);
        }

        player.interacting = false;
        currentPlayer = null;
    }
}
