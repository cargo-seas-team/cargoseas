using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class PlayerInteractionRaycaster : NetworkBehaviour
{
    public float range = 5f;
    public LayerMask interactionLayer;
    public PlayerInventory inventory;
    public bool grab = true;

    public override void FixedUpdateNetwork()
    {
        if (Physics.Raycast(transform.position, transform.forward, out var hit, range, interactionLayer))
        {
            var hitInteractObj = hit.collider.GetComponent<PlayerInteractionObject>();
            if (hitInteractObj)
            {
                hitInteractObj.Interact(PlayerInventory.PlayerHand.Left, inventory); //todo, make this based on click input
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + (transform.forward*range));
    }
}
