using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class OceanEvent : ScriptableObject
{
    public string eventName;
    
    [Range(0f, 1f)]
    [Tooltip("Only fires when voyages danger level is at or above this value")]
    public float minDangerLevel = 0f;

    [Tooltip("Relative chance of being picked, Higher = more common")]
    public float weight = 1f;

    // Called by EventManager when this event is selected
    // host is the EventManager MonoBehaviour, use this to start coroutines.
    public abstract void TriggerEvent(MonoBehaviour host, Transform playerBoat);
}
