using System;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Represents a rogue wave in the game, with properties for position, radius, height, and duration.
/// </summary>
public struct RogueWave: INetworkSerializable, IEquatable<RogueWave>
{
    public double startTime;
    public float boost, build, hold, fade;

    public static RogueWave None => new RogueWave { startTime = -1 };

    /// <summary>
    /// Calculates the boost value of the rogue wave at a given time t.
    /// </summary>
    /// <param name="t"> The time at which to calculate the boost value.</param>
    /// <returns> The boost value of the rogue wave at time t.</returns>
    public float BoostAt(double t)
    {
        if (startTime < 0) return 0f;
        float e = (float)(t - startTime); // elapsed time since start
        if(e <= 0f) return 0f;
        if(e < build) return Mathf.Lerp(0f, boost, e / build); // linear interpolation from 0 to boost during the build phase
        e -= build;
        if(e < hold) return boost; // hold phase, return constant boost
        e -= hold;
        if(e < fade) return Mathf.Lerp(boost, 0f, e / fade); // linear interpolation from boost to 0 during the fade phase
        return 0f;
    }

    public bool Equals(RogueWave other)
    {
        return startTime.Equals(other.startTime) &&
               boost.Equals(other.boost) &&
               build.Equals(other.build) &&
               hold.Equals(other.hold) &&
               fade.Equals(other.fade);
    }

    public override bool Equals(object obj)
    {
        return obj is RogueWave other && Equals(other);
    }

    public override int GetHashCode() => HashCode.Combine(startTime, boost, build, hold, fade);

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref startTime);
        serializer.SerializeValue(ref boost);
        serializer.SerializeValue(ref build);
        serializer.SerializeValue(ref hold);
        serializer.SerializeValue(ref fade);
    }
}
/// <summary>
/// Owns the wave settings and feeds them to OceanWave.shader once per frame.
///
/// Networking: nothing per-frame is sent. Every machine uses NGO's shared server clock as the
/// wave time, so the same (x, z, time) gives the same height everywhere. Only the rare changes
/// are networked: the storm blend (0 = calm, 1 = storm) and rogue waves, both set by the host.
/// </summary>
[DefaultExecutionOrder(-200)]
public class WaveManager : NetworkBehaviour
{
    public static WaveManager I { get; private set; }

    [Header("Primary wave (height comes from Calm/Storm Amplitude below)")]
    [Range(1f, 50f)] public float primaryWavelength = 20.0f;
    [Range(0f, 5f)] public float primarySpeed = 1.2f;
    [Range(0f, 360f)] public float primaryDirection = 0f;

    [Header("Secondary wave: subtle variation")]
    [Range(0f, 5f)] public float secondaryAmplitude = 0.3f;
    [Range(1f, 50f)] public float secondaryWavelength = 7.0f;
    [Range(0f, 5f)] public float secondarySpeed = 0.8f;
    [Range(0f, 360f)] public float secondaryDirection = 60f;

    [Header("Tertiary wave: cross-swell")]
    [Range(0f, 5f)] public float tertiaryAmplitude = 0.15f;
    [Range(1f, 50f)] public float tertiaryWavelength = 12.0f;
    [Range(0f, 5f)] public float tertiarySpeed = 0.6f;
    [Range(0f, 360f)] public float tertiaryDirection = 130f;

    [Header("Weather")]
    [Range(0f, 5f)] public float calmAmplitude = 0.5f;
    [Range(0f, 5f)] public float stormAmplitude = 2.0f;
    [Tooltip("How quickly the primary amplitude follows a storm change. Higher = faster.")]
    [Range(0f, 5f)] public float transitionSpeed = 1.0f;

    private readonly NetworkVariable<float> stormBlend = new NetworkVariable<float>(0f);
    private readonly NetworkVariable<RogueWave> rogue = new NetworkVariable<RogueWave>(RogueWave.None);

    private float primaryAmplitude; // smoothed locally toward the calm/storm target
    private float rogueBoost;
    private float time;
    private float primaryCos, primarySin, secondaryCos, secondarySin, tertiaryCos, tertiarySin;

