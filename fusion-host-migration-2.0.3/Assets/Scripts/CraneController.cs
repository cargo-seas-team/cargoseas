using Fusion;
using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class CraneController : NetworkBehaviour
{
    //x - forward, y - vertical, z - rotational
    public Vector3 speeds = Vector3.zero;

    public Transform craneHead;

    private FPSPlayerController controller;

    public void Interact(PlayerInventory.PlayerHand h , PlayerInventory i, FPSPlayerController c)
    {
        controller = c;
    }

    public void EndInteract(PlayerInventory.PlayerHand h, PlayerInventory i, FPSPlayerController c)
    {
        controller = null;
    }

    public override void FixedUpdateNetwork()
    {
        if (controller && controller.GetInput(out PlayerInput input)) 
        {
            Vector2 movement = input.movement;

            transform.Rotate(0, speeds.z * movement.x, 0);

            craneHead.Translate(Vector3.forward * movement.y * speeds.x * Runner.DeltaTime, Space.Self);

            float vertical = (input.rightHandHeldTime > 0 ? 1 : 0) + (input.leftHandHeldTime > 0 ? -1 : 0);
            
            craneHead.Translate(Vector3.down * vertical * speeds.y * Runner.DeltaTime, Space.Self);
        } 
    }
}
