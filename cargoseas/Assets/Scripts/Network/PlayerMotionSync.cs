using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Represents a player's position and orientation, either in world space or relative to a boat.
/// </summary>
public struct PlayerPose : INetworkSerializable, IEquatable<PlayerPose>
{
    public bool Valid; // false until the owner has written a real value
    public ulong BoatId; // NetworkObjectId of the boat we're standing on; 0 = not on a boat
    public Vector3 Position; // boat-local if on a boat, otherwise world
    public float Yaw; // relative to the boat if on one, otherwise world

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Valid);
        s.SerializeValue(ref BoatId);
        s.SerializeValue(ref Position);
        s.SerializeValue(ref Yaw);
    }

    public bool Equals(PlayerPose o) =>
        Valid == o.Valid && BoatId == o.BoatId && Position == o.Position && Yaw == o.Yaw;
    public override bool Equals(object obj) => obj is PlayerPose o && Equals(o);
    public override int GetHashCode() => HashCode.Combine(Valid, BoatId, Position, Yaw);
}

/// <summary>
/// Syncs a player's position
///
/// If positions are sent in world space, a player standing on a moving
/// boat is smoothed separately from the boat, so on other screens they slide around the deck.
/// Instead, while you're on a boat your position is sent RELATIVE TO THE BOAT, and every other
/// machine places you on its own copy of that boat. You stay glued to the deck however the boat moves.
///
/// Owner: writes its pose (after the boat has carried it this frame).
/// Everyone else: smooths toward the latest pose and places the body.
/// </summary>
[DefaultExecutionOrder(100)] // LateUpdate after Boat has moved and carried riders
[RequireComponent(typeof(CharacterController))]
public class PlayerMotionSync : NetworkBehaviour
{
    [Tooltip("How quickly remote players catch up to their latest position. Higher = snappier, lower = smoother.")]
    [SerializeField] private float smoothing = 15f;
    [Tooltip("Further than this from the latest position = a teleport. Jump instead of sliding.")]
    [SerializeField] private float snapDistance = 5f;
    [Tooltip("Don't send movement smaller than this (metres).")]
    [SerializeField] private float sendPositionThreshold = 0.01f;
    [Tooltip("Don't send turning smaller than this (degrees).")]
    [SerializeField] private float sendYawThreshold = 0.5f;

    private readonly NetworkVariable<PlayerPose> pose = new NetworkVariable<PlayerPose>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private CharacterController cc;

    // Remote-copy smoothing state, kept in whichever space the player is in (boat-local or world).
    private bool initialized;
    private ulong frameBoatId;
    private Vector3 smoothedPos;
    private float smoothedYaw;

    private void Awake() => cc = GetComponent<CharacterController>();

    public override void OnNetworkSpawn() => initialized = false;

    private void LateUpdate()
    {
        if (!IsSpawned) return;
        if (IsOwner) Send();
        else Apply();
    }

    /// <summary>
    /// Owner: send our position and orientation to everyone else, either in world space or relative to the boat we're on.
    /// </summary>
    private void Send()
    {
        var p = new PlayerPose { Valid = true };

        Boat boat = Boat.FindCarrying(cc);
        if (boat != null && boat.IsSpawned)
        {
            Transform b = boat.transform;
            p.BoatId = boat.NetworkObjectId;
            p.Position = b.InverseTransformPoint(transform.position);
            p.Yaw = Mathf.DeltaAngle(b.eulerAngles.y, transform.eulerAngles.y);
        }
        else
        {
            p.Position = transform.position;
            p.Yaw = transform.eulerAngles.y;
        }

        PlayerPose old = pose.Value;
        bool changed = !old.Valid
            || old.BoatId != p.BoatId
            || (old.Position - p.Position).sqrMagnitude > sendPositionThreshold * sendPositionThreshold
            || Mathf.Abs(Mathf.DeltaAngle(old.Yaw, p.Yaw)) > sendYawThreshold;

        if (changed) pose.Value = p; // sent on the next network tick
    }

    /// <summary>
    /// Everyone else: smooth toward the latest position and orientation, either in world space or relative to the boat we're on.
    /// </summary>
    private void Apply()
    {
        PlayerPose p = pose.Value;
        if (!p.Valid) return; // owner hasn't sent anything yet

        Transform boat = ResolveBoat(p.BoatId);
        ulong boatId = boat != null ? p.BoatId : 0;

        if (!initialized)
        {
            Snap(p, boat, boatId);
            return;
        }

        // Boarded or left a boat: re-express where the body is NOW in the new space, so there's no pop.
        if (boatId != frameBoatId)
        {
            frameBoatId = boatId;
            if (boat != null)
            {
                smoothedPos = boat.InverseTransformPoint(transform.position);
                smoothedYaw = Mathf.DeltaAngle(boat.eulerAngles.y, transform.eulerAngles.y);
            }
            else
            {
                smoothedPos = transform.position;
                smoothedYaw = transform.eulerAngles.y;
            }
        }

        if ((smoothedPos - p.Position).sqrMagnitude > snapDistance * snapDistance)
        {
            Snap(p, boat, boatId); // teleport (respawn, man overboard...)
            return;
        }

        // Frame-rate independent exponential smoothing.
        float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        smoothedPos = Vector3.Lerp(smoothedPos, p.Position, t);
        smoothedYaw = Mathf.LerpAngle(smoothedYaw, p.Yaw, t);
        Place(boat);
    }

    /// <summary>
    /// Teleport the body to the latest position and orientation, either in world space or relative to the boat we're on.
    /// </summary>
    /// <param name="p"> The latest pose to snap to.</param>
    /// <param name="boat"> The boat transform to use for local-to-world conversion, or null if not on a boat.</param>
    /// <param name="boatId"> The network ID of the boat to snap to, or 0 if not on a boat.</param>
    private void Snap(PlayerPose p, Transform boat, ulong boatId)
    {
        frameBoatId = boatId;
        smoothedPos = p.Position;
        smoothedYaw = p.Yaw;
        initialized = true;
        Place(boat);
    }

    /// <summary>
    /// Place the body at the smoothed position and orientation, either in world space or relative to the boat we're on.
    /// </summary>
    /// <param name="boat"> The boat transform to use for local-to-world conversion, or null if not on a boat.</param>
    private void Place(Transform boat)
    {
        Vector3 world = boat != null ? boat.TransformPoint(smoothedPos) : smoothedPos;
        float yaw = boat != null ? boat.eulerAngles.y + smoothedYaw : smoothedYaw;
        transform.SetPositionAndRotation(world, Quaternion.Euler(0f, yaw, 0f));
    }

    /// <summary>
    /// Resolve a boat's transform from its network ID. Returns null if the ID is 0 or the boat isn't spawned.
    /// </summary>
    /// <param name="id"> The network ID of the boat to resolve.</param>
    /// <returns> The boat's transform, or null if the ID is 0 or the boat isn't spawned.</returns>
    private Transform ResolveBoat(ulong id)
    {
        if (id == 0 || NetworkManager == null) return null;
        return NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject no) ? no.transform : null;
    }
}