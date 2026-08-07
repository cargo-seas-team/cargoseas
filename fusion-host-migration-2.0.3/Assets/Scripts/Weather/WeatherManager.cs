using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public enum WeatherState {
    Calm,
    Rainy,
    Storm,
    Tornado
}

public class WeatherManager : NetworkBehaviour
{
    public static WeatherManager Instance;
    [Networked] public WeatherState currentWeatherState {get; private set;} = WeatherState.Calm;
    [Networked] public float intensity {get; private set;} // 0-1, where 0 is no weather and 1 is max intensity

    private Coroutine weatherTransitionCoroutine;
    private Coroutine lightTransitionCoroutine;
    public Light directionalLight;
    [SerializeField] private Transform playerBoat;      // to spawn strikes nearby

    public event Action<Vector3> OnLightningStrike;
    
    [Header("Lightning")]
    [SerializeField] private float lightningRadius = 80f;  // max distance from boat
    [SerializeField] private float minInterval = 3f;
    [SerializeField] private float maxInterval = 12f;
    private float lightningTimer = 5f;

    [Header("Tornado")]
    [SerializeField] private GameObject tornadoPrefab;
    private TornadoController activeTornado;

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
        if (!HasStateAuthority) return;

        // Quick test: Press keys to change weather
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (currentWeatherState != WeatherState.Rainy) {
                TransitionToWeather(WeatherState.Rainy);
            } else {
                TransitionToWeather(WeatherState.Calm);
            }
        }

        if (Input.GetKeyDown(KeyCode.T))
        {
            if (currentWeatherState != WeatherState.Tornado) {
                TransitionToWeather(WeatherState.Tornado);
            } else {
                TransitionToWeather(WeatherState.Calm);
            }
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            if (currentWeatherState != WeatherState.Storm) {
                TransitionToWeather(WeatherState.Storm);
            } else {
                TransitionToWeather(WeatherState.Calm);
            }
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            TransitionToWeather(WeatherState.Calm);
        }

        UpdateLightning();
    }

    /// <summary>
    /// Transitions the weather to a new state over a specified duration.
    /// </summary>
    /// <param name="newState">The target weather state.</param>
    /// <param name="duration">The duration over which to transition.</param>
    public void TransitionToWeather(WeatherState newState, float duration = 5f) {
        if (!HasStateAuthority) return;

        // Despawn the tornado whenever we leave the Tornado state
        if (currentWeatherState == WeatherState.Tornado && newState != WeatherState.Tornado)
            DespawnTornado();

        if (weatherTransitionCoroutine != null) StopCoroutine(weatherTransitionCoroutine);
        currentWeatherState = newState;

        float targetIntensity = 0f;
        if (newState == WeatherState.Calm) {
            targetIntensity = 0f;
        } else if (newState == WeatherState.Rainy) {
            targetIntensity = 0.5f;
        } else if (newState == WeatherState.Storm) {
            targetIntensity = 0.75f;
        } else if (newState == WeatherState.Tornado) {
            targetIntensity = 1f;
        }
        if (weatherTransitionCoroutine != null) StopCoroutine(weatherTransitionCoroutine);
        weatherTransitionCoroutine = StartCoroutine(LerpIntensity(targetIntensity, duration));

        float targetLightIntensity = (newState == WeatherState.Calm) ? 1f : 0.25f;
        if (lightTransitionCoroutine != null) StopCoroutine(lightTransitionCoroutine);
        lightTransitionCoroutine = StartCoroutine(LerpLightIntensity(targetLightIntensity, duration));

        if (newState == WeatherState.Tornado) SpawnTornado();
    }

    /// <summary>
    /// Updates the lightning timer and triggers lightning strikes when appropriate.
    /// Lightning strikes occur more frequently as intensity increases.
    /// Strikes are spawned at random positions near the player's boat.
    /// </summary> <returns></returns>
    void UpdateLightning()
    {
        if (intensity < 0.51f) return; // no lightning in calm or light rain

        lightningTimer -= Time.deltaTime;
        if (lightningTimer > 0f) return;

        // Pick a random world point near the boat, on the water surface
        Vector2 offset = UnityEngine.Random.insideUnitCircle * lightningRadius;
        Vector3 strikePos = playerBoat.position + new Vector3(offset.x, 0f, offset.y);

        OnLightningStrike?.Invoke(strikePos);

        // More intense storm = more frequent lightning
        lightningTimer = UnityEngine.Random.Range(minInterval, maxInterval) / intensity;
    }

    /// <summary>
    /// Spawns a tornado at a random position near the player's boat.
    /// </summary>
    private void SpawnTornado()
    {
        if (activeTornado != null || tornadoPrefab == null) return; // only one tornado at a time

        Vector2 offset = UnityEngine.Random.insideUnitCircle.normalized * 100f;
        Vector3 spawnPos = playerBoat.position + new Vector3(offset.x, 0f, offset.y);
        var tornadoObj = Runner.Spawn(tornadoPrefab, spawnPos, Quaternion.identity);
        activeTornado = tornadoObj.GetComponent<TornadoController>();
    }

    /// <summary>
    /// Despawns the currently active tornado, if any.
    /// </summary>
    private void DespawnTornado()
    {
        if (activeTornado != null)
        {
            Runner.Despawn(activeTornado.GetComponent<NetworkObject>());
            activeTornado = null;
        }
    }

    /// <summary>
    /// Smoothly interpolates the weather intensity over a specified duration.
    /// </summary>
    /// <param name="newIntensity">The target intensity value.</param>
    /// <param name="duration">The duration over which to interpolate.</param>
    /// <returns>An IEnumerator for coroutine handling.</returns>
    private IEnumerator LerpIntensity(float newIntensity, float duration) {
        float start = intensity;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            intensity = Mathf.Lerp(start, newIntensity, elapsed / duration);
            yield return null;
        }
        intensity = newIntensity;
    }

    /// <summary>
    /// Smoothly interpolates the directional light's intensity over a specified duration.
    /// </summary>
    /// <param name="newIntensity">The target intensity value.</param>
    /// <param name="duration">The duration over which to interpolate.</param>
    /// <returns>An IEnumerator for coroutine handling.</returns>
    private IEnumerator LerpLightIntensity(float newIntensity, float duration) {
        float start = directionalLight.intensity;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            directionalLight.intensity = Mathf.Lerp(start, newIntensity, elapsed / duration);
            yield return null;
        }
        directionalLight.intensity = newIntensity;
    }
}
