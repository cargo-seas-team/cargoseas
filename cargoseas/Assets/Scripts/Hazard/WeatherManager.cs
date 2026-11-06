using System;
using UnityEngine;
using Unity.Netcode;

public enum WeatherState { Calm, Rainy, Storm, Tornado }

/// <summary>
/// Represents a transition to a new weather state, with a start time and duration.
/// </summary>
public struct WeatherTransition : INetworkSerializable, IEquatable<WeatherTransition>
{
    public WeatherState state;
    public float from, to;
    public double startTime;
    public float duration;

    public static WeatherTransition Calm => new WeatherTransition { state = WeatherState.Calm };

    /// <summary>
    /// Returns the intensity of the weather at a given time, based on the transition's start time and duration.
    /// </summary>
    /// <param name="now"> The current time to evaluate the intensity at.</param>
    /// <returns> The intensity of the weather at the given time, clamped between 0 and 1.</returns>
    public float IntensityAt(double now) =>
        duration <= 0f ? to : Mathf.Lerp(from, to, (float)((now - startTime) / duration)); // Lerp clamps

    public bool Equals(WeatherTransition o) => state == o.state && from == o.from && to == o.to
        && startTime == o.startTime && duration == o.duration;
    public override bool Equals(object obj) => obj is WeatherTransition o && Equals(o);
    public override int GetHashCode() => HashCode.Combine(state, from, to, startTime, duration);

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref state);
        s.SerializeValue(ref from);
        s.SerializeValue(ref to);
        s.SerializeValue(ref startTime);
        s.SerializeValue(ref duration);
    }
}

/// <summary>
/// Owns the weather state and its 0-1 intensity.
///
/// Networking: the host changes the weather with TransitionToWeather(); that sends one value
/// (the transition), and every machine computes Intensity from it each frame. Everything
/// visual (sun dimming, rain, sky lightning, thunder) runs locally on each machine from Intensity.
/// Background lightning: the host picks where, and a ClientRpc tells everyone.
/// </summary>
public class WeatherManager : NetworkBehaviour
{
    public static WeatherManager I { get; private set; }

    [Header("Intensity per state (0-1)")]
    [SerializeField] private float rainyIntensity = 0.5f;
    [SerializeField] private float stormIntensity = 0.75f;
    [SerializeField] private float tornadoIntensity = 1f;

    [Header("Sun")]
    [Tooltip("Empty = the scene's directional light.")]
    [SerializeField] private Light sun;
    [Tooltip("Sun intensity once it's raining or worse. The calm value is whatever the light is set to in the scene.")]
    [SerializeField] private float stormSunIntensity = 0.25f;
    [Tooltip("Intensity at which the sky is fully darkened.")]
    [SerializeField] private float fullyDarkAt = 0.5f;

    [Header("Background lightning (cosmetic, host picks where)")]
    [Tooltip("Lightning only happens at or above this intensity.")]
    [SerializeField] private float lightningMinIntensity = 0.51f;
    [SerializeField] private float lightningRadius = 80f;
    [Tooltip("Keeps background strikes off the boat so they aren't mistaken for the deck hazard.")]
    [SerializeField] private float lightningMinDistance = 30f;
    [SerializeField] private float minInterval = 3f;
    [SerializeField] private float maxInterval = 12f;
    [Tooltip("Empty = found automatically.")]
    [SerializeField] private Boat boat;

    private readonly NetworkVariable<WeatherTransition> weather =
        new NetworkVariable<WeatherTransition>(WeatherTransition.Calm);

    private float calmSunIntensity = 1f;
    private float lightningTimer = 5f; // host only

    public WeatherState State => weather.Value.state;

    /// <summary> 0 = calm, 1 = max. Same on every machine. </summary>
    public float Intensity { get; private set; }

    /// <summary> Extra sun intensity added on top of the weather's, animated by LightningSystem. </summary>
    public float LightFlash { get; set; }

