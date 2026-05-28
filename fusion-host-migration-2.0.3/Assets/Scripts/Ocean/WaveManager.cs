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

    // Secondary wave — adds subtle variation
    [Range(0f, 5f)]
    public float secondaryAmplitude = 0.3f;
    [Range(1f, 50f)]
    public float secondaryWavelength = 7.0f;
    [Range(0f, 5f)]
    public float secondarySpeed = 0.8f;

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
        float primaryWave = primaryAmplitude * Mathf.Sin((x / primaryWavelength) + (timeElapsed * primarySpeed));
        float secondaryWave = secondaryAmplitude * Mathf.Sin((x / secondaryWavelength) + (timeElapsed * secondarySpeed));
        float zComponent = 0.15f * Mathf.Sin((z / primaryWavelength) + (timeElapsed * primarySpeed * 0.9f));
        return primaryWave + secondaryWave + zComponent;
    }
}
