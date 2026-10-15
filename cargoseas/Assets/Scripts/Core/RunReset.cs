using UnityEngine;

/// <summary>
/// Puts everything back when a run fails, and rescues the player if they fall in the water.
/// Remembers where the boat and player start, so you don't need to set spawn points by hand.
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

    private Vector3 boatStartPos, playerStartPos;
    private Quaternion boatStartRot, playerStartRot;
    private string message;
    private float messageUntil;

    private void Awake()
    {
        if (boat == null) boat = FindObjectOfType<Boat>();
        if (helm == null) helm = FindObjectOfType<BoatHelm>();
        if (player == null) player = FindObjectOfType<PlayerController>();

        boatStartPos = boat.transform.position;
        boatStartRot = boat.transform.rotation;
        playerStartPos = player.transform.position;
        playerStartRot = player.transform.rotation;
    }

    private void Start()
    {
        if (RunManager.I != null) RunManager.I.OnRunFailed += HandleRunFailed;
    }

    private void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnRunFailed -= HandleRunFailed;
    }

    private void HandleRunFailed(string reason)
    {
        helm?.ForceRelease();
        boat.ResetTo(boatStartPos, boatStartRot);
        boat.GetComponent<BoatHealth>()?.Repair();
        player.Teleport(playerStartPos, playerStartRot);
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
            player.Teleport(playerStartPos, playerStartRot);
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