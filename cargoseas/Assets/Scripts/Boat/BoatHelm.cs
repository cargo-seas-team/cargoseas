using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Steering wheel. Press E to take the helm (needs an accepted contract), W/S throttle, A/D steer,
/// E again to let go. Taking the helm with a contract starts the voyage.
///
/// Networking: the HOST decides who is driving (one driver at a time) and keeps it in a
/// NetworkVariable. The driver's machine reads the keyboard and sends throttle/steer to the host
/// whenever it changes; the host feeds that into the Boat.
/// </summary>
public class BoatHelm : NetworkBehaviour, IInteractable
{
    private const ulong NoDriver = ulong.MaxValue;

    [SerializeField] private Boat boat;
    [Tooltip("Where the player stands while steering. Its blue arrow (Z) should face the bow.")]
    [SerializeField] private Transform seatPoint;
    [SerializeField] private KeyCode exitKey = KeyCode.E;

    private readonly NetworkVariable<ulong> driverId = new NetworkVariable<ulong>(NoDriver);

    // Local-only: set while THIS machine's player is the driver.
    private PlayerController localDriver;
    private PlayerInteractor localInteractor;
    private int enteredFrame = -1;
    private int releasedFrame = -1;
    private float sentThrottle, sentSteer;

    public bool IsOccupied => driverId.Value != NoDriver;

    // In port with a cargo contract and nothing loaded yet: the ship can't leave.
    private static bool NeedsCargo => CargoManager.I != null && CargoManager.I.BlocksDeparture();

    private bool IAmDriver => IsOccupied && driverId.Value == NetworkManager.LocalClientId;

    private void Awake()
    {
        if (boat == null) boat = GetComponentInParent<Boat>();
    }

    public override void OnNetworkSpawn()
    {
        driverId.OnValueChanged += HandleDriverChanged;
        if (IsServer) NetworkManager.OnClientDisconnectCallback += HandleClientLeft;
    }

    public override void OnNetworkDespawn()
    {
        driverId.OnValueChanged -= HandleDriverChanged;
        if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= HandleClientLeft;
        if (localDriver != null) ExitLocal(); // session ended while we were steering
    }

    public string Prompt
    {
        get
        {
            if (IsOccupied) return null;
            if (RunManager.I != null && !RunManager.I.HasContract) return "Accept a contract first";
            if (NeedsCargo) return "Load the cargo first (use the dock crane)";
            return "Take the helm";
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (!IsSpawned || IsOccupied || Time.frameCount == releasedFrame) return;
        if (RunManager.I != null && !RunManager.I.HasContract) return;
        if (NeedsCargo) return;
        TakeHelmServerRpc();
    }

    private void Update()
    {
        if (!IAmDriver || localDriver == null) return;

        // Only send input when it changes. GetAxisRaw is -1/0/1, so this is a handful of messages per voyage.
        float t = Input.GetAxis("Vertical");
        float s = Input.GetAxis("Horizontal");
        if (t != sentThrottle || s != sentSteer)
        {
            sentThrottle = t;
            sentSteer = s;
            SetInputServerRpc(t, s);
        }

        // Ignore the same E press that got us on the helm.
        if (Time.frameCount != enteredFrame && Input.GetKeyDown(exitKey)) ReleaseHelmServerRpc();
    }

    private void LateUpdate()
    {
        // Keep the driver at the wheel.
        if (!IAmDriver || localDriver == null || seatPoint == null) return;
        localDriver.HoldAt(seatPoint.position);
    }

    /// <summary>
    /// Called on the local machine when the player presses E to let go of the helm.
    /// </summary>
    /// <param name="rpcParams"> The RPC parameters, which are not used here.</param>
    [ServerRpc(RequireOwnership = false)]
    private void TakeHelmServerRpc(ServerRpcParams rpcParams = default)
    {
        if (IsOccupied) return;
        if (RunManager.I != null && !RunManager.I.HasContract) return;

        driverId.Value = rpcParams.Receive.SenderClientId;
        boat.SetInput(0f, 0f); // reset input when a new driver takes the helm
        // Taking the helm in port sets sail. Both calls ignore repeats, so it's safe on every take.
        if (VoyageDirector.I != null) VoyageDirector.I.RequestDeparture(); // fade + scene change, then the voyage starts
        else RunManager.I?.StartVoyage(); // single-scene setup (e.g. the MVP scene)
    }

    /// <summary>
    /// Called on the host when the driver sends input. 
    /// The host checks that the sender is the current driver and feeds it into the Boat.
    /// </summary>
    /// <param name="throttle"> The throttle input from the driver, typically from the W/S keys or vertical axis. </param>
    /// <param name="steer"> The steering input from the driver, typically from the A/D keys or horizontal axis. </param>
    /// <param name="rpcParams"> The RPC parameters, which include the sender's client ID. </param>
    [ServerRpc(RequireOwnership = false)]
    private void SetInputServerRpc(float throttle, float steer, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != driverId.Value) return; // only the driver can send input
        boat.SetInput(throttle, steer);
    }

