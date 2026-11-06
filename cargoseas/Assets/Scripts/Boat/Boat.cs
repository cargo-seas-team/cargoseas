using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// MVP boat: kinematic, flat-water movement. No buoyancy yet.
///
/// Networking: the HOST simulates the boat (speed, turning, collision probe). Everyone else sees it
/// through a NetworkTransform. The driver's input arrives via BoatHelm -> SetInput on the host.
///
/// Riders: on EVERY machine, any local CharacterController standing inside the deck trigger is
/// carried by however much the boat moved since last frame, no matter who moved it
/// (the host's simulation or the NetworkTransform on a client).
/// </summary>
[DefaultExecutionOrder(-100)] // move the boat before the player moves themselves
[RequireComponent(typeof(Rigidbody))]
public class Boat : NetworkBehaviour
{
    [Header("Speed")]
    [SerializeField] private float maxForwardSpeed = 12f;
    [SerializeField] private float maxReverseSpeed = 3f;
    [SerializeField] private float acceleration = 4f;
    [SerializeField] private float drag = 2f; // how fast it slows with no throttle

    [Header("Turning")]
    [Tooltip("Degrees per second at full forward speed.")]
    [SerializeField] private float turnRate = 35f;
    [Tooltip("Degrees per second when stopped, so you can pivot away from a dock.")]
    [SerializeField] private float idleTurnRate = 20f;

    [Header("Collision")]
    [Tooltip("Distance from the boat's pivot to the bow/stern.")]
    [SerializeField] private float bowLength = 5f;
    [Tooltip("Height of the obstacle probe above the pivot. Should hit islands and docks.")]
    [SerializeField] private float probeHeight = 1.75f;
    [SerializeField] private LayerMask obstacleMask = ~0;

    [Header("Riders")]
    [Tooltip("If the boat jumps further than this in one frame it was a teleport (run reset), so riders aren't dragged along.")]
    [SerializeField] private float teleportDistance = 3f;

    private readonly NetworkVariable<float> netSpeed = new NetworkVariable<float>(0f);

    /// <summary> Current speed in m/s. Simulated on the host, synced to everyone (for the helm HUD). </summary>
    public float Speed => IsServer ? speed : netSpeed.Value;

    private float speed;
    private float throttle; // -1..1
    private float steer; // -1..1

    private NetworkTransform netTransform;
    private Collider deckTrigger;
    private Vector3 lastPos;
    private Quaternion lastRot;

    private readonly HashSet<CharacterController> riders = new HashSet<CharacterController>();
    private readonly List<CharacterController> riderBuffer = new List<CharacterController>();
    private static readonly List<Boat> all = new List<Boat>();

    /// <summary>
    /// Returns true if the given CharacterController is currently being carried by this boat.
    /// </summary>
    /// <param name="cc"> The CharacterController to check. </param>
    /// <returns> True if the CharacterController is currently on the deck of this boat, false otherwise. </returns>
    public bool IsCarrying(CharacterController cc) => riders.Contains(cc);

    /// <summary>
    /// Returns the first boat that is currently carrying the given CharacterController, or null if none are carrying it.
    /// </summary>
    /// <param name="cc"> The CharacterController to check. </param>
    /// <returns> The first boat that is currently carrying the given CharacterController, or null if none are carrying it. </returns>
    public static Boat FindCarrying(CharacterController cc)
    {
        foreach (Boat boat in all)
        {
            if (boat.IsCarrying(cc)) return boat;
        }
        return null;
    }
    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void Reset()
    {
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private void Awake()
    {
        netTransform = GetComponent<NetworkTransform>();
        foreach(Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger)
            {
                deckTrigger = c;
                break;
            }
        }
        if (deckTrigger == null) Debug.LogError("Boat: needs a trigger collider on the root for the deck area.");
        lastPos = transform.position;
        lastRot = transform.rotation;
    }

    /// <summary>
    /// Called by BoatHelm on the host to set the throttle and steer values. Clamped to -1..1.
    /// </summary>
    /// <param name="throttleInput"> -1 = full reverse, 0 = no throttle, 1 = full forward. </param>
    /// <param name="steerInput"> -1 = full left, 0 = straight, 1 = full right. </param>
    public void SetInput(float throttleInput, float steerInput)
    {
        if (!IsServer) return; // only the host simulates the boat
        throttle = Mathf.Clamp(throttleInput, -1f, 1f);
        steer = Mathf.Clamp(steerInput, -1f, 1f);
    }

    /// <summary>
    /// Called by RunReset when the run is reset. Teleports the boat to a new position and rotation,
    /// </summary>
    /// <param name="position"> Position to teleport the boat to. </param>
    /// <param name="rotation"> Rotation to teleport the boat to. </param>
    public void ResetTo(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return; // only the host simulates the boat
        speed = 0f;
        throttle = 0f;
        steer = 0f;
        netSpeed.Value = 0f;

        if(netTransform != null && IsSpawned) netTransform.Teleport(position, rotation, transform.localScale);
        else transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        // Clear the riders list so they don't get dragged along by the teleport.
        riders.Clear();
        lastPos = transform.position;
        lastRot = transform.rotation;
    }

    private void Update()
    {
        if (IsServer) Simulate(Time.deltaTime);

        // Host: carries riders right after moving, so the player's own Move this frame sees the new hull.
        CarryRiders();
    }

    private void LateUpdate()
    {
        // Clients: the NetworkTransform moved the boat at some point this frame; catch up here.
        // (On the host this finds no movement left and does nothing.)
        CarryRiders();
    }