    /// <summary> Current wave time (shared server clock in a session, local time otherwise). </summary>
    public float WaveTime => time;

    /// <summary> 0 = calm, 1 = full storm. </summary>
    public float StormBlend => stormBlend.Value;

    private static readonly int
        IdTime = Shader.PropertyToID("_WaveTime"),
        IdRogue = Shader.PropertyToID("_RogueWaveBoost"),
        IdPAmp = Shader.PropertyToID("_PrimaryAmp"), IdPLen = Shader.PropertyToID("_PrimaryWavelength"),
        IdPSpd = Shader.PropertyToID("_PrimarySpeed"), IdPCos = Shader.PropertyToID("_PrimaryCos"), IdPSin = Shader.PropertyToID("_PrimarySin"),
        IdSAmp = Shader.PropertyToID("_SecondaryAmp"), IdSLen = Shader.PropertyToID("_SecondaryWavelength"),
        IdSSpd = Shader.PropertyToID("_SecondarySpeed"), IdSCos = Shader.PropertyToID("_SecondaryCos"), IdSSin = Shader.PropertyToID("_SecondarySin"),
        IdTAmp = Shader.PropertyToID("_TertiaryAmp"), IdTLen = Shader.PropertyToID("_TertiaryWavelength"),
        IdTSpd = Shader.PropertyToID("_TertiarySpeed"), IdTCos = Shader.PropertyToID("_TertiaryCos"), IdTSin = Shader.PropertyToID("_TertiarySin");

    private void Awake()
    {
        if (I != null && I != this) {
            Debug.LogError("Multiple WaveManager instances detected. Destroying the new one.");
            Destroy(gameObject);
            return;
        }
        else I = this;
        primaryAmplitude = calmAmplitude;
        Tick(0f);
    }

    public override void OnDestroy()
    {
        if (I == this) I = null;
        base.OnDestroy();
    }

    // Update is called once per frame
    private void Update() => Tick(Time.deltaTime);

    /// <summary>
    /// Updates the wave parameters and feeds them to the shader. This method is called once per frame.
    /// </summary>
    /// <param name="dt">The delta time since the last frame.</param>
    private void Tick(float dt)
    {
        NetworkManager nm = NetworkManager.Singleton;
        double now = nm != null && nm.IsListening ? nm.ServerTime.Time : Time.timeAsDouble;
        time = (float)now;

        float target = Mathf.Lerp(calmAmplitude, stormAmplitude, stormBlend.Value);
        primaryAmplitude = Mathf.Lerp(primaryAmplitude, target, 1f - Mathf.Exp(-transitionSpeed * dt));
        rogueBoost = rogue.Value.BoostAt(now);

        Dir(primaryDirection, out primaryCos, out primarySin);
        Dir(secondaryDirection, out secondaryCos, out secondarySin);
        Dir(tertiaryDirection, out tertiaryCos, out tertiarySin);

        Shader.SetGlobalFloat(IdTime, time);
        Shader.SetGlobalFloat(IdRogue, rogueBoost);

        Shader.SetGlobalFloat(IdPAmp, primaryAmplitude);
        Shader.SetGlobalFloat(IdPLen, primaryWavelength);
        Shader.SetGlobalFloat(IdPSpd, primarySpeed);
        Shader.SetGlobalFloat(IdPCos, primaryCos);
        Shader.SetGlobalFloat(IdPSin, primarySin);

        Shader.SetGlobalFloat(IdSAmp, secondaryAmplitude);
        Shader.SetGlobalFloat(IdSLen, secondaryWavelength);
        Shader.SetGlobalFloat(IdSSpd, secondarySpeed);
        Shader.SetGlobalFloat(IdSCos, secondaryCos);
        Shader.SetGlobalFloat(IdSSin, secondarySin);

        Shader.SetGlobalFloat(IdTAmp, tertiaryAmplitude);
        Shader.SetGlobalFloat(IdTLen, tertiaryWavelength);
        Shader.SetGlobalFloat(IdTSpd, tertiarySpeed);
        Shader.SetGlobalFloat(IdTCos, tertiaryCos);
        Shader.SetGlobalFloat(IdTSin, tertiarySin);
    }

