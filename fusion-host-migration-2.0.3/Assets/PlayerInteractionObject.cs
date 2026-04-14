using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// high level script to handle any object that the player can interact with. extended in Grabbable and Interactable.
/// </summary>
public class PlayerInteractionObject : NetworkBehaviour
{
    [Networked] public UnityEvent<PlayerInventory.PlayerHand, PlayerInventory, FPSPlayerController>  onInteract { get; set; }
    public string requiredHeldItem; //this is placeholder, there should be a better system of associating held item types <-> world interactables. enums?
    //requiredHeldItem also allows for "empty" to mean that the player has to have an empty hand to use the interactionobject

    /// <summary>
    /// TODO - maybe turn these parameters into a struct for genericization
    /// </summary>
    /// <param name="h"></param>
    /// <param name="inventory"></param>
    /// <param name="player"></param>
    public virtual void Interact(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        //if there's a required item and the player is holding that item in the hand they're using to interact
        if (requiredHeldItem != "" && inventory.GetNamedObjectInHand(h) == requiredHeldItem)
        {
            onInteract.Invoke(h, inventory, player);
        }
        //if there's no required item
        else if (requiredHeldItem == "")
        {
            onInteract.Invoke(h, inventory, player);
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
    public void InvokeOnInteract()
    {
        onInteract.Invoke();
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestInteract(NetworkObject interactable)
    {

    }

    public void HandleInteract()
    {
        onInteract.Invoke();
    }
}