    /// <summary>
    /// Simulate the boat's movement and turning based on throttle and steer input. Only runs on the host.
    /// </summary>
    /// <param name="dt"> Time since last frame. </param>
    private void Simulate(float dt)
    {
        // Speed
        float targetSpeed = throttle >= 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
        float rate = Mathf.Abs(throttle) > 0.01f ? acceleration : drag;
        speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt);

        // Turning gets stronger with speed and flips when reversing
        // A slow pivot is allowed when stopped so you can leave a dock you drove into bow-first.
        float speedFactor = Mathf.Clamp01(Mathf.Abs(speed) / maxForwardSpeed);
        float rateNow = Mathf.Lerp(idleTurnRate, turnRate, speedFactor);
        float direction = speed < -0.01f ? -1f : 1f;
        float yaw = steer * rateNow * direction * dt;

        Vector3 step = transform.forward * speed * dt;
        if(IsBlocked(step))
        {
            speed = 0f; // stop the boat if it hit something
            step = Vector3.zero;
            yaw = 0f; // don't turn if we hit something
        }

        transform.SetPositionAndRotation(transform.position + step, transform.rotation * Quaternion.Euler(0f, yaw, 0f));

        // Only send speed when it changes noticeably, not every frame.
        if (Mathf.Abs(netSpeed.Value - speed) > 0.05f || (speed == 0f && netSpeed.Value != 0f))
            netSpeed.Value = speed;
    }

    /// <summary>
    /// Returns true if the boat's hull would hit an obstacle if it moved by the given step vector. 
    /// Ignores the boat's own colliders, CharacterControllers, and Hazard colliders.
    /// </summary>
    /// <param name="step"> The step vector to test. </param>
    /// <returns> True if the boat would hit an obstacle, false if it can move freely. </returns>
    private bool IsBlocked(Vector3 step)
    {
        if (step.sqrMagnitude < 1e-8f) return false;

        Vector3 origin = transform.position + Vector3.up * probeHeight;
        float distance = bowLength + step.magnitude;
        RaycastHit[] hits = Physics.RaycastAll(origin, step.normalized, distance, obstacleMask, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue; // our own hull/helm
            if (hit.collider is CharacterController) continue; // players don't stop the boat
            if (hit.collider.GetComponentInParent<Hazard>() != null) continue; // sharks swim alongside, they don't block
            return true;
        }
        return false;
    }

    /// <summary>
    /// Moves any CharacterControllers that are standing on the deck trigger by the same amount the boat moved since last frame.
    /// </summary>
    private void CarryRiders()
    {
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;
        if (pos == lastPos && rot == lastRot) return; // no movement, no need to carry riders

        Physics.SyncTransforms(); // make the hull collider's new position visible to the CharacterController this frame

        bool teleported = Vector3.Distance(pos, lastPos) > teleportDistance || Quaternion.Angle(rot, lastRot) > 30f;
        if (teleported)
        {
            riders.Clear(); // don't drag riders along if the boat teleported
        }
        else if (riders.Count > 0)
        {
            Quaternion inverseOld = Quaternion.Inverse(lastRot);
            float yaw = (rot * inverseOld).eulerAngles.y;

            riderBuffer.Clear();
            riderBuffer.AddRange(riders); // copy to avoid modifying the collection while iterating
            foreach (CharacterController cc in riderBuffer)
            {
                // Gone, disabled, or teleported off the boat without a trigger exit -> not a rider any more.
                if (cc == null || !cc.enabled || !OnDeck(cc.transform.position))
                {
                    riders.Remove(cc);
                    continue;
                }

                Transform t = cc.transform;
                Vector3 localOffset = inverseOld * (t.position - lastPos); // convert to local space of the boat's last position/rotation
                Vector3 newWorldPos = pos + rot * localOffset; // convert back to world space of the boat's current position/rotation

                cc.Move(newWorldPos - t.position); // move the rider by the difference between their new and old world positions
                if (yaw != 0f) t.Rotate(0f, yaw, 0f, Space.World); // rotate the rider by the same amount the boat rotated
            }
        }

        lastPos = pos;
        lastRot = rot;
    }

    /// <summary>
    /// Returns true if the given world position is still on the deck trigger, taking into account the boat's movement since last frame.
    /// </summary>
    /// <param name="worldPos"> World position to check. </param>
    /// <returns> True if the position is still on the deck trigger, false if it has moved off. </returns>
    private bool OnDeck(Vector3 worldPos)
    {
        if (deckTrigger == null) return true;
        Vector3 local = Quaternion.Inverse(lastRot) * (worldPos - lastPos); // convert to local space of the boat's last position/rotation
        Vector3 nowWorld = transform.position + transform.rotation * local; // convert back to world space of the boat's current position/rotation
        Vector3 closest = deckTrigger.ClosestPoint(nowWorld); // closest point on the deck trigger to the rider's current position
        return (closest - nowWorld).sqrMagnitude < 0.25f; // if the closest point is very close, the rider is still on the deck
    }

    /// <summary>
    /// Adds a CharacterController to the list of riders when it enters the deck trigger. 
    /// Only runs on the local machine, since the host simulates the boat and carries riders for everyone.
    /// </summary>
    /// <param name="other"> The collider that entered the trigger. </param>
    private void OnTriggerEnter(Collider other)
    {
        if (other is CharacterController cc) riders.Add(cc);
    }

    /// <summary>
    /// Removes a CharacterController from the list of riders when it exits the deck trigger.
    /// </summary>
    /// <param name="other"> The collider that exited the trigger. </param>
    private void OnTriggerExit(Collider other)
    {
        if (other is CharacterController cc) riders.Remove(cc);
    }
}