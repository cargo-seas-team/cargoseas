using UnityEngine;

/// <summary>
/// Steering wheel. Press E to take the helm (needs an accepted contract), W/S throttle, A/D steer,
/// E again to let go. Taking the helm with a contract starts the voyage.
/// Put this on a child object of the Boat that has a Collider.
/// </summary>
public class BoatHelm : MonoBehaviour, IInteractable
{
    [SerializeField] private Boat boat;
    [Tooltip("Where the player stands while steering. Its blue arrow (Z) should face the bow.")]
    [SerializeField] private Transform seatPoint;
    [SerializeField] private KeyCode exitKey = KeyCode.E;

    private PlayerController driver;
    private PlayerInteractor driverInteractor;
    private int enteredFrame = -1;
    private int releasedFrame = -1;

    public bool IsOccupied => driver != null;

    private void Awake()
    {
        if (boat == null) boat = GetComponentInParent<Boat>();
    }

    public string Prompt
    {
        get
        {
            if (IsOccupied) return null;
            if (RunManager.I != null && !RunManager.I.hasContract) return "Accept a contract first";
            return "Take the helm";
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (IsOccupied || Time.frameCount == releasedFrame) return;
        if (RunManager.I != null && !RunManager.I.hasContract) return;

        PlayerController pc = interactor.GetComponent<PlayerController>();
        if (pc == null) return;

        driver = pc;
        driverInteractor = interactor;
        driver.movementLocked = true;
        driverInteractor.enabled = false; // the helm handles E while driving
        enteredFrame = Time.frameCount;

        if (seatPoint != null) MovePlayerToSeat(pc);

        RunManager.I?.StartVoyage();
    }

    private void Update()
    {
        if (!IsOccupied) return;

        boat.SetInput(Input.GetAxisRaw("Vertical"), Input.GetAxisRaw("Horizontal"));

        // Ignore the same E press that got us on the helm.
        if (Time.frameCount != enteredFrame && Input.GetKeyDown(exitKey))
            Release();
    }

    private void Release()
    {
        boat.SetInput(0f, 0f); // boat coasts to a stop
        driver.movementLocked = false;
        driverInteractor.enabled = true;
        driver = null;
        driverInteractor = null;
        releasedFrame = Time.frameCount;
    }

    private void MovePlayerToSeat(PlayerController pc)
    {
        // A CharacterController overrides transform changes unless it's disabled first.
        var cc = pc.GetComponent<CharacterController>();
        cc.enabled = false;
        pc.transform.SetPositionAndRotation(
            seatPoint.position,
            Quaternion.Euler(0f, seatPoint.eulerAngles.y, 0f));
        cc.enabled = true;
    }

    private void OnGUI()
    {
        if (!IsOccupied) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 170, Screen.height - 80, 340, 50),
            $"W/S throttle   A/D steer   [{exitKey}] let go\nSpeed: {boat.Speed:0.0} m/s", style);
    }
}