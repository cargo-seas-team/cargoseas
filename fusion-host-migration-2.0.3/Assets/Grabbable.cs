using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// interaction objects that can be picked up by the player. inherits from PlayerInteractionObject.
/// </summary>
public class Grabbable : PlayerInteractionObject
{
    public string itemName; //name of this grabbable

    public NetworkPrefabRef grabbedObject; //object that spawns in the player's hand when this is held and deleted when not
    public NetworkPrefabRef droppedObject; //object that spawns when this is dropped

    public UnityEvent<PlayerInventory.PlayerHand, PlayerInventory, FPSPlayerController> onDrop;
    public UnityEvent<GameObject, Grabbable> onUse; //reference to Player gameobject

    public NetworkObject spawnedVisual;

    // Start is called before the first frame update
    public override void Spawned()
    {
        onInteract.AddListener(Pickup);
    }

    //there's probably a more elegant way of doing this, but the thought is this object sets itself to inactive while being held,
    //then when its dropped the PlayerInventory destroys its GameObject and spawns its droppedObject.
    public void Pickup(PlayerInventory.PlayerHand h, PlayerInventory inventory, FPSPlayerController player)
    {
        gameObject.SetActive(false);
        inventory.Pickup(h, this);
    }
}
