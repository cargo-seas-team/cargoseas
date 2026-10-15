using UnityEngine;

/// <summary>
/// Base class for anything the HazardDirector can roll for a voyage.
/// Begin is called when Sailing starts, End when the voyage stops (arrived, failed or reset).
/// </summary>
public abstract class Hazard : MonoBehaviour
{
    public abstract string DisplayName { get; }
    public abstract void Begin(Boat boat);
    public abstract void End();
}