using Unity.Netcode;

/// <summary>
/// Base class for anything the HazardDirector can roll for a voyage.
///
/// Begin is called on EVERY machine when the voyage's hazard starts, End on every machine when
/// it stops (arrived, failed or reset). Inside, check IsServer: the host runs the behaviour and
/// deals damage; everyone else shows it and sends player actions (hitting, extinguishing) to the host.
/// </summary>
public abstract class Hazard : NetworkBehaviour
{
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