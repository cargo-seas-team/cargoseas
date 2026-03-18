using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class PlayerInteractionRaycaster : NetworkBehaviour
{
    public float range = 5f;
    public LayerMask interactionLayer;
    public PlayerInventory inventory;
    public FPSPlayerController player;


    public override void FixedUpdateNetwork()
    {
        if (Physics.Raycast(transform.position, transform.forward, out var hit, range, interactionLayer))
        {
            GetInput(out PlayerInput input);
            var hitInteractObj = hit.collider.GetComponent<PlayerInteractionObject>();
            if (hitInteractObj)
            {
                if(input.leftHand)
                    hitInteractObj.Interact(PlayerInventory.PlayerHand.Left, inventory, player);
                else if (input.rightHand)
                    hitInteractObj.Interact(PlayerInventory.PlayerHand.Right, inventory, player);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + (transform.forward*range));
    }
}
