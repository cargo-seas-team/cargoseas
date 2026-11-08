using System.Collections;
using UnityEngine;

/// <summary>
/// A passing squall: the weather turns, holds for a while, then clears.
/// </summary>
[CreateAssetMenu(fileName = "New Storm Event", menuName = "Ocean Events/Storm Event")]
public class StormEvent : OceanEvent
{
    [Tooltip("Use Rainy for a light storm, Storm for a heavy one.")]
    public WeatherState weatherState = WeatherState.Storm;
    [Tooltip("How long the storm lasts.")]
    public float duration = 60f;
    public float transitionTime = 6f;

    public override IEnumerator Run(Boat boat)
    {
        WeatherManager w = WeatherManager.I;
        if (w == null || w.State != WeatherState.Calm) yield break; // don't fight a hazard's weather

        w.TransitionToWeather(weatherState, transitionTime);
        yield return new WaitForSeconds(duration);

        if (WeatherManager.I != null && WeatherManager.I.State == weatherState)
            WeatherManager.I.TransitionToWeather(WeatherState.Calm, transitionTime * 2f);
    }
}