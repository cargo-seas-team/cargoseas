using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WindForce : MonoBehaviour
{
    public static WindForce Instance;

    [Header("Wind Settings")]
    [SerializeField] private Vector3 windDirection = new Vector3(1f, 0f, 0.4f);
    [SerializeField] private float maxWindSpeed = 12f;

    [Header("Gust")]
    [SerializeField] private float gustFrequency = 1.3f; // how fast gusts oscillate
    [SerializeField] [Range(0f, 1f)] private float gustStrength = 0.25f;  // 0 = no gusts, 1 = doubles speed

    /// The current wind velocity in world space. Read by RainSystem, Floater, BoatControl.
    public Vector3 currentWind { get; private set; } = Vector3.zero;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Update()
    {
        if (WeatherManager.Instance == null) return;

        float intensity = WeatherManager.Instance.intensity;

        // A subtle sine oscillation creates a gust feel
        float gust = 1f + gustStrength * Mathf.Sin(Time.time * gustFrequency);
        Vector3 target = windDirection.normalized * maxWindSpeed * intensity * gust;

        // Smoothly ease toward target so wind doesn't snap
        currentWind = Vector3.Lerp(currentWind, target, Time.deltaTime * 2f);
    }

    /// <summary>
    /// Calculates the wind force to apply to an object based on its mass. Objects with more mass will be more affected by the wind.
    /// </summary>
    /// <param name="mass">The mass of the object.</param>
    /// <param name="massScale">A scaling factor to adjust the influence of mass on the wind force.</param>
    /// <returns>The calculated wind force as a Vector3.</returns>
    public Vector3 GetWindForce(float mass = 1f, float massScale = 0.08f)
    {
        return currentWind * mass * massScale;
    }
}
