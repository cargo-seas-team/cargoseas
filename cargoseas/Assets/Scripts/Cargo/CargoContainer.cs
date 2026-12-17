using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// One shipping container. The host decides everything; every machine places it from synced state.
///
///   Yard      resting somewhere (dock, cargo yard). Kinematic at a synced pose. Can be hooked.
///   Hooked    hanging from a DockCrane's hook. Follows the hook on every machine.
///   Loaded    locked into a ship slot. Follows the slot (and so the ship) on every machine.
///   Unlashed  still in its slot, but a hit shook its lashing loose. Anyone can re-lash it (E).
///             If nobody does in time, it's washed overboard.
///   Falling   dropped or washed overboard. The host simulates physics and syncs the pose.
///             Lands -> Yard. Sinks below the water -> lost.
///
/// No NetworkTransform: position always comes from the state above, so nothing fights over it.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public class CargoContainer : NetworkBehaviour, IInteractable
{
    public enum CargoState : byte { Yard, Hooked, Loaded, Unlashed, Falling }

    public static readonly List<CargoContainer> All = new List<CargoContainer>();

    [Tooltip("The renderer to tint by condition. Optional.")]
    [SerializeField] private Renderer body;
    [Tooltip("Below this height (water level is 0) a falling container counts as lost.")]
    [SerializeField] private float sinkDepth = -3f;
    [Tooltip("How long a Falling container must be still before it counts as resting (Yard).")]
    [SerializeField] private float settleTime = 1f;

    private readonly NetworkVariable<CargoState> state = new NetworkVariable<CargoState>(CargoState.Yard);
    private readonly NetworkVariable<int> slot = new NetworkVariable<int>(-1);
    private readonly NetworkVariable<float> condition = new NetworkVariable<float>(1f);
    private readonly NetworkVariable<Vector3> posePos = new NetworkVariable<Vector3>();
    private readonly NetworkVariable<Quaternion> poseRot = new NetworkVariable<Quaternion>(Quaternion.identity);
    private readonly NetworkVariable<NetworkBehaviourReference> crane = new NetworkVariable<NetworkBehaviourReference>();
    private readonly NetworkVariable<double> unlashDeadline = new NetworkVariable<double>(); // server time

    private Rigidbody rb;
    private BoxCollider box;
    private float stillFor;
    private MaterialPropertyBlock tint;

    public CargoState State => state.Value;
    public int Slot => slot.Value;
    public float Condition => condition.Value;
    /// <summary> Counts toward the delivery: in a slot, lashed or not. </summary>
    public bool Aboard => state.Value == CargoState.Loaded || state.Value == CargoState.Unlashed;
    public bool CanBeHooked => state.Value == CargoState.Yard || Aboard;
    /// <summary> Seconds left to re-lash it (only meaningful while Unlashed). </summary>
    public float LashTimeLeft => Mathf.Max(0f, (float)(unlashDeadline.Value - NetworkManager.ServerTime.Time));
    /// <summary> Half the container's height, from its centre. </summary>
    public float HalfHeight => box.size.y * 0.5f * transform.lossyScale.y;
    /// <summary> Where a crane hook grabs it: the middle of the roof. </summary>
    public Vector3 GrabPoint => transform.position + transform.up * HalfHeight;

    public string Prompt => state.Value == CargoState.Unlashed ? $"Re-lash container ({LashTimeLeft:0}s)" : null;

    public void Interact(PlayerInteractor interactor)
    {
        if (state.Value == CargoState.Unlashed) LashServerRpc();
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.None;
        if (body == null) body = GetComponentInChildren<Renderer>();
        tint = new MaterialPropertyBlock();
    }

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        if (IsServer)
        {
            posePos.Value = transform.position;
            poseRot.Value = transform.rotation;
        }
        else
        {
            transform.SetPositionAndRotation(posePos.Value, poseRot.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
    }

    /// <summary>
    /// Host: the container has been damaged. Reduces its condition, clamped to 0. If it reaches 0, it is ruined and cannot be re-lashed.
    /// </summary>
    /// <param name="amount"> The amount of damage to apply. Must be positive.</param>
    public void ServerDamage(float amount)
    {
        if (!IsServer || amount <= 0f) return;
        condition.Value = Mathf.Max(0f, condition.Value - amount);
    }

    /// <summary>
    /// Host: the container's lashing has been shaken loose. If nobody re-lashes it in time, it will be washed overboard.
    /// </summary>
    /// <param name="seconds"> How long until it is washed overboard if nobody re-lashes it. </param>
    public void ServerUnlash(float seconds)
    {
        if (!IsServer || state.Value != CargoState.Loaded) return;
        unlashDeadline.Value = NetworkManager.ServerTime.Time + seconds;
        state.Value = CargoState.Unlashed;
    }

    /// <summary>
    /// Host: the crane hooked it. It is now hanging from the crane's hook and follows it on every machine.
    /// </summary>
    /// <param name="byCrane"> The crane that hooked the container. </param>
    public void ServerHook(DockCrane byCrane)
    {
        if (!IsServer || !CanBeHooked) return;
        crane.Value = new NetworkBehaviourReference(byCrane);
        slot.Value = -1;
        SetKinematic(true);
        state.Value = CargoState.Hooked;
    }

    /// <summary>
    /// Host: the crane released it. If there's a free slot nearby, it goes into that slot; otherwise it drops into the sea.
    /// </summary>
    /// <param name="snapRadius"> The radius within which to search for a free slot. If a free slot is found, the container is loaded into that slot; otherwise, it is dropped.</param>
    public void ServerRelease(float snapRadius)
    {
        if (!IsServer || state.Value != CargoState.Hooked) return;
        crane.Value = default;

        CargoHold hold = CargoHold.I;
        int free = hold != null ? hold.FindFreeSlotNear(transform.position, snapRadius) : -1;
        if (free >= 0)
        {
            slot.Value = free;
            state.Value = CargoState.Loaded;
            return;
        }
        Drop(Vector3.zero);
    }

    /// <summary>
    /// Host: the container is being loaded into a ship slot. This is called by the crane when it places the container into a slot.
    /// </summary>
    /// <param name="slotIndex"> The index of the slot into which the container is being loaded.</param>
    public void ServerLoadInto(int slotIndex)
    {
        if (!IsServer) return;
        crane.Value = default;
        slot.Value = slotIndex;
        SetKinematic(true);
        state.Value = CargoState.Loaded;
    }

    /// <summary>
    /// Drops the container with the given impulse.
    /// </summary>
    /// <param name="impulse">The impulse to apply to the container.</param>
    private void Drop(Vector3 impulse)
    {
        slot.Value = -1;
        stillFor = 0f;
        state.Value = CargoState.Falling;
        SetKinematic(false);
        if (impulse != Vector3.zero) rb.AddForce(impulse, ForceMode.VelocityChange);
    }

    /// <summary>
    /// Called when the container is unlashed and nobody re-lashes it in time. It is washed overboard and dropped into the sea.
    /// </summary>
    private void WashOverboard()
    {
        Transform slotT = CargoHold.I != null ? CargoHold.I.SlotTransform(slot.Value) : null;
        Vector3 outward = slotT != null ? Mathf.Sign(slotT.localPosition.x == 0f ? 1f : slotT.localPosition.x) * slotT.right : transform.right;

        // Don't let the hull catch it: it should clear the railing and go into the sea.
        if (CargoHold.I != null) CargoHold.I.IgnoreCollisionsWith(box, true);
        Drop(outward * 9f + Vector3.up * 5f);
        Debug.Log($"{name} was washed overboard!");
    }

    /// <summary>
    /// Sets the rigidbody to kinematic or non-kinematic. If non-kinematic, also clears velocity and angular velocity.
    /// </summary>
    /// <param name="kinematic"> True to make the rigidbody kinematic, false to make it non-kinematic.</param>
    private void SetKinematic(bool kinematic)
    {
        rb.isKinematic = kinematic;
        if (kinematic) return;
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    /// <summary>
    /// Called by a client to re-lash the container. The host checks that it's still unlashed and updates the state to Loaded.
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    private void LashServerRpc()
    {
        if (state.Value == CargoState.Unlashed) state.Value = CargoState.Loaded;
    }

    private void FixedUpdate()
    {
        if (!IsServer || state.Value != CargoState.Falling) return;

        if (transform.position.y < sinkDepth)
        {
            Debug.Log($"{name} sank.");
            NetworkObject.Despawn(true);
            return;
        }

        posePos.Value = transform.position;
        poseRot.Value = transform.rotation;

        stillFor = rb.velocity.sqrMagnitude < 0.01f && rb.angularVelocity.sqrMagnitude < 0.01f ? stillFor + Time.fixedDeltaTime : 0f;
        if (stillFor >= settleTime)
        {
            SetKinematic(true);
            if (CargoHold.I != null) CargoHold.I.IgnoreCollisionsWith(box, false);
            state.Value = CargoState.Yard;
        }
    }

    private void Update()
    {
        if (IsServer && state.Value == CargoState.Unlashed && NetworkManager.ServerTime.Time >= unlashDeadline.Value)
            WashOverboard();
    }

    private void LateUpdate()
    {
        if (!IsSpawned) return;

        switch (state.Value)
        {
            case CargoState.Hooked:
                if (crane.Value.TryGet(out DockCrane c))
                {
                    Vector3 hook = c.HookPosition;
                    transform.SetPositionAndRotation(hook - Vector3.up * (HalfHeight + 0.2f), c.HookRotation);
                }
                break;
            case CargoState.Loaded:
            case CargoState.Unlashed:
                Transform s = CargoHold.I != null ? CargoHold.I.SlotTransform(slot.Value) : null;
                if (s != null)
                {
                    Vector3 p = s.position;
                    // A loose container rattles in its slot, so it's obvious which one needs help.
                    if (state.Value == CargoState.Unlashed) p += s.right * Mathf.Sin(Time.time * 25f) * 0.05f;
                    transform.SetPositionAndRotation(p, s.rotation);
                }
                break;
            default:
                if (!IsServer)
                {
                    float k = 1f - Mathf.Exp(-Time.deltaTime * 15f);
                    transform.SetPositionAndRotation(
                        Vector3.Lerp(transform.position, posePos.Value, k),
                        Quaternion.Slerp(transform.rotation, poseRot.Value, k));
                }
                else if (state.Value == CargoState.Yard)
                {
                    // Keep the synced pose current (e.g. right after being placed by the host).
                    if (posePos.Value != transform.position) posePos.Value = transform.position;
                    if (poseRot.Value != transform.rotation) poseRot.Value = transform.rotation;
                }
                break;
        }
        UpdateTint();
    }

    /// <summary>
    /// Updates the tint of the container based on its condition and state. 
    /// Healthy containers are displayed in their original color, while ruined containers are shown in dark red. 
    /// If the container is unlashed, it blinks to stand out during a storm.
    /// </summary>
    private void UpdateTint()
    {
        if(body == null) return;
        // Healthy = original colour, ruined = dark red. Unlashed blinks so it stands out in a storm.
        Color c = Color.Lerp(new Color(0.35f, 0.05f, 0.05f), Color.white, condition.Value);
        if (state.Value == CargoState.Unlashed && Mathf.Repeat(Time.time, 0.5f) < 0.25f) c = new Color(1f, 0.2f, 0.1f);
        body.GetPropertyBlock(tint);
        tint.SetColor("_Color", c);
        body.SetPropertyBlock(tint);
    }
}
