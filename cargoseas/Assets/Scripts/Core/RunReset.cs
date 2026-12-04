using UnityEngine;

/// <summary>
/// Puts things back when a run fails, and rescues the player if they fall in the water.
/// Tracks which island is "safe" (where the current voyage started, or where you last arrived)
/// and where the boat was when the voyage began.
/// Put on the RunManager object.
/// </summary>
public class RunReset : MonoBehaviour
{
    [SerializeField] private Boat boat;
    [SerializeField] private BoatHelm helm;
    // The local player. Players are spawned by the network now, so this is looked up at runtime.
    private PlayerController player;
    private bool haveSafe;

    [Tooltip("Where a player who falls overboard mid-voyage is put back. HelmSeat works well.")]
    [SerializeField] private Transform deckRespawn;
    [Tooltip("Below this height the player counts as having fallen in.")]
    [SerializeField] private float fallHeight = -3f;

    private Vector3 voyageBoatPos, safePos;
    private Quaternion voyageBoatRot, safeRot;
    private string message;
    private float messageUntil;

    private void Awake()
    {
        if (boat == null) boat = FindObjectOfType<Boat>();
        if (helm == null) helm = FindObjectOfType<BoatHelm>();

        voyageBoatPos = boat.transform.position;
        voyageBoatRot = boat.transform.rotation;
    }

    /// <summary>
    /// Ensures that the player reference is valid. If not, tries to find the local player.
    /// </summary>
    /// <returns> True if the player reference is valid, false if not.</returns>
    private bool EnsurePlayer()
    {
        if (player != null) return true;
        player = PlayerController.Local;
        if (player == null) return false;

        if (!haveSafe) // until a voyage sets a better one, "safe" is where we spawned
        {
            safePos = player.transform.position;
            safeRot = player.transform.rotation;
            haveSafe = true;
        }
        return true;
    }

    private void Start()
    {
        if (RunManager.I == null) return;
        RunManager.I.OnRunFailed += HandleRunFailed;
        RunManager.I.OnStateChanged += HandleStateChanged;
    }

    private void OnDestroy()
    {
        if (RunManager.I == null) return;
        RunManager.I.OnRunFailed -= HandleRunFailed;
        RunManager.I.OnStateChanged -= HandleStateChanged;
    }

    private void HandleStateChanged(RunState state)
    {
        if (state == RunState.Sailing)
        {
            ContractDefinition c = RunManager.I.ActiveContract;
            DockZone origin = c != null ? DockZone.Find(c.OriginDockId) : null;
            if (origin != null) SetSafe(origin.RespawnPoint);

        }
        else if (state == RunState.Arrived)
        {
            ContractDefinition c = RunManager.I.LastCompletedContract;
            DockZone destination = c != null ? DockZone.Find(c.DestinationDockId) : null;
            if (destination != null) SetSafe(destination.RespawnPoint);
        }
    }

    private void SetSafe(Transform point)
    {
        if (point == null) return;
        safePos = point.position;
        safeRot = point.rotation;
        haveSafe = true;
    }

    private void HandleRunFailed(string reason)
    {
        if (VoyageDirector.I != null)
        {
            // The VoyageDirector fades out and brings the ship and crew back to port itself.
            if (helm != null) helm.ForceRelease();
            boat.GetComponent<BoatHealth>()?.Repair();
            Show($"Run failed: {reason}. Take a new contract.", 4f);
            return;
        }

        helm?.ForceRelease();
        boat.ResetTo(voyageBoatPos, voyageBoatRot);
        boat.GetComponent<BoatHealth>()?.Repair();
        if(EnsurePlayer()) player.Teleport(safePos, safeRot);
        Show($"Run failed: {reason}. Take a new contract.", 4f);
    }

    private void Update()
    {
        if (!EnsurePlayer()) return;
        if (player.transform.position.y > fallHeight) return;

        bool sailing = RunManager.I != null && RunManager.I.State == RunState.Sailing;
        // With separate scenes, only the island the ship is at is loaded, so "safe" is that island's
        // respawn. At sea (or mid scene change) there's no island: back onto the deck.
        VoyageDirector director = VoyageDirector.I;
        Transform island = null;
        if (director != null && !director.AtSea)
        {
            DockZone dock = DockZone.Find(director.CurrentDockId);
            if (dock != null) island = dock.RespawnPoint;
        }
        bool noIsland = director != null && island == null;

        if ((sailing || noIsland) && deckRespawn != null)
        {
            player.Teleport(deckRespawn.position, deckRespawn.rotation);
            if (sailing) Show("Man overboard! You climbed back aboard.", 2.5f);
        }
        else if (island != null)
        {
            player.Teleport(island.position, island.rotation);
        }
        else
        {
            player.Teleport(safePos, safeRot);
        }
    }

    private void Show(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    private void OnGUI()
    {
        if (Time.time >= messageUntil) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 230, Screen.height / 2f - 80, 460, 40), message, style);
    }
}