    /// <summary>
    /// Calculates the cosine and sine of a given angle in degrees.
    /// static helper function to avoid repeated calculations of cosine and sine for wave directions.
    /// </summary>
    /// <param name="degrees"> The angle in degrees for which to calculate the cosine and sine.</param>
    /// <param name="cos"> The output parameter that will hold the calculated cosine value.</param>
    /// <param name="sin"> The output parameter that will hold the calculated sine value.</param>
    private static void Dir(float degrees, out float cos, out float sin)
    {
        float rad = degrees * Mathf.Deg2Rad;
        cos = Mathf.Cos(rad);
        sin = Mathf.Sin(rad);
    }

    /// <summary>
    /// Calculates the wave height at a given (x, z) position based on the primary, secondary, and tertiary wave components, 
    /// as well as any rogue wave boost.
    /// </summary>
    /// <param name="x"> The x-coordinate of the position for which to calculate the wave height.</param>
    /// <param name="z"> The z-coordinate of the position for which to calculate the wave height.</param>
    /// <returns> The calculated wave height at the given (x, z) position.</returns>
    public float GetWaveHeight(float x, float z)
    {
        float p = (primaryAmplitude + rogueBoost) * Mathf.Sin((x * primaryCos + z * primarySin) / primaryWavelength + time * primarySpeed);
        float s = secondaryAmplitude * Mathf.Sin((x * secondaryCos + z * secondarySin) / secondaryWavelength + time * secondarySpeed);
        float t = tertiaryAmplitude * Mathf.Sin((x * tertiaryCos + z * tertiarySin) / tertiaryWavelength + time * tertiarySpeed);
        return p + s + t;
    }

    /// <summary>
    /// Samples the wave height at a given world position. If the WaveManager instance is not available, it returns 0.
    /// </summary>
    /// <param name="worldPos"> The world position at which to sample the wave height.</param>
    /// <returns> The sampled wave height at the given world position, or 0 if the WaveManager instance is not available.</returns>
    public static float SampleHeight(Vector3 worldPos) => I != null ? I.GetWaveHeight(worldPos.x, worldPos.z) : 0f;

    /// <summary>
    /// Sets the storm blend value, which controls the transition between calm and stormy conditions. 
    /// This method can only be called on the server.
    /// </summary>
    /// <param name="blend"> The storm blend value, where 0 represents calm conditions and 1 represents full storm conditions.</param>
    public void SetStormBlend(float blend)
    {
        if (!IsServer) return;
        stormBlend.Value = Mathf.Clamp01(blend);
    }

    /// <summary>
    /// Triggers a rogue wave with specified parameters. This method can only be called on the server.
    /// </summary>
    /// <param name="boost"> The maximum height of the rogue wave.</param>
    /// <param name="build"> The time it takes for the rogue wave to build up to its maximum height.</param>
    /// <param name="hold"> The duration for which the rogue wave maintains its maximum height.</param>
    /// <param name="fade"> The time it takes for the rogue wave to fade back to normal height.</param>
    public void TriggerRogueWave(float boost = 4f, float build = 4f, float hold = 6f, float fade = 10f)
    {
        if (!IsServer) return;
        rogue.Value = new RogueWave
        {
            startTime = NetworkManager.ServerTime.Time,
            boost = boost,
            build = Mathf.Max(0.01f, build),
            hold = Mathf.Max(0f, hold),
            fade = Mathf.Max(0.01f, fade)
        };
    }

    /// <summary>
    /// Resets the rogue wave and storm blend values to their default states. This method can only be called on the server.
    /// </summary>
    public void ResetWaves()
    {
        if (!IsServer) return;
        stormBlend.Value = 0f;
        rogue.Value = RogueWave.None;
    }

    [ContextMenu("Test/Rogue Wave")] private void ContextTriggerRogueWave() => TriggerRogueWave();
    [ContextMenu("Test/Storm")] private void ContextSetStormBlend() => SetStormBlend(1f);
    [ContextMenu("Test/Calm")] private void ContextResetWaves() => ResetWaves();
}
