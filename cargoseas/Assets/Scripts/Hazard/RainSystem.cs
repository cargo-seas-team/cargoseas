using UnityEngine;

/// <summary>
/// Rain particles that follow the local camera, scaled by weather intensity and tilted by wind.
/// Local only: every machine runs its own copy around its own camera.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class RainSystem : MonoBehaviour
{
    [Header("References")]
    [Tooltip("What the rain stays above. Empty = the main camera.")]
    [SerializeField] private Transform followTarget;
    [SerializeField] private AudioSource rainAudio;

    [Header("Rain")]
    [Tooltip("Particles per second at full intensity.")]
    [SerializeField] private float maxEmissionRate = 2000f;
    [Tooltip("How high above the target the emitter sits.")]
    [SerializeField] private float followHeight = 30f;
    [Tooltip("How much the wind tilts the rain.")]
    [SerializeField] private float windInfluence = 0.4f;

    private ParticleSystem.EmissionModule emission;
    private ParticleSystem.VelocityOverLifetimeModule velocity;

    private void Awake()
    {
        ParticleSystem ps = GetComponent<ParticleSystem>();
        emission = ps.emission;
        velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World; // so the rain tilts with wind, not the emitter
    }

    // Update is called once per frame
    private void Update()
    {
        float intensity = WeatherManager.I != null ? WeatherManager.I.Intensity : 0f;

        Transform t = followTarget != null ? followTarget : Camera.main?.transform;
        if (t != null) transform.position = t.position + Vector3.up * followHeight;

        emission.rateOverTime = maxEmissionRate * intensity;

        if(Windforce.I != null)
        {
            Vector3 wind = Windforce.I.CurrentWind;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x * windInfluence);
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z * windInfluence);
        }

        if(rainAudio != null)
        {
            rainAudio.volume = Mathf.Lerp(rainAudio.volume, intensity, 1f - Mathf.Exp(-3f * Time.deltaTime));
            if(intensity > 0.01f && !rainAudio.isPlaying) rainAudio.Play();
            else if(intensity <= 0.01f && rainAudio.isPlaying) rainAudio.Stop();
        }
    }
}
