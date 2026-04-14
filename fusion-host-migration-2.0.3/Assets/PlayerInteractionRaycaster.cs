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
            if (GetInput(out PlayerInput input))
            {
                var hitInteractObj = hit.collider.GetComponent<PlayerInteractionObject>();
                if (hitInteractObj)
                {
                    if (input.leftHand)
                        RPC_RequestInteract(hitInteractObj, PlayerInventory.PlayerHand.Left);
                    else if (input.rightHand)
                        RPC_RequestInteract(hitInteractObj, PlayerInventory.PlayerHand.Right);
                }
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + (transform.forward*range));
    }

    /// <summary>
    /// To work over the network correctly, you have to send an RPC
    /// </summary>
    /// <param name="target"></param>
    /// <param name="hand"></param>
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestInteract(PlayerInteractionObject interactable, PlayerInventory.PlayerHand hand)
    {
        if (interactable != null)
        {
            interactable.Interact(hand, inventory, player);
        }
    }
}
