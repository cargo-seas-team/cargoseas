using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Storm Event", menuName = "Ocean Events/Storm Event")]
public class StormEvent : OceanEvent
{
    [Tooltip("Use Rainy for a light storm, Storm for a heavy one.")]
    public WeatherState weatherState = WeatherState.Storm;
    public float duration = 60f;         // how long the storm lasts
    public float transitionTime = 6f;

    public override void TriggerEvent(MonoBehaviour host, Transform playerBoat)
    {
        host.StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        WeatherManager.Instance.TransitionToWeather(weatherState, transitionTime);
        yield return new WaitForSeconds(duration);
        WeatherManager.Instance.TransitionToWeather(WeatherState.Calm, transitionTime * 2f);
    }
}
