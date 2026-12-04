using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Host only: builds the world for a session and spawns players into it.
///
///  1. Once Core is loaded, loads each content scene additively through NGO's scene manager,
///     one at a time (NGO runs one scene event at a time). Clients load the same scenes automatically,
///     and late joiners get them during their initial sync.
///  2. When everything is loaded, spawns a player for everyone connected; anyone who joins later
///     gets theirs once their scene sync is complete. So nobody spawns before the island exists.
///
/// IMPORTANT: clear "Player Prefab" on the NetworkManager (this spawns players instead), but keep
/// the player prefab in the Network Prefabs list.
///
/// Lives in the Core scene on its own GameObject (no NetworkObject needed).
/// </summary>
public class SessionWorld : MonoBehaviour
{
    [Tooltip("Scenes loaded on top of Core, in order. Each must be in Build Settings.")]
    [SerializeField] private string[] contentScenes = { "Island_Start" }; // the ocean and other islands are loaded by the VoyageDirector
    [SerializeField] private NetworkObject playerPrefab;

    private NetworkManager nm;
    private int next;
    private bool loadPending;
    private bool ready;

    private void Start()
    {
        nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return; // clients just follow along

        if (playerPrefab == null) Debug.LogError("SessionWorld: no player prefab assigned.");
        if (nm.NetworkConfig.PlayerPrefab != null)
            Debug.LogWarning("SessionWorld: clear 'Player Prefab' on the NetworkManager, or players spawn before the world exists.");

        nm.SceneManager.OnLoadEventCompleted += HandleLoadCompleted;
        nm.SceneManager.OnSynchronizeComplete += HandleSynchronized;
        loadPending = true;
    }

    private void OnDestroy()
    {
        if (nm == null || nm.SceneManager == null) return;
        nm.SceneManager.OnLoadEventCompleted -= HandleLoadCompleted;
        nm.SceneManager.OnSynchronizeComplete -= HandleSynchronized;
    }
    
    private void Update()
    {
        if (!loadPending || nm == null || !nm.IsServer) return;

        if (next >= contentScenes.Length)
        {
            loadPending = false;
            ready = true;
            Debug.Log("SessionWorld: world loaded.");
            SpawnMissingPlayers();
            return;
        }

        SceneEventProgressStatus status = nm.SceneManager.LoadScene(contentScenes[next], LoadSceneMode.Additive);
        if (status == SceneEventProgressStatus.Started)
        {
            loadPending = false; // wait for HandleLoadCompleted
            next++;
        }
        else if (status != SceneEventProgressStatus.SceneEventInProgress) // in progress = Core still finishing; retry next frame
        {
            Debug.LogError($"SessionWorld: couldn't load '{contentScenes[next]}' ({status}). Is it in Build Settings?");
            next++;
        }
    }

    /// <summary>
    /// Called when NGO has finished synchronizing the scene state for a client. If the world is ready, spawn their player.
    /// </summary>
    /// <param name="sceneName"> The name of the scene that was synchronized.</param>
    /// <param name="mode"> The mode in which the scene was loaded (Single or Additive).</param>
    /// <param name="completed"> List of client IDs that completed the scene load.</param>
    /// <param name="timedOut"> List of client IDs that timed out during the scene load.</param>
    private void HandleLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (mode == LoadSceneMode.Additive && !ready) loadPending = true; // on to the next one
    }

    /// <summary>
    /// Called when a client has finished synchronizing the scene state. If the world is ready, spawn their player.
    /// </summary>
    /// <param name="clientId"> The ID of the client that completed synchronization.</param>
    private void HandleSynchronized(ulong clientId)
    {
        if (ready) SpawnPlayer(clientId); // a later joiner finished loading the world
    }

    /// <summary>
    /// Spawns a player for the given client ID, if they don't already have one.
    /// </summary>
    private void SpawnMissingPlayers()
    {
        foreach (ulong clientId in nm.ConnectedClientsIds)
            SpawnPlayer(clientId);
    }

    /// <summary>
    /// Spawns a player for the given client ID, if they don't already have one.
    /// </summary>
    /// <param name="clientId"> The ID of the client to spawn a player for.</param>
    private void SpawnPlayer(ulong clientId)
    {
        if (playerPrefab == null) return;
        if (!nm.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject != null) return;

        // Spawn points live on the start island. If the crew is elsewhere (joined mid-voyage), spawn on deck.
        Transform p = PlayerSpawnPoints.I != null ? PlayerSpawnPoints.I.Get(clientId)
            : VoyageDirector.I != null ? VoyageDirector.I.DeckSpot(clientId) : null;
        NetworkObject player = p != null
            ? Instantiate(playerPrefab, p.position, p.rotation)
            : Instantiate(playerPrefab);
        player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
    }
}