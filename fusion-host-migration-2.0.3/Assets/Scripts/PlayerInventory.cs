using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : NetworkBehaviour
{
    public enum PlayerHand
    {
        Left,
        Right
    }

    //currently held
    public Grabbable leftHand;
    public Grabbable rightHand;

    //currently stashed
    public Grabbable leftHandHolster;
    public Grabbable rightHandHolster;

    //currently held GameObject representation
    [Networked] public NetworkObject spawnedLeftHand { get; set; }
    [Networked] public NetworkObject spawnedRightHand { get; set; }

    //where to spawn GameObject representation of currently held Grabbable
    public Transform leftHandSpawnPoint;
    public Transform rightHandSpawnPoint;

    public string GetNamedObjectInHand(PlayerHand h)
    {
        if (h == PlayerHand.Left && leftHand)
            return leftHand.itemName;
        if (h == PlayerHand.Right && rightHand)
            return rightHand.itemName;
        return "empty";
    }

    //assumes an empty hand
    public void Pickup(PlayerHand h, Grabbable grabbable)
    {
        //spawn the visuals of the grabbable
        Transform spawnPoint = (h == PlayerHand.Left ? leftHandSpawnPoint : rightHandSpawnPoint);
        TrySpawn(grabbable.grabbedObject, h); //spawns the grabbedObject over network
        //todo - add a local spawn with Instantiate() to create a client-viewport only version of the object

        //set the variables accordingly
        if (h == PlayerHand.Left)
        {
            leftHand = grabbable;
            grabbable.spawnedVisual = spawnedLeftHand;
        }
        if (h == PlayerHand.Right)
        {
            rightHand = grabbable;
            grabbable.spawnedVisual = spawnedRightHand;
        }
    }

    //swap with holstered grabbable
    public void Holster(PlayerHand h)
    {
        bool left = h == PlayerHand.Left;

        Runner.Despawn(left ? spawnedLeftHand : spawnedRightHand); //todo, make this a request like spawn

        var currentHolstered = (left ? leftHandHolster : rightHandHolster);

        if (left)
        {
            leftHandHolster = leftHand;
            leftHand = null;
        }
        else
        {
            rightHandHolster = rightHand;
            rightHand = null;
        }

        if (currentHolstered)
        {
            Pickup(h, currentHolstered);
        }
    }

    //weird way you have to spawn things
    public void TrySpawn(NetworkPrefabRef obj, PlayerHand h)
    {
        if (Object.HasStateAuthority) //spawn for all players if you have state authority
        {
            var networkSpawned = Runner.Spawn(obj);
            if (h == PlayerHand.Left)
            {
                spawnedLeftHand = networkSpawned;
            }
            else
            {
                spawnedRightHand = networkSpawned;
            }

        }
        else
        {
            RequestSpawnRpc(obj, h); //otherwise, request a spawn
        }
    }

    //this call requests for the player with state authority to spawn the object
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RequestSpawnRpc(NetworkPrefabRef obj, PlayerHand h)
    {
        TrySpawn(obj, h);
    }

    //this could probably be moved so the spawned[x]Hand object handles its own rendering
    public override void Render()
    {
        if (spawnedLeftHand)
        {
            spawnedLeftHand.transform.position = leftHandSpawnPoint.transform.position;
            spawnedLeftHand.transform.rotation = leftHandSpawnPoint.transform.rotation;
        }

        if (spawnedRightHand)
        {
            spawnedRightHand.transform.position = leftHandSpawnPoint.transform.position;
            spawnedRightHand.transform.rotation = leftHandSpawnPoint.transform.rotation;
        }
    }
}
