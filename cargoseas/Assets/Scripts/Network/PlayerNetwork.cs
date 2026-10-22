using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Turns a spawned player into either "me" (the local player) or a remote copy of someone else.
/// Every client has a copy of every player. Only the copy you own should read your keyboard, render your camera and show your prompts. 
/// Everyone else's copy is just a body that OwnerNetworkTransform moves around.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class PlayerNetwork : NetworkBehaviour
{
    private PlayerController controller;
    private PlayerInteractor interactor;
    private CharacterController characterController;
    private Camera cam;
    private AudioListener listener;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        interactor = GetComponent<PlayerInteractor>();
        characterController = GetComponent<CharacterController>();
        cam = GetComponentInChildren<Camera>(true);
        listener = GetComponentInChildren<AudioListener>(true);

        // Start as a "dumb body". OnNetworkSpawn switches the owner's copy back on.
        SetLocalOnlyParts(false);
    }

    public override void OnNetworkSpawn()
    {
        // If this is the local player's copy, enable the local-only parts and remember it in PlayerController.Local.
        if (IsOwner)
        {
            PlayerController.Local = controller; // set before enabling, so PlayerController knows it may lock the cursor
            SetLocalOnlyParts(true);
            gameObject.name = $"Player {OwnerClientId} (me)";
            MoveToSpawnPoint();
        }
        // Otherwise, leave the local-only parts disabled so this copy is just a body that follows the network.
        else
        {
            gameObject.name = $"Player {OwnerClientId}";
            // A disabled CharacterController means the boat and physics leave remote players alone;
            // their position comes only from the network.
            if (characterController != null) characterController.enabled = false;
        }
    }

    public override void OnNetworkDespawn()
    {
        // If this was the local player's copy, clear the static reference so other scripts don't try to use it.
        if (PlayerController.Local == controller) PlayerController.Local = null;
    }

    /// <summary>
    /// Enable or disable the parts of the player that should only be active on the local player's copy.
    /// </summary>
    /// <param name="on"> True to enable the local-only parts, false to disable them.</param>
    private void SetLocalOnlyParts(bool on)
    {
        if (controller != null) controller.enabled = on;
        if (interactor != null) interactor.enabled = on;
        if (cam != null) cam.enabled = on;
        if (listener != null) listener.enabled = on;
    }

    /// <summary>
    /// Move the player to their spawn point. If there are no spawn points, leave them at the prefab position.
    /// </summary>
    private void MoveToSpawnPoint()
    {
        if (PlayerSpawnPoints.I == null)
        {
            Debug.LogWarning("PlayerNetwork: no PlayerSpawnPoints in the scene, spawning at the prefab position.");
            return;
        }

        Transform p = PlayerSpawnPoints.I.Get(OwnerClientId);
        controller.Teleport(p.position, p.rotation);

        // Tell the NetworkTransform this was a jump, so other players don't see us slide in from (0,0,0).
        var nt = GetComponent<OwnerNetworkTransform>();
        if (nt != null) nt.Teleport(transform.position, transform.rotation, transform.localScale);
    }

}