    /// <summary>
    /// Called on the host when the driver presses E to let go of the helm.
    /// </summary>
    /// <param name="rpcParams"> The RPC parameters, which include the sender's client ID. </param>
    [ServerRpc(RequireOwnership = false)]
    private void ReleaseHelmServerRpc(ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != driverId.Value) return; // only the driver can release
        ClearDriver();
    }

    /// <summary>
    /// Called on the host to forcefully release the helm, for example when the driver leaves the game.
    /// </summary>
    public void ForceRelease()
    {
        if (IsServer && IsOccupied) ClearDriver();
    }

    /// <summary>
    /// Called on the host when a client leaves the game. 
    /// If that client was the driver, it clears the driver.
    /// </summary>
    /// <param name="clientId"> The ID of the client that left. </param>
    private void HandleClientLeft(ulong clientId)
    {
        if (driverId.Value == clientId) ClearDriver(); // the driver left the game, so clear it
    }

    /// <summary>
    /// Clears the current driver, allowing someone else to take the helm.
    /// </summary>
    private void ClearDriver()
    {
        boat.SetInput(0f, 0f); // boat coasts to a stop
        driverId.Value = NoDriver;
    }

    /// <summary>
    /// Called on all machines when the driver changes. 
    /// The local machine checks if it is now the driver or was the driver and calls EnterLocal/ExitLocal accordingly.
    /// </summary>
    /// <param name="previous"> The previous driver id. </param>
    /// <param name="current"> The new driver id. </param>
    private void HandleDriverChanged(ulong previous, ulong current)
    {
        ulong me = NetworkManager.LocalClientId;
        if (current == me && previous != me) EnterLocal();
        else if (previous == me && current != me) ExitLocal();
    }

    /// <summary>
    /// Called on the local machine when it becomes the driver. 
    /// Locks movement, disables the interactor, and teleports to the seat point.
    /// </summary>
    private void EnterLocal()
    {
        localDriver = PlayerController.Local;
        if (localDriver == null) return;
        localInteractor = localDriver.GetComponent<PlayerInteractor>();

        localDriver.MovementLocked = true;
        if (localInteractor != null) localInteractor.enabled = false; // the helm handles E while driving
        enteredFrame = Time.frameCount;
        sentThrottle = sentSteer = 0f;

        if (seatPoint != null) localDriver.Teleport(seatPoint.position, seatPoint.rotation);
    }

    /// <summary>
    /// Called on the local machine when it is no longer the driver.
    /// </summary>
    private void ExitLocal()
    {
        if (localDriver != null) localDriver.MovementLocked = false;
        if (localInteractor != null) localInteractor.enabled = true;
        localDriver = null;
        localInteractor = null;
        releasedFrame = Time.frameCount; // so the E that let go doesn't instantly grab the helm again
    }

    private void OnGUI()
    {
        if (!IAmDriver) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 170, Screen.height - 80, 340, 50),
            $"W/S throttle   A/D steer   [{exitKey}] let go\nSpeed: {boat.Speed:0.0} m/s", style);
    }
}