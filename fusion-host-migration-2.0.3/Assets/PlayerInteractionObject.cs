using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// high level script to handle any object that the player can interact with. extended in Grabbable and Interactable.
/// </summary>
public class PlayerInteractionObject : NetworkBehaviour
{
    public UnityEvent<PlayerInventory.PlayerHand, PlayerInventory>  onInteract;
    public string requiredHeldItem; //this is placeholder, there should be a better system of associating held item types <-> world interactables. enums?
    //requiredHeldItem also allows for "empty" to mean that the player has to have an empty hand to use the interactionobject

    public virtual void Interact(PlayerInventory.PlayerHand h, PlayerInventory inventory)
    {
        //if there's a required item and the player is holding that item in the hand they're using to interact
        if (requiredHeldItem != "" && inventory.GetNamedObjectInHand(h) == requiredHeldItem)
        {
            onInteract.Invoke(h, inventory);
        }
        //if there's no required item
        else if (requiredHeldItem == "")
        {
            onInteract.Invoke(h, inventory);
        }
    }
}
