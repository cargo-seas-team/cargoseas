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
    }

    public void TransitionToWeather(WeatherState newState, float duration = 5f) {
        if (weatherTransitionCoroutine != null) StopCoroutine(weatherTransitionCoroutine);
        currentWeatherState = newState;
        float target = (newState == WeatherState.Calm) ? 0f : 1f;
        weatherTransitionCoroutine = StartCoroutine(LerpIntensity(target, duration));
    }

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

}
