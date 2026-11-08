using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Base class for anything the HazardDirector can roll for a voyage.
///
/// Begin is called on EVERY machine when the voyage's hazard starts, End on every machine when
/// it stops (arrived, failed or reset). Inside, check IsServer: the host runs the behaviour and
/// deals damage; everyone else shows it and sends player actions (hitting, extinguishing) to the host.
/// </summary>
public abstract class Hazard : NetworkBehaviour
{
    [Header("Selection")]
    [Tooltip("Relative chance of being picked for a voyage. Higher = more common.")]
    [SerializeField, Min(0f)] private float weight = 1f;
    [Tooltip("Only rolls on contracts whose danger is at or above this.")]
    [SerializeField, Range(0f, 1f)] private float minDangerLevel = 0f;

    public float Weight => weight;
    public float MinDangerLevel => minDangerLevel;

    public abstract string DisplayName { get; }

    /// <summary>
    /// Called on all machines when the voyage's hazard starts. 
    /// The host runs the behaviour and deals damage; 
    /// everyone else shows it and sends player actions (hitting, extinguishing) to the host.
    /// </summary>
    /// <param name="boat"> The boat that the hazard is affecting.</param>
    public abstract void Begin(Boat boat);

    /// <summary>
    /// Called on all machines when the voyage's hazard ends (arrived, failed or reset).
    /// </summary>
    public abstract void End();
}