using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A short thing that can happen while sailing (rogue wave, squall...). HazardDirector picks
/// these on the host, weighted, and only from events allowed at the contract's danger level.
///
/// Run() is a coroutine on the HOST only. Change the world through systems that already sync
/// themselves (WaveManager, WeatherManager, a Hazard's RPCs), not by touching objects directly.
/// It's stopped automatically when the voyage ends.
/// </summary>
public abstract class OceanEvent : ScriptableObject
{
    public string eventName;
    
    [Range(0f, 1f)]
    [Tooltip("Only fires when voyages danger level is at or above this value")]
    public float minDangerLevel = 0f;

    [Tooltip("Relative chance of being picked, Higher = more common")]
    public float weight = 1f;

    /// <summary>
    /// Runs the event on the given boat. This is a coroutine that can yield to wait for time to pass or for other events to complete.
    /// </summary>
    /// <param name="boat"> The boat that the event is running on</param>
    /// <returns> An IEnumerator that can be yielded to wait for the event to complete</returns>
    public abstract IEnumerator Run(Boat boat);
}
