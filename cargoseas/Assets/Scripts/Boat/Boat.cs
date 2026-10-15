using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MVP boat: kinematic, flat-water movement. No buoyancy yet.
/// Carries any CharacterController standing inside its deck trigger, so the player
/// can walk around on deck while the boat moves.
///
/// Setup: put this on the Boat root together with a kinematic Rigidbody and a
/// trigger BoxCollider covering the space above the deck. The hull is a child with a solid collider.
/// </summary>
[DefaultExecutionOrder(-100)] // move the boat before the player moves themselves
[RequireComponent(typeof(Rigidbody))]
public class Boat : MonoBehaviour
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

    public float Speed { get; private set; }

    private float throttle; // -1..1
    private float steer;    // -1..1
    private readonly HashSet<CharacterController> riders = new HashSet<CharacterController>();
    private readonly List<CharacterController> riderBuffer = new List<CharacterController>();

    private void Reset()
    {
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    /// <summary>Called by the helm every frame while someone is steering.</summary>
    public void SetInput(float throttleInput, float steerInput)
    {
        throttle = Mathf.Clamp(throttleInput, -1f, 1f);
        steer = Mathf.Clamp(steerInput, -1f, 1f);
    }

    /// <summary>Teleport the boat and stop it dead. Used when a run resets.</summary>
    public void ResetTo(Vector3 position, Quaternion rotation)
    {
        Speed = 0f;
        throttle = 0f;
        steer = 0f;
        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Speed
        float targetSpeed = throttle >= 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
        float rate = Mathf.Abs(throttle) > 0.01f ? acceleration : drag;
        Speed = Mathf.MoveTowards(Speed, targetSpeed, rate * dt);

        // Turning gets stronger with speed and flips when reversing, like a real boat.
        // A slow pivot is allowed when stopped so you can leave a dock you drove into bow-first.
        float speedFactor = Mathf.Clamp01(Mathf.Abs(Speed) / maxForwardSpeed);
        float rateNow = Mathf.Lerp(idleTurnRate, turnRate, speedFactor);
        float direction = Speed < -0.01f ? -1f : 1f;
        float yaw = steer * rateNow * direction * dt;

        Vector3 step = transform.forward * (Speed * dt);
        if (IsBlocked(step))
        {
            Speed = 0f;
            step = Vector3.zero;
            yaw = 0f;
        }

        Vector3 oldPos = transform.position;
        Quaternion oldRot = transform.rotation;
        transform.SetPositionAndRotation(oldPos + step, Quaternion.Euler(0f, yaw, 0f) * oldRot);

        // Make the hull collider's new position visible to the CharacterController this frame.
        Physics.SyncTransforms();

        CarryRiders(oldPos, oldRot, yaw);
    }

    private bool IsBlocked(Vector3 step)
    {
        if (step.sqrMagnitude < 1e-8f) return false;

        Vector3 origin = transform.position + Vector3.up * probeHeight;
        float distance = bowLength + step.magnitude;
        RaycastHit[] hits = Physics.RaycastAll(origin, step.normalized, distance, obstacleMask, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue; // our own hull/helm
            if (hit.collider is CharacterController) continue;         // players don't stop the boat
            if (hit.collider.GetComponentInParent<Hazard>() != null) continue; // sharks swim alongside, they don't block
            return true;
        }
        return false;
    }

    private void CarryRiders(Vector3 oldPos, Quaternion oldRot, float yaw)
    {
        if (riders.Count == 0) return;
        if (transform.position == oldPos && yaw == 0f) return; // boat didn't move, nothing to carry

        riderBuffer.Clear();
        riderBuffer.AddRange(riders); // copy: trigger callbacks may change the set while we move

        Quaternion inverseOld = Quaternion.Inverse(oldRot);
        foreach (CharacterController cc in riderBuffer)
        {
            if (cc == null) { riders.Remove(cc); continue; }

            Transform t = cc.transform;
            Vector3 localOffset = inverseOld * (t.position - oldPos);
            Vector3 newWorldPos = transform.position + transform.rotation * localOffset;

            cc.Move(newWorldPos - t.position);
            if (yaw != 0f) t.Rotate(0f, yaw, 0f, Space.World);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other is CharacterController cc) riders.Add(cc);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other is CharacterController cc) riders.Remove(cc);
    }
}