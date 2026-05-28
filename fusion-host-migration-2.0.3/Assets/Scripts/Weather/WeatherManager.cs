using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum WeatherState {
    Calm,
    Storm,
    Tornado
}

public class WeatherManager : MonoBehaviour
{
    public static WeatherManager Instance;
    public WeatherState currentWeatherState {get; private set;}
    [Range(0f, 1f)]
    public float intensity; // 0-1, where 0 is no weather and 1 is max intensity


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

    public void TransitionToWeather(WeatherState newState, float newIntensity) {
        currentWeatherState = newState;
        intensity = newIntensity;
    }

}
