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
    [SerializeField] private PlayerController player;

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
        if (player == null) player = FindObjectOfType<PlayerController>();

        voyageBoatPos = boat.transform.position;
        voyageBoatRot = boat.transform.rotation;
        safePos = player.transform.position;
        safeRot = player.transform.rotation;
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
            // Remember where this voyage began, so a failure puts us back here.
            voyageBoatPos = boat.transform.position;
            voyageBoatRot = boat.transform.rotation;

            Contract c = RunManager.I.ActiveContract;
            if (c != null && c.Origin != null) SetSafe(c.Origin.RespawnPoint);
        }
        else if (state == RunState.Arrived)
        {
            Contract c = RunManager.I.LastCompletedContract;
            if (c != null && c.Destination != null) SetSafe(c.Destination.RespawnPoint);
        }
    }

    private void SetSafe(Transform point)
    {
        if (point == null) return;
        safePos = point.position;
        safeRot = point.rotation;
    }

    private void HandleRunFailed(string reason)
    {
        helm?.ForceRelease();
        boat.ResetTo(voyageBoatPos, voyageBoatRot);
        boat.GetComponent<BoatHealth>()?.Repair();
        player.Teleport(safePos, safeRot);
        Show($"Run failed: {reason}. Take a new contract.", 4f);
    }

    private void Update()
    {
        if (player.transform.position.y > fallHeight) return;

        bool sailing = RunManager.I != null && RunManager.I.State == RunState.Sailing;
        if (sailing && deckRespawn != null)
        {
            player.Teleport(deckRespawn.position, deckRespawn.rotation);
            Show("Man overboard! You climbed back aboard.", 2.5f);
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