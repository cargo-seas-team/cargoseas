using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A dock crane one player operates from its console (CraneConsole), like the helm.
///   A / D   swing the boom          W / S   trolley out / in
///   R / F   hook up / down          Space   grab / let go          E   step away
///
/// The host moves the crane from the operator's input and syncs three numbers (swing, reach, hook height).
/// Every machine draws the boom, trolley, cable and hook from those, eased so it looks smooth.
/// Lives in an island scene with its own NetworkObject (spawned and despawned with the scene).
/// </summary>
public class DockCrane : NetworkBehaviour
{
    private const ulong NoOperator = ulong.MaxValue;

    [Header("Parts (the builder sets these)")]
    [Tooltip("Turns to swing the boom. At the top of the tower.")]
    [SerializeField] private Transform slewPivot;
    [Tooltip("Rides along the boom (local Z of the slew pivot).")]
    [SerializeField] private Transform trolley;
    [Tooltip("The hook block. Positioned under the trolley.")]
    [SerializeField] private Transform hook;
    [Tooltip("Stretched from trolley to hook. A unit-tall cylinder/cube centred on its pivot.")]
    [SerializeField] private Transform cable;
    [Tooltip("Where the operator stands.")]
    [SerializeField] private Transform operatorPoint;

    [Header("Limits (metres, degrees)")]
    [SerializeField] private float minReach = 6f;
    [SerializeField] private float maxReach = 32f;
    [Tooltip("Hook height above the crane's base.")]
    [SerializeField] private float minHookHeight = 1f;
    [SerializeField] private float maxHookHeight = 20f;

    [Header("Speeds")]
    [SerializeField] private float slewSpeed = 20f;
    [SerializeField] private float trolleySpeed = 4f;
    [SerializeField] private float hoistSpeed = 3f;

    [Header("Grabbing")]
    [Tooltip("How close the hook must be to a container's roof to grab it.")]
    [SerializeField] private float grabRadius = 2.5f;
    [Tooltip("How far sideways from a free ship slot a released container still locks into it.")]
    [SerializeField] private float snapRadius = 2.5f;

    [Header("Keys")]
    [SerializeField] private KeyCode hookUp = KeyCode.R;
    [SerializeField] private KeyCode hookDown = KeyCode.F;
    [SerializeField] private KeyCode grabKey = KeyCode.Space;
    [SerializeField] private KeyCode exitKey = KeyCode.E;

    private readonly NetworkVariable<ulong> operatorId = new NetworkVariable<ulong>(NoOperator);
    private readonly NetworkVariable<float> netSlew = new NetworkVariable<float>();
    private readonly NetworkVariable<float> netReach = new NetworkVariable<float>(12f);
    private readonly NetworkVariable<float> netHook = new NetworkVariable<float>(12f);
    private readonly NetworkVariable<NetworkBehaviourReference> carrying = new NetworkVariable<NetworkBehaviourReference>();

    // Host: the operator's current input
    private float inSlew, inTrolley, inHoist;

    // Every machine: what's drawn (eased toward the synced values)
    private float viewSlew, viewReach, viewHook;

    // Local: this machine's player while operating
    private PlayerController localOperator;
    private PlayerInteractor localInteractor;
    private int enteredFrame = -1, releasedFrame = -1;
    private Vector3 sentInput;

    public bool IsOccupied => operatorId.Value != NoOperator;
    private bool IAmOperator => IsOccupied && operatorId.Value == NetworkManager.LocalClientId;
    public bool IsCarrying => carrying.Value.TryGet(out CargoContainer _);

    /// <summary> The hook's world position, as drawn on this machine. </summary>
    public Vector3 HookPosition => hook != null ? hook.position : transform.position;
    /// <summary> A hooked container hangs lined up with the boom. </summary>
    public Quaternion HookRotation => Quaternion.Euler(0f, slewPivot != null ? slewPivot.eulerAngles.y : 0f, 0f);

    public override void OnNetworkSpawn()
    {
        operatorId.OnValueChanged += HandleOperatorChanged;
        if (IsServer)
        {
            NetworkManager.OnClientDisconnectCallback += HandleClientLeft;
            netSlew.Value = slewPivot != null ? slewPivot.localEulerAngles.y : 0f;
        }
        viewSlew = netSlew.Value;
        viewReach = netReach.Value;
        viewHook = netHook.Value;
    }

    public override void OnNetworkDespawn()
    {
        operatorId.OnValueChanged -= HandleOperatorChanged;
        if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= HandleClientLeft;
        if (localOperator != null) ExitLocal();
    }

    public string ConsolePrompt => IsOccupied ? null : "Operate crane";

    /// <summary>
    /// Called by the console when a player presses E on it. If the crane is free, they become the operator.
    /// </summary>
    public void TryOperate()
    {
        if (!IsSpawned || IsOccupied || Time.frameCount == releasedFrame) return;
        OperateServerRpc();
    }

    /// <summary>
    /// Called by the console when a player presses E on it. If the crane is free, they become the operator.
    /// </summary>
    /// <param name="rpc"> The RPC parameters, automatically filled in by Netcode. </param>
    [ServerRpc(RequireOwnership = false)]
    private void OperateServerRpc(ServerRpcParams rpc = default)
    {
        if (IsOccupied) return;
        operatorId.Value = rpc.Receive.SenderClientId;
    }

    /// <summary>
    /// Called by the local operator when they press E again to step away from the crane. Only the operator can do this.
    /// </summary>
    /// <param name="rpc"> The RPC parameters, automatically filled in by Netcode. </param>
    [ServerRpc(RequireOwnership = false)]
    private void StepAwayServerRpc(ServerRpcParams rpc = default)
    {
        if (rpc.Receive.SenderClientId == operatorId.Value) ClearOperator();
    }

    /// <summary>
    /// Called by the host when a client leaves the game. If they were operating this crane, it becomes free.
    /// </summary>
    /// <param name="clientId"> The client that left. </param>
    private void HandleClientLeft(ulong clientId)
    {
        if (operatorId.Value == clientId) ClearOperator();
    }

    /// <summary>
    /// Called by the host to clear the operator (e.g. they left the game or stepped away).
    /// The hook stays where it is, so the next operator can carry on.
    /// </summary>
    private void ClearOperator()
    {
        inSlew = inTrolley = inHoist = 0f;
        operatorId.Value = NoOperator;
        // Whatever is on the hook stays there; the next operator can carry on.
    }

    /// <summary>
    /// Called on every machine when the operator changes. 
    /// If this machine's player is now the operator, they enter local mode (movement locked, interactor disabled, teleported to the console). 
    /// If they were the operator and now aren't, they exit local mode.
    /// </summary>
    /// <param name="previous"> The previous operator's client ID, or ulong.MaxValue if there was none. </param>
    /// <param name="current"> The new operator's client ID, or ulong.MaxValue if there is none. </param>
    private void HandleOperatorChanged(ulong previous, ulong current)
    {
        ulong me = NetworkManager.LocalClientId;
        if (current == me && previous != me) EnterLocal();
        else if (previous == me && current != me) ExitLocal();
    }

    /// <summary>
    /// Called on the local operator when they start operating this crane. 
    /// Locks their movement, disables their interactor, and teleports them to the console.
    /// </summary>
    private void EnterLocal()
    {
        localOperator = PlayerController.Local;
        if (localOperator == null) return;
        localInteractor = localOperator.GetComponent<PlayerInteractor>();
        localOperator.MovementLocked = true;
        if (localInteractor != null) localInteractor.enabled = false; // the crane handles E while operating
        enteredFrame = Time.frameCount;
        sentInput = Vector3.zero;
        if (operatorPoint != null) localOperator.Teleport(operatorPoint.position, operatorPoint.rotation);
    }

    /// <summary>
    /// Called on the local operator when they stop operating this crane.
    /// </summary>
    private void ExitLocal()
    {
        if (localOperator != null) localOperator.MovementLocked = false;
        if (localInteractor != null) localInteractor.enabled = true;
        localOperator = null;
        localInteractor = null;
        releasedFrame = Time.frameCount;
    }

    private void Update()
    {
        if (IAmOperator && localOperator != null) ReadLocalInput();
        if (IsServer && IsSpawned) Simulate(Time.deltaTime);
        UpdateVisuals(Time.deltaTime);
    }

    /// <summary>
    /// Called on the local operator every frame to read their input and send it to the host.
    /// </summary>
    private void ReadLocalInput()
    {
        var input = new Vector3(
            Input.GetAxisRaw("Horizontal"),
            Input.GetAxisRaw("Vertical"),
            (Input.GetKey(hookUp) ? 1f : 0f) - (Input.GetKey(hookDown) ? 1f : 0f));
        if (input != sentInput)
        {
            sentInput = input;
            SetInputServerRpc(input);
        }
        if (Input.GetKeyDown(grabKey)) ToggleGrabServerRpc();
        if (Time.frameCount != enteredFrame && Input.GetKeyDown(exitKey)) StepAwayServerRpc();
    }

    /// <summary>
    /// Called on the host when the local operator sends their input. Updates the crane's state if the sender is the current operator.
    /// </summary>
    /// <param name="input"> The input vector: x = slew, y = trolley, z = hoist. Each component is -1 to 1. </param>
    /// <param name="rpc"> The RPC parameters, automatically filled in by Netcode. </param>
    [ServerRpc(RequireOwnership = false)]
    private void SetInputServerRpc(Vector3 input, ServerRpcParams rpc = default)
    {
        if (rpc.Receive.SenderClientId != operatorId.Value) return;
        inSlew = Mathf.Clamp(input.x, -1f, 1f);
        inTrolley = Mathf.Clamp(input.y, -1f, 1f);
        inHoist = Mathf.Clamp(input.z, -1f, 1f);
    }

    /// <summary>
    /// Called on the host when the local operator presses the grab key. 
    /// If they're carrying a container, it releases it. If not, it grabs the nearest container within range.
    /// </summary>
    /// <param name="rpc"> The RPC parameters, automatically filled in by Netcode. </param>
    [ServerRpc(RequireOwnership = false)]
    private void ToggleGrabServerRpc(ServerRpcParams rpc = default)
    {
        if (rpc.Receive.SenderClientId != operatorId.Value) return;

        if (carrying.Value.TryGet(out CargoContainer held))
        {
            carrying.Value = default;
            held.ServerRelease(snapRadius);
            return;
        }

        // Grab the nearest container whose roof is close to the hook (host's hook = synced values, no easing lag).
        Vector3 hookPos = ComputeHook(netSlew.Value, netReach.Value, netHook.Value);
        CargoContainer best = null;
        float bestSqr = grabRadius * grabRadius;
        foreach (CargoContainer c in CargoContainer.All)
        {
            if (!c.CanBeHooked) continue;
            float d = (c.GrabPoint - hookPos).sqrMagnitude;
            if (d < bestSqr) { best = c; bestSqr = d; }
        }
        if (best == null) return;
        best.ServerHook(this);
        carrying.Value = new NetworkBehaviourReference(best);
    }

    /// <summary>
    /// Called on the host every frame to update the crane's state based on the operator's input.
    /// </summary>
    /// <param name="dt"> The time since the last frame, in seconds. </param>
    private void Simulate(float dt)
    {
        if (inSlew != 0f) netSlew.Value = Mathf.Repeat(netSlew.Value + inSlew * slewSpeed * dt, 360f);
        if (inTrolley != 0f) netReach.Value = Mathf.Clamp(netReach.Value + inTrolley * trolleySpeed * dt, minReach, maxReach);
        if (inHoist != 0f) netHook.Value = Mathf.Clamp(netHook.Value + inHoist * hoistSpeed * dt, minHookHeight, maxHookHeight);
    }

    /// <summary>
    /// Computes the world position of the crane's hook based on the given slew, reach, and height.
    /// </summary>
    /// <param name="slew"> The rotation around the vertical axis, in degrees. </param>
    /// <param name="reach"> The distance the trolley is extended from the crane's base. </param>
    /// <param name="height"> The height of the hook above the crane's base. </param>
    /// <returns> The world position of the hook. </returns>
    private Vector3 ComputeHook(float slew, float reach, float height)
    {
        Quaternion yaw = transform.rotation * Quaternion.Euler(0f, slew, 0f);
        return transform.position + yaw * new Vector3(0f, 0f, reach) + transform.up * height;
    }

    /// <summary>
    /// Called on every machine every frame to update the visual representation of the crane based on the synced values.
    /// </summary>
    /// <param name="dt"> The time since the last frame, in seconds. </param>
    private void UpdateVisuals(float dt)
    {
        float k = IsServer ? 1f : 1f - Mathf.Exp(-12f * dt);
        viewSlew = Mathf.LerpAngle(viewSlew, netSlew.Value, k);
        viewReach = Mathf.Lerp(viewReach, netReach.Value, k);
        viewHook = Mathf.Lerp(viewHook, netHook.Value, k);

        if (slewPivot != null) slewPivot.localRotation = Quaternion.Euler(0f, viewSlew, 0f);
        if (trolley != null) trolley.localPosition = new Vector3(0f, trolley.localPosition.y, viewReach);
        if (hook != null) hook.position = ComputeHook(viewSlew, viewReach, viewHook);

        if (cable != null && trolley != null && hook != null)
        {
            Vector3 top = trolley.position, bottom = hook.position;
            cable.position = (top + bottom) * 0.5f;
            cable.rotation = Quaternion.identity;
            Vector3 s = cable.localScale;
            cable.localScale = new Vector3(s.x, Mathf.Max(0.01f, top.y - bottom.y), s.z);
        }
    }

    private void LateUpdate()
    {
        // Hold the operator at the controls (the console is on the dock, so this only stops drifting).
        if (IAmOperator && localOperator != null && operatorPoint != null) localOperator.HoldAt(operatorPoint.position);
    }

    private void OnGUI()
    {
        if (!IAmOperator) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        string held = IsCarrying ? "[Space] let go" : "[Space] grab";
        GUI.Box(new Rect(Screen.width / 2f - 230, Screen.height - 80, 460, 50),
            $"A/D swing   W/S trolley   {hookUp}/{hookDown} hook   {held}   [{exitKey}] step away", style);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
        DrawCircle(transform.position + transform.up * minHookHeight, minReach);
        DrawCircle(transform.position + transform.up * minHookHeight, maxReach);
    }

    private void DrawCircle(Vector3 centre, float r)
    {
        Vector3 prev = centre + transform.forward * r;
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 p = centre + (transform.right * Mathf.Sin(a) + transform.forward * Mathf.Cos(a)) * r;
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
