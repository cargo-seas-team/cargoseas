using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs a voyage as separate scenes: island -> ocean -> island, with a fade between them.
///
///   Depart:  someone takes the helm with a contract -> fade out -> load the ocean, unload the island
///            -> ship to the ocean berth -> voyage starts (hazards, events) -> fade in.
///   Arrive:  the ship reaches the contract's TargetCoordinate -> fade out -> delivery is paid
///            -> load the destination island, unload the ocean -> ship to that island's berth -> fade in.
///   Sink:    the run fails -> fade out -> back to the island the voyage left from.
///
/// Players ride along: the ship is moved with Boat.Transport, which carries everyone on deck.
/// Anyone not on board when the screen goes black is put on deck first.
///
/// Networking: the host decides everything and loads scenes through NGO (clients follow automatically).
/// Clients only fade their screen and gather their own player. Put on the RunManager object (it has a NetworkObject).
/// </summary>
public class VoyageDirector : NetworkBehaviour
{
    [Serializable]
    public struct Port
    {
        [Tooltip("Dock id that contracts use, e.g. 'start'. The island scene needs a ShipBerth with this id.")]
        public string dockId;
        [Tooltip("The island scene for that dock. Must be in Build Settings.")]
        public string scene;
    }

    public static VoyageDirector I { get; private set; }

    [SerializeField] private Boat boat;
    [SerializeField] private BoatHelm helm;

    [Header("Scenes")]
    [SerializeField]
    private Port[] ports =
    {
        new Port { dockId = "start", scene = "Island_Start" },
        new Port { dockId = "end", scene = "Island_End" },
    };
    [Tooltip("The dock the session starts at. SessionWorld must load this island (and only this island).")]
    [SerializeField] private string homeDockId = "start";
    [SerializeField] private string oceanScene = "Ocean_Route";
    [Tooltip("ShipBerth id in the ocean scene where every voyage starts.")]
    [SerializeField] private string oceanBerthId = "ocean";

    [Header("Crew")]
    [Tooltip("Empty objects on the deck (children of the Boat). Anyone ashore when the ship leaves is put here.")]
    [SerializeField] private Transform[] deckSpawns;

    [Header("Timing")]
    [SerializeField] private float fadeOutTime = 1f;
    [SerializeField] private float fadeInTime = 1f;
    [Tooltip("Give up waiting on a scene load/unload after this long, so one stuck client can't freeze everyone.")]
    [SerializeField] private float sceneTimeout = 30f;

    // The dock the ship is at; empty while at sea. Synced so every machine knows where "ashore" is.
    private readonly NetworkVariable<FixedString64Bytes> currentDock =
        new NetworkVariable<FixedString64Bytes>(default(FixedString64Bytes));

    public string CurrentDockId => currentDock.Value.ToString();
    public bool AtSea => currentDock.Value.Length == 0;

    // Host only
    private bool busy;
    private string voyageOrigin; // where the current voyage left from, for a failed run
    private string waitingForScene;