    /// <summary> Fired on every machine for each lightning strike (background or deck hazard). World position. </summary>
    public event Action<Vector3> OnLightningStrike;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Debug.LogWarning("Duplicate WeatherManager destroyed.");
            Destroy(gameObject);
            return;
        }
        I = this;

        if (sun == null) sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in FindObjectsOfType<Light>())
            { 
                if (l.type == LightType.Directional) 
                {
                    sun = l; 
                    break; 
                }
            }
        }
        if (sun != null) calmSunIntensity = sun.intensity;
    }

    public override void OnDestroy()
    {
        if (I == this) I = null;
        base.OnDestroy();
    }

    /// <summary>
    /// Returns the current time in seconds, using the server time if available, or falling back to the local time.
    /// </summary>
    /// <returns> The current time in seconds.</returns>
    private static double Now()
    {
        NetworkManager nm = NetworkManager.Singleton;
        return nm != null && nm.IsListening ? nm.ServerTime.Time : Time.timeAsDouble;
    }

    // Update is called once per frame
    private void Update()
    {
        Intensity = weather.Value.IntensityAt(Now());

        if(sun != null)
        {
            float dark = fullyDarkAt > 0f ? Mathf.Clamp01(Intensity / fullyDarkAt) : 1f;
            sun.intensity = Mathf.Lerp(calmSunIntensity, stormSunIntensity, dark) + LightFlash;
        }

        if(IsServer && IsSpawned) UpdateBackgroundLightning(Time.deltaTime);
    }

    /// <summary>
    /// Transitions the weather to a new state over a specified duration. 
    /// This method is called on the server and updates the weather state for all clients.
    /// </summary>
    /// <param name="newState"> The new weather state to transition to.</param>
    /// <param name="duration"> The duration of the transition in seconds. Default is 5 seconds.</param>
    public void TransitionToWeather(WeatherState newState, float duration = 5f)
    {
        if (!IsServer || !IsSpawned) return;

        float target = TargetIntensity(newState);
        if (newState == State && Mathf.Approximately(target, weather.Value.to)) return; // already transitioning to this state

        if (State == WeatherState.Tornado && newState != WeatherState.Tornado)
        {
            // TODO: Despawn tornado here
        }

        weather.Value = new WeatherTransition
        {
            state = newState,
            from = Intensity,
            to = target,
            startTime = Now(),
            duration = Mathf.Max(0f, duration)
        };

        if (WaveManager.I != null) WaveManager.I.SetStormBlend(target);

        if (newState == WeatherState.Tornado)
        {
            //TODO: Spawn tornado here
        }

        Debug.Log($"Weather -> {newState} over {duration:0.#}s");
    }

    /// <summary>
    /// Returns the target intensity for a given weather state.
    /// </summary>
    /// <param name="state"> The weather state for which to determine the target intensity.</param>
    /// <returns> The target intensity corresponding to the specified weather state.</returns>
    private float TargetIntensity(WeatherState state)
    {
        float intensity = 0f;
        switch (state)
        {
            case WeatherState.Calm: intensity = 0f; break;
            case WeatherState.Rainy: intensity = rainyIntensity; break;
            case WeatherState.Storm: intensity = stormIntensity; break;
            case WeatherState.Tornado: intensity = tornadoIntensity; break;
            default: Debug.LogWarning($"WeatherManager.TargetIntensity: unknown state {state}"); break;
        }
        return intensity;
    }

    /// <summary>
    /// Updates the background lightning strikes based on the current weather intensity and time delta.
    /// </summary>
    /// <param name="dt"> The time delta since the last update.</param>
    private void UpdateBackgroundLightning(float dt)
    {
        if (Intensity < lightningMinIntensity) return;

        // lightningTimer counts down to the next strike. When it hits 0, we pick a new random interval based on Intensity.
        lightningTimer -= dt;
        if(lightningTimer > 0f) return;
        lightningTimer = UnityEngine.Random.Range(minInterval, maxInterval) / Mathf.Max(0.1f, Intensity); // more intense weather = more frequent strikes

        if(boat == null) boat = FindObjectOfType<Boat>();
        Vector3 centre = boat != null ? boat.transform.position : Vector3.zero;

        Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
        float dist = UnityEngine.Random.Range(lightningMinDistance, Mathf.Max(lightningMinDistance, lightningRadius));
        Vector3 pos = new Vector3(centre.x + dir.x * dist, 0f, centre.z + dir.y * dist);

        StrikeClientRpc(pos);
    }

    /// <summary>
    /// Plays a lightning strike at the given world position, invoking the OnLightningStrike event.
    /// </summary>
    /// <param name="worldPos"> The world position where the lightning strike occurs.</param>
    public void PlayStrikeLocal(Vector3 worldPos) => OnLightningStrike?.Invoke(worldPos);

    /// <summary>
    /// ClientRpc called by the host to tell everyone to play a lightning strike at the given world position.
    /// </summary>
    /// <param name="worldPos"> The world position where the lightning strike occurs.</param>
    [ClientRpc]
    private void StrikeClientRpc(Vector3 worldPos) => PlayStrikeLocal(worldPos);

    [ContextMenu("Test/Calm")] private void TestCalm() => TransitionToWeather(WeatherState.Calm);
    [ContextMenu("Test/Rainy")] private void TestRainy() => TransitionToWeather(WeatherState.Rainy);
    [ContextMenu("Test/Storm")] private void TestStorm() => TransitionToWeather(WeatherState.Storm);
    [ContextMenu("Test/Tornado")] private void TestTornado() => TransitionToWeather(WeatherState.Tornado);
}
