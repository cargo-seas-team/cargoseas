using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class RainSystem : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform followTarget; // The object the rain should follow (e.g., the player)
    [SerializeField] private AudioSource rainAudio; // Audio source for rain sound

    [Header("Rain Settings")]
    [SerializeField] private float maxEmissionRate = 2000f; // Max particles per second at full intensity
    [SerializeField] private float followHeight = 30f;   // how high above player
    [SerializeField] private float windInfluence = 0.4f; // how much wind tilts rain

    private ParticleSystem rainParticleSystem;
    private ParticleSystem.EmissionModule emissionModule;
    private ParticleSystem.VelocityOverLifetimeModule velocityOverLifetimeModule;
    
    void Awake()
    {
        rainParticleSystem = GetComponent<ParticleSystem>();
        emissionModule = rainParticleSystem.emission;
        velocityOverLifetimeModule = rainParticleSystem.velocityOverLifetime;
        velocityOverLifetimeModule.enabled = true;
        velocityOverLifetimeModule.space = ParticleSystemSimulationSpace.World;
    }

    void Update()
    {
        if (WeatherManager.Instance == null) return;

        float intensity = WeatherManager.Instance.intensity;

        // Keep the emitter above the player at all times
        if (followTarget != null)
        {
            Vector3 pos = followTarget.position;
            pos.y += followHeight;
            transform.position = pos;
        }

        // Scale emission with intensity (0 particles during calm)
        emissionModule.rateOverTime = maxEmissionRate * intensity;

        // Push rain sideways to match wind direction — gives the tilted look
        if (WindForce.Instance != null)
        {
            Vector3 wind = WindForce.Instance.currentWind;
            velocityOverLifetimeModule.x = new ParticleSystem.MinMaxCurve(wind.x * windInfluence);
            velocityOverLifetimeModule.z = new ParticleSystem.MinMaxCurve(wind.z * windInfluence);
        }

        // Fade audio volume in/out smoothly
        if (rainAudio != null)
        {
            rainAudio.volume = Mathf.Lerp(rainAudio.volume, intensity, Time.deltaTime * 3f);
            if (intensity > 0.01f && !rainAudio.isPlaying) rainAudio.Play();
            else if (intensity <= 0.01f && rainAudio.isPlaying) rainAudio.Stop();
        }

    }
}