    // Every machine: the fade
    private float fadeAlpha, fadeTarget, fadeSpeed = 1f;
    private string caption;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Debug.LogWarning("Duplicate VoyageDirector destroyed.");
            Destroy(this);
            return;
        }
        I = this;

        if (boat == null) boat = FindObjectOfType<Boat>();
        if (helm == null) helm = FindObjectOfType<BoatHelm>();
        if (deckSpawns == null || deckSpawns.Length == 0)
            Debug.LogWarning("VoyageDirector: no deck spawns set. Players left ashore will stay behind when the ship leaves.");
    }

    public override void OnDestroy()
    {
        if (RunManager.I != null)
        {
            RunManager.I.OnCoordinateReached -= HandleCoordinateReached;
            RunManager.I.OnRunFailed -= HandleRunFailed;
        }
        if (I == this) I = null;
        base.OnDestroy();
    }

    private void Start()
    {
        if (RunManager.I == null) return;
        RunManager.I.OnCoordinateReached += HandleCoordinateReached;
        RunManager.I.OnRunFailed += HandleRunFailed;
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        currentDock.Value = new FixedString64Bytes(homeDockId);
        NetworkManager.SceneManager.OnLoadEventCompleted += HandleSceneEventCompleted;
        NetworkManager.SceneManager.OnUnloadEventCompleted += HandleSceneEventCompleted;
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
        {
            NetworkManager.SceneManager.OnLoadEventCompleted -= HandleSceneEventCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted -= HandleSceneEventCompleted;
        }
        StopAllCoroutines();
        busy = false;
        fadeAlpha = fadeTarget = 0f;
    }

    /// <summary>
    /// Requests the ship to depart on the current contract. Only the host can do this, and only if the ship is at the correct dock.
    /// </summary>
    public void RequestDeparture()
    {
        if (!IsServer || busy) return;
        RunManager run = RunManager.I;
        if (run == null || run.State != RunState.AtIsland || !run.HasContract) return;

        ContractDefinition c = run.ActiveContract;
        if(!c.HasTarget)
        {
            Debug.LogError($"Contract '{c.name}' has no target coordinate. Voyages end at a marker in the ocean, so it needs one.");
            return;
        }
        if (c.OriginDockId != CurrentDockId)
        {
            Debug.LogWarning($"Contract '{c.name}' leaves from '{c.OriginDockId}', but the ship is at '{CurrentDockId}'.");
            return;
        }
        if (CargoManager.I != null && CargoManager.I.BlocksDeparture())
        {
            Debug.Log("Can't set sail: no cargo is loaded.");
            return;
        }
        StartCoroutine(Depart(c));
    }

    private void HandleCoordinateReached()
    {
        if (IsServer && !busy) StartCoroutine(Arrive());
    }

    private void HandleRunFailed(string reason)
    {
        if (IsServer) StartCoroutine(ReturnAfterFailure());
    }

    /// <summary>
    /// Starts a voyage from the given contract. Fades out, loads the ocean scene, moves the ship to the ocean berth, and fades in.
    /// </summary>
    /// <param name="c"> The contract to depart with.</param>
    /// <returns> IEnumerator for the departure.</returns>
    private IEnumerator Depart(ContractDefinition c)
    {
        busy = true;
        voyageOrigin = c.OriginDockId;

        yield return FadeOut("Casting off...");
        if (CargoManager.I != null) CargoManager.I.ServerLeavePort(); // unloaded cargo stays on the dock
        yield return SwapScenes(SceneFor(c.OriginDockId), oceanScene);
        MoveShipTo(oceanBerthId);
        currentDock.Value = default;

        // Only now: hazards and events start around the ship's new position, not back at the island.
        RunManager.I.BeginVoyage();

        yield return FadeIn();
        busy = false;
    }

    /// <summary>
    /// Arrives at the destination dock for the current contract. 
    /// Fades out, completes the delivery, loads the destination island scene, moves the ship to the destination berth, and fades in.
    /// </summary>
    /// <returns> IEnumerator for the arrival.</returns>
    private IEnumerator Arrive()
    {
        busy = true;
        yield return FadeOut("Land ho!");

        // The ship may have sunk during the fade. Then the failure return takes over.
        RunManager run = RunManager.I;
        if(run == null || run.State != RunState.Sailing || !run.CoordinateReached)
        {
            busy = false;
            yield break;
        }

        ContractDefinition contract = run.ActiveContract;
        run.CompleteDelivery();

        yield return SwapScenes(oceanScene, SceneFor(contract.DestinationDockId));
        MoveShipTo(contract.DestinationDockId);
        currentDock.Value = new FixedString64Bytes(contract.DestinationDockId);

        yield return FadeIn();
        busy = false;
    }

    /// <summary>
    /// Returns the ship to the island it left from after a failed voyage. Waits for any fade to finish first.
    /// </summary>
    /// <returns> IEnumerator for the return.</returns>
    private IEnumerator ReturnAfterFailure()
    {
        while(busy) yield return null; // e.g. sank during the arrival fade
        if(!AtSea) yield break; // already back at the island

        busy = true;
        string home = string.IsNullOrEmpty(voyageOrigin) ? homeDockId : voyageOrigin;

        yield return FadeOut("The crew is towed back to port...");
        yield return SwapScenes(oceanScene, SceneFor(home));
        MoveShipTo(home);
        currentDock.Value = new FixedString64Bytes(home);

        yield return FadeIn();
        busy = false;
    }

    /// <summary>
    /// Gets the scene name for a given dock id. Logs an error if the dock id is not found in the ports list.
    /// </summary>
    /// <param name="dockId"> The dock id to look up.</param>
    /// <returns> The scene name for the dock id, or null if not found.</returns>
    private string SceneFor(string dockId)
    {
        foreach (Port port in ports)
        {
            if (port.dockId == dockId) return port.scene;
        }
        Debug.LogError($"VoyageDirector: no port scene for dock '{dockId}'. Add it to Ports.");
        return null;
    }

    /// <summary>
    /// Moves the ship to the given berth, if it exists. If not, logs an error and leaves the ship where it is.
    /// </summary>
    /// <param name="berthId"> The id of the berth to move to.</param>
    private void MoveShipTo(string berthId)
    {
        ShipBerth berth = ShipBerth.Find(berthId);
        if(berth == null)
        {
            Debug.LogError($"VoyageDirector: no ShipBerth '{berthId}' is loaded. The ship stays where it is.");
            return;
        }
        if(helm != null) helm.ForceRelease(); // the boat arrives stopped; nobody keeps holding a throttle
        boat.Transport(berth.transform.position, berth.transform.rotation);
    }

    /// <summary>
    /// Swaps two scenes through NGO. Does nothing if the "from" scene is empty.
    /// </summary>
    /// <param name="from"> The name of the scene to unload.</param>
    /// <param name="to"> The name of the scene to load.</param>
    /// <returns> IEnumerator for the swap.</returns>
    private IEnumerator SwapScenes(string from, string to)
    {
        yield return LoadScene(to);
        yield return UnloadScene(from);
    }

    /// <summary>
    /// Loads a scene through NGO, waiting for it to complete or time out. Does nothing if the scene is already loaded.
    /// </summary>
    /// <param name="scene"> The name of the scene to load.</param>
    /// <returns> IEnumerator for the load.</returns>
    private IEnumerator LoadScene(string scene)
    {
        if(string.IsNullOrEmpty(scene) || SceneManager.GetSceneByName(scene).isLoaded) yield break;
        yield return RunSceneEvent(scene, () => NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Additive));
    }

    /// <summary>
    /// Unloads a scene through NGO, waiting for it to complete or time out. Does nothing if the scene is not loaded.
    /// </summary>
    /// <param name="scene"> The name of the scene to unload.</param>
    /// <returns> IEnumerator for the unload.</returns>
    private IEnumerator UnloadScene(string scene)
    {
        if(string.IsNullOrEmpty(scene)) yield break;
        Scene s = SceneManager.GetSceneByName(scene);
        if(!s.isLoaded) yield break;
        yield return RunSceneEvent(scene, () => NetworkManager.SceneManager.UnloadScene(s));
    }

    /// <summary>
    /// Runs a scene load/unload event and waits for it to complete, with a timeout.
    /// </summary>
    /// <param name="scene"> The scene to load/unload.</param>
    /// <param name="start"> A function that starts the scene event and returns its initial status.</param>
    /// <returns> IEnumerator for the scene event.</returns>
    private IEnumerator RunSceneEvent(string scene, Func<SceneEventProgressStatus> start)
    {
        float giveUpAt = Time.time + sceneTimeout;

        SceneEventProgressStatus status;
        while((status = start()) == SceneEventProgressStatus.SceneEventInProgress)
        {
            if(Time.time > giveUpAt)
            {
                Debug.LogError($"VoyageDirector: timed out waiting to start '{scene}'.");
                yield break;
            }
            yield return null;
        }
        if(status != SceneEventProgressStatus.Started)
        {
            Debug.LogError($"VoyageDirector: couldn't load/unload '{scene}' ({status}). Is it in Build Settings?");
            yield break;
        }

        waitingForScene = scene;
        while(waitingForScene != null && Time.time < giveUpAt) yield return null;
        if(waitingForScene != null)
        {
            Debug.LogWarning($"VoyageDirector: '{scene}' didn't finish on every client in {sceneTimeout:0}s. Carrying on.");
            waitingForScene = null;
        }
    }

    /// <summary>
    /// Handles a scene load/unload event completing. If the scene that was being waited for is done, clears the waitingForScene flag.
    /// </summary>
    /// <param name="sceneName"> The name of the scene that completed loading/unloading.</param>
    /// <param name="mode"> The mode of the scene event (LoadSceneMode.Additive or LoadSceneMode.Single).</param>
    /// <param name="completed"> List of client IDs that completed the scene event.</param>
    /// <param name="timedOut"> List of client IDs that timed out waiting for the scene event.</param>
    private void HandleSceneEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (sceneName == waitingForScene) waitingForScene = null;
    }

    /// <summary>
    /// Fades the screen to black over the given number of seconds, with an optional caption.
    /// </summary>
    /// <param name="text"> Optional caption to show while the screen is black.</param>
    /// <returns> IEnumerator for the fade.</returns>
    private IEnumerator FadeOut(string text)
    {
        FadeClientRpc(true, fadeOutTime, text);
        yield return new WaitForSeconds(fadeOutTime + 0.25f); // wait a bit longer so the caption is visible before the scene swap
    }

    /// <summary>
    /// Fades the screen back to normal over the given number of seconds.
    /// </summary>
    /// <returns> IEnumerator for the fade.</returns>
    private IEnumerator FadeIn()
    {
        FadeClientRpc(false, fadeInTime, ""); // NGO can't send a null string in an RPC.
        yield return new WaitForSeconds(fadeInTime);
    }

    /// <summary>
    /// Fades the screen to black or back to normal over the given number of seconds, with an optional caption.
    /// </summary>
    /// <param name="toBlack"> True to fade to black, false to fade back to normal.</param>
    /// <param name="seconds"> Time in seconds to fade. If zero or negative, fades instantly.</param>
    /// <param name="text"> Optional caption to show while the screen is black. Ignored if fading back to normal.</param>
    [ClientRpc]
    private void FadeClientRpc(bool toBlack, float seconds, string text)
    {
        fadeTarget = toBlack ? 1f : 0f;
        fadeSpeed = seconds > 0f ? 1f / seconds : 1000f;
        if(toBlack)
        {
            caption = text;
            GatherLocalPlayer();
        }
    }

    /// <summary>
    /// Gathers the local player and puts them on deck if they are not already on board.
    /// </summary>
    private void GatherLocalPlayer()
    {
        PlayerController player = PlayerController.Local;
        if (player == null || boat == null) return;

        var cc = player.GetComponent<CharacterController>();
        if(cc != null && boat.IsCarrying(cc)) return; // already on board

        Transform spot = DeckSpot(NetworkManager.LocalClientId);
        if(spot != null)
        {
            player.Teleport(spot.position, spot.rotation);
        }
    }

    /// <summary>
    /// Gets a deck spot for the given client ID.
    /// </summary>
    /// <param name="clientId">The client ID.</param>
    /// <returns>The Transform of the deck spot.</returns>
    public Transform DeckSpot(ulong clientId)
    {
        if (deckSpawns == null || deckSpawns.Length == 0) return null;
        return deckSpawns[(int)(clientId % (ulong)deckSpawns.Length)];
    }

    // Update is called once per frame
    private void Update()
    {
        fadeAlpha = Mathf.MoveTowards(fadeAlpha, fadeTarget, fadeSpeed * Time.deltaTime);
    }

    private void OnGUI()
    {
        if (fadeAlpha <= 0f) return;
        GUI.depth = -1000; // on top of every other OnGUI

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, fadeAlpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, fadeAlpha);
        if (!string.IsNullOrEmpty(caption))
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0, Screen.height / 2f - 30, Screen.width, 60), caption, style);
        }
        GUI.color = old;
    }
}
