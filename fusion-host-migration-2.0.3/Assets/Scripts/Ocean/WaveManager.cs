using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WaveManager : MonoBehaviour
{
    public static WaveManager Instance;

    // Primary wave
    [Range(0f, 5f)]
    public float primaryAmplitude = 1.0f;
    [Range(1f, 50f)]
    public float primaryWavelength = 20.0f;
    [Range(0f, 5f)]
    public float primarySpeed = 1.2f;

    [Range(0f, 360f)]
    public float primaryDirection = 0f;

    // Secondary wave — adds subtle variation
    [Range(0f, 5f)]
    public float secondaryAmplitude = 0.3f;
    [Range(1f, 50f)]
    public float secondaryWavelength = 7.0f;
    [Range(0f, 5f)]
    public float secondarySpeed = 0.8f;
    [Range(0f, 360f)]
    public float secondaryDirection = 60f;

    // Tertiary wave — cross-swell
    [Range(0f, 5f)]
    public float tertiaryAmplitude = 0.15f;
    [Range(1f, 50f)]
    public float tertiaryWavelength = 12.0f;
    [Range(0f, 5f)]
    public float tertiarySpeed = 0.6f;
    [Range(0f, 360f)]
    public float tertiaryDirection = 130f;

    private float timeElapsed = 0f;

    [Range(0f, 5f)]
    public float calmAmplitude = 0.5f;
    [Range(0f, 5f)]
    public float stormAmplitude = 2.0f;
    [Range(0f, 5f)]
    public float transitionSpeed = 1.0f;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(this);
        }
    }

    void Update()
    {
        timeElapsed += Time.deltaTime;

        float targetAmplitude = Mathf.Lerp(calmAmplitude, stormAmplitude, WeatherManager.Instance.intensity);
        primaryAmplitude = Mathf.Lerp(primaryAmplitude, targetAmplitude, Time.deltaTime * transitionSpeed);
    }

    /// <summary>
    /// Calculates the wave height at a given (x, z) position by combining primary and secondary sine waves, along with a z-component for added variation.
    /// </summary>
    /// <param name="x">The x-coordinate in world space.</param>
    /// <param name="z">The z-coordinate in world space.</param>
    /// <returns>The calculated wave height at the given position.</returns>
    public float GetWaveHeight(float x, float z)
    {
        float primaryRad = primaryDirection * Mathf.Deg2Rad;
        float primaryDot = x * Mathf.Cos(primaryRad) + z * Mathf.Sin(primaryRad);
        float primaryWave = primaryAmplitude * Mathf.Sin((primaryDot / primaryWavelength) + (timeElapsed * primarySpeed));

        float secondaryRad = secondaryDirection * Mathf.Deg2Rad;
        float secondaryDot = x * Mathf.Cos(secondaryRad) + z * Mathf.Sin(secondaryRad);
        float secondaryWave = secondaryAmplitude * Mathf.Sin((secondaryDot / secondaryWavelength) + (timeElapsed * secondarySpeed));

        float tertiaryRad = tertiaryDirection * Mathf.Deg2Rad;
        float tertiaryDot = x * Mathf.Cos(tertiaryRad) + z * Mathf.Sin(tertiaryRad);
        float tertiaryWave = tertiaryAmplitude * Mathf.Sin((tertiaryDot / tertiaryWavelength) + (timeElapsed * tertiarySpeed));

        return primaryWave + secondaryWave + tertiaryWave;
    }
}
