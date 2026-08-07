using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class WaveManager : NetworkBehaviour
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

    private float rogueWaveBoost = 0f;
    private Coroutine rogueWaveCoroutine;

    [Networked] private float networkedTime { get; set; }
    private float primaryCos, primarySin;
    private float secondaryCos, secondarySin;
    private float tertiaryCos, tertiarySin;

    [Range(0f, 5f)]
    public float calmAmplitude = 0.5f;
    [Range(0f, 5f)]
    public float stormAmplitude = 2.0f;
    [Range(0f, 5f)]
    public float transitionSpeed = 1.0f;

    public override void Spawned()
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

    public override void FixedUpdateNetwork()
    {
        if (HasStateAuthority)
        {
            networkedTime += Runner.DeltaTime;
        }

        if (WeatherManager.Instance == null) return;
        float targetAmplitude = Mathf.Lerp(calmAmplitude, stormAmplitude, WeatherManager.Instance.intensity);
        primaryAmplitude = Mathf.Lerp(primaryAmplitude, targetAmplitude, Time.deltaTime * transitionSpeed);

        // Direction angles rarely change — caching cos/sin here means GetWaveHeight
        // no longer recomputes them on every single vertex call
        float pRad = primaryDirection * Mathf.Deg2Rad;
        primaryCos = Mathf.Cos(pRad); 
        primarySin = Mathf.Sin(pRad);

        float sRad = secondaryDirection * Mathf.Deg2Rad;
        secondaryCos = Mathf.Cos(sRad); 
        secondarySin = Mathf.Sin(sRad);

        float tRad = tertiaryDirection * Mathf.Deg2Rad;
        tertiaryCos = Mathf.Cos(tRad); 
        tertiarySin = Mathf.Sin(tRad);

        Shader.SetGlobalFloat("_WaveTime", networkedTime);
        Shader.SetGlobalFloat("_PrimaryAmp", primaryAmplitude);
        Shader.SetGlobalFloat("_PrimaryWavelength", primaryWavelength);
        Shader.SetGlobalFloat("_PrimarySpeed", primarySpeed);
        Shader.SetGlobalFloat("_PrimaryCos", primaryCos);
        Shader.SetGlobalFloat("_PrimarySin", primarySin);

        Shader.SetGlobalFloat("_SecondaryAmp", secondaryAmplitude);
        Shader.SetGlobalFloat("_SecondaryWavelength", secondaryWavelength);
        Shader.SetGlobalFloat("_SecondarySpeed", secondarySpeed);
        Shader.SetGlobalFloat("_SecondaryCos", secondaryCos);
        Shader.SetGlobalFloat("_SecondarySin", secondarySin);

        Shader.SetGlobalFloat("_TertiaryAmp", tertiaryAmplitude);
        Shader.SetGlobalFloat("_TertiaryWavelength", tertiaryWavelength);
        Shader.SetGlobalFloat("_TertiarySpeed", tertiarySpeed);
        Shader.SetGlobalFloat("_TertiaryCos", tertiaryCos);
        Shader.SetGlobalFloat("_TertiarySin", tertiarySin);

        Shader.SetGlobalFloat("_RogueWaveBoost", rogueWaveBoost);
    }

    /// <summary>
    /// Calculates the wave height at a given (x, z) position by combining primary and secondary sine waves, along with a z-component for added variation.
    /// </summary>
    /// <param name="x">The x-coordinate in world space.</param>
    /// <param name="z">The z-coordinate in world space.</param>
    /// <returns>The calculated wave height at the given position.</returns>
    public float GetWaveHeight(float x, float z)
    {
        float primaryDot = x * primaryCos + z * primarySin;
        float primaryWave = (primaryAmplitude + rogueWaveBoost) * Mathf.Sin((primaryDot / primaryWavelength) + (networkedTime * primarySpeed));

        float secondaryDot = x * secondaryCos + z * secondarySin;
        float secondaryWave = secondaryAmplitude * Mathf.Sin((secondaryDot / secondaryWavelength) + (networkedTime * secondarySpeed));

        float tertiaryDot = x * tertiaryCos + z * tertiarySin;
        float tertiaryWave = tertiaryAmplitude * Mathf.Sin((tertiaryDot / tertiaryWavelength) + (networkedTime * tertiarySpeed));

        //print($"WaveManager.GetWaveHeight: primaryWave={primaryWave}, secondaryWave={secondaryWave}, tertiaryWave={tertiaryWave}, rogueWaveBoost={rogueWaveBoost}");
        return primaryWave + secondaryWave + tertiaryWave;
    }

    public void TriggerRogueWave(float boost = 4f, float buildTime = 4f, float holdTime = 6f, float fadeTime = 10f)
    {
        if (rogueWaveCoroutine != null) StopCoroutine(rogueWaveCoroutine);
        rogueWaveCoroutine = StartCoroutine(RogueWaveCoroutine(boost, buildTime, holdTime, fadeTime));
    }

    public IEnumerator RogueWaveCoroutine(float boost, float buildTime, float holdTime, float fadeTime)
    {
        // Build — wave slowly rises
        float elapsed = 0f;
        while (elapsed < buildTime)
        {
            elapsed += Time.deltaTime;
            rogueWaveBoost = Mathf.Lerp(0f, boost, elapsed / buildTime);
            yield return null;
        }

        // Hold — peak of the rogue wave
        rogueWaveBoost = boost;
        yield return new WaitForSeconds(holdTime);

        // Fade — ocean settles back to normal
        elapsed = 0f;
        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            rogueWaveBoost = Mathf.Lerp(boost, 0f, elapsed / fadeTime);
            yield return null;
        }
        rogueWaveBoost = 0f;
    }
}
