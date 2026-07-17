using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WeatherPhysicsProfile", menuName = "ScriptableObjects/Weather/WeatherPhysicsProfile")]
public class WeatherPhysicsProfile : ScriptableObject
{
    [Range(0f, 1f)]
    [Tooltip("How strongly wind affects this object. 1 = fully pushed, 0 = immune.")]
    public float windSusceptibility = 0.5f;

    [Range(0f, 1f)]
    [Tooltip("How strongly the tornado vortex affects this object. 1 = fully pulled, 0 = immune.")]
    public float tornadoSusceptibility = 0.5f;
}
