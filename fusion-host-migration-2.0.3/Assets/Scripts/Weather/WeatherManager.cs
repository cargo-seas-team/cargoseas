using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum WeatherState {
    Calm,
    Storm,
    Rainy,
    Tornado
}

public class WeatherManager : MonoBehaviour
{
    public static WeatherManager Instance;
    public WeatherState currentWeatherState {get; private set;} = WeatherState.Calm;
    [Range(0f, 1f)]
    public float intensity; // 0-1, where 0 is no weather and 1 is max intensity

    private Coroutine weatherTransitionCoroutine;
    private Coroutine lightTransitionCoroutine;
    public Light directionalLight;

    public event Action<Vector3> OnLightningStrike;
    [SerializeField] private Transform playerBoat;      // to spawn strikes nearby
    [SerializeField] private float lightningRadius = 80f;  // max distance from boat
    [SerializeField] private float minInterval = 3f;
    [SerializeField] private float maxInterval = 12f;
    private float lightningTimer = 5f;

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
        // Quick test: Press keys to change weather
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (currentWeatherState != WeatherState.Rainy) {
                TransitionToWeather(WeatherState.Rainy);
            } else {
                TransitionToWeather(WeatherState.Calm);
            }
        }

        UpdateLightning();
    }

    /// <summary>
    /// Transitions the weather to a new state over a specified duration.
    /// </summary>
    /// <param name="newState">The target weather state.</param>
    /// <param name="duration">The duration over which to transition.</param>
    public void TransitionToWeather(WeatherState newState, float duration = 5f) {
        if (weatherTransitionCoroutine != null) StopCoroutine(weatherTransitionCoroutine);
        currentWeatherState = newState;

        float targetIntensity = (newState == WeatherState.Calm) ? 0f : 1f;
        if (weatherTransitionCoroutine != null) StopCoroutine(weatherTransitionCoroutine);
        weatherTransitionCoroutine = StartCoroutine(LerpIntensity(targetIntensity, duration));

        float targetLightIntensity = (newState == WeatherState.Calm) ? 1f : 0.25f;
        if (lightTransitionCoroutine != null) StopCoroutine(lightTransitionCoroutine);
        lightTransitionCoroutine = StartCoroutine(LerpLightIntensity(targetLightIntensity, duration));
    }

    /// <summary>
    /// Updates the lightning timer and triggers lightning strikes when appropriate.
    /// Lightning strikes occur more frequently as intensity increases.
    /// Strikes are spawned at random positions near the player's boat.
    /// </summary> <returns></returns>
    void UpdateLightning()
    {
        if (intensity < 0.1f) return; // no lightning in calm weather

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
