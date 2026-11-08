using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

/// <summary>
/// Tornado appears ~100 m from the boat and wanders roughly toward it. 
/// Inside its range it drags the boat in and around (through WeatherForceReceiver, scaled by the boat's WeatherPhysicsProfile), 
/// and it damages the hull near the funnel.
///
/// Networking: the host moves it and its NetworkTransform (X/Z only) shows it on every screen.
/// The pull and the damage only happen on the host. The particles run locally on every machine,
/// scaled by the shared weather intensity, so they fade in and out with the storm.
/// </summary>
public class TornadoHazard : Hazard
{
    /// <summary> The tornado currently running, or null. Set on every machine. </summary>
    public static TornadoHazard Active { get; private set; }

    [Header("Spawning")]
    [Tooltip("How far from the boat it appears.")]
    [SerializeField] private float spawnDistance = 100f;

    [Header("Movement")]
    [SerializeField] private float driftSpeed = 3f;
    [SerializeField] private float directionChangeInterval = 7f;
    [Tooltip("Each new direction aims at the boat, turned by up to this many degrees. 180 = pure wandering like the old version.")]
    [SerializeField, Range(0f, 180f)] private float wanderAngle = 60f;

    [Header("Vortex force")]
    [Tooltip("Full influence zone.")]
    public float outerRadius = 60f;
    [Tooltip("The eye: forces drop to zero inside it.")]
    public float innerRadius = 8f;
    [Tooltip("How strongly it pulls things inward.")]
    [SerializeField] private float suctionForce = 25f;
    [Tooltip("How strongly it spins things around its centre.")]
    [SerializeField] private float rotationalForce = 45f;
    [Tooltip("How strongly it lifts things (rigidbodies only; the boat stays on the water).")]
    [SerializeField] private float upliftForce = 15f;

    [Header("Damage")]
    [Tooltip("The boat takes damage while its centre is this close to the funnel.")]
    [SerializeField] private float damageRadius = 18f;
    [SerializeField] private float damagePerSecond = 6f;

    [Header("Weather")]
    [SerializeField] private float stormFadeIn = 8f;
    [SerializeField] private float stormFadeOut = 10f;

    [Header("Visuals (same as the old prefab)")]
    [SerializeField] private ParticleSystem funnelParticles;
    [SerializeField] private ParticleSystem debrisParticles;
    [Tooltip("Water spray at the base. Its height follows the waves.")]
    [SerializeField] private ParticleSystem splashParticles;
    [SerializeField] private float maxFunnelEmission = 800f;
    [SerializeField] private float maxDebrisEmission = 60f;
    [SerializeField] private float maxSplashEmission = 200f;

    public override string DisplayName => "Tornado";

    private Boat boat;
    private BoatHealth health;
    private NetworkTransform netTransform;
    private bool running;
    private Vector3 driftDirection; // host only
    private float directionTimer; // host only

    private void Awake()
    {
        netTransform = GetComponent<NetworkTransform>();
        SetParticles(false);
    }

    public override void Begin(Boat b)
    {
        boat = b;
        health = b != null ? b.GetComponent<BoatHealth>() : null;
        running = true;
        Active = this;
        SetParticles(true);

        if(!IsServer || boat == null) return;

        Vector2 direction = Random.insideUnitCircle.normalized;
        Vector3 start = boat.transform.position + new Vector3(direction.x, 0f, direction.y) * spawnDistance;
        start.y = 0f;
        if(netTransform != null && IsSpawned) netTransform.Teleport(start, Quaternion.identity, transform.localScale);
        else transform.position = start;

        PickNewDriftDirection();
        if(WeatherManager.I != null) WeatherManager.I.TransitionToWeather(WeatherState.Tornado, stormFadeIn);
    }

    public override void End()
    {
        if(running && IsServer && WeatherManager.I != null) WeatherManager.I.TransitionToWeather(WeatherState.Calm, stormFadeOut);
        running = false;
        if(Active == this) Active = null;
        SetParticles(false);
    }

    public override void OnDestroy()
    {
        if(Active == this) Active = null;
        base.OnDestroy();
    }

    private void Update()
    {
        if(!running) return;

        if(IsServer && IsSpawned)
        {
            directionTimer -= Time.deltaTime;
            if(directionTimer <= 0f) PickNewDriftDirection();
            transform.position += driftDirection * driftSpeed * Time.deltaTime;

            if(health != null && boat != null && FlatDistance(boat.transform.position, transform.position) < damageRadius)
            {
                health.Damage(damagePerSecond * Time.deltaTime);
            }
        }

        UpdateParticles();
    }

    /// <summary>
    /// Picks a new direction for the tornado to drift in, aiming roughly toward the boat.
    /// </summary>
    private void PickNewDriftDirection()
    {
        Vector3 direction;
        if(boat != null)
        {
            Vector3 toBoat = boat.transform.position - transform.position;
            toBoat.y = 0f;
            float turn = Random.Range(-wanderAngle, wanderAngle);
            direction = Quaternion.Euler(0f, turn, 0f) * (toBoat.sqrMagnitude > 0.01f ? toBoat.normalized : Vector3.forward);
        } else
        {
            Vector2 r = Random.insideUnitCircle.normalized;
            direction = new Vector3(r.x, 0f, r.y);
        }
        driftDirection = direction;
        directionTimer = directionChangeInterval + Random.Range(-2f, 2f);
    }

    /// <summary>
    /// Calculates the force that the tornado applies to a point in world space.
    /// </summary>
    /// <param name="worldPos"> The world position to calculate the force at.</param>
    /// <returns> The force vector to apply at that position. Zero if outside the tornado's influence.</returns>
    public Vector3 GetForceAtPosition(Vector3 worldPos)
    {
        Vector3 toTornado = transform.position - worldPos;
        toTornado.y = 0f;
        float distance = toTornado.magnitude;
        if(distance > outerRadius || distance < innerRadius) return Vector3.zero;

        float fallOff = 1f - distance / outerRadius;
        Vector3 inward = toTornado / distance;
        Vector3 tangent = Vector3.Cross(inward, Vector3.up);

        return inward * suctionForce * fallOff + tangent * rotationalForce * fallOff + Vector3.up * upliftForce * fallOff;
    }

    /// <summary>
    /// Updates the particle systems' emission rates based on the current weather intensity.
    /// </summary>
    private void UpdateParticles()
    {
        float intensity = WeatherManager.I != null ? WeatherManager.I.Intensity : 1f;

        if (funnelParticles != null)
        {
            var emission = funnelParticles.emission;
            emission.rateOverTime = maxFunnelEmission * intensity;
        }
        if (debrisParticles != null)
        {
            var emission = debrisParticles.emission;
            emission.rateOverTime = maxDebrisEmission * intensity;
        }
        if(splashParticles != null)
        {
            var emission = splashParticles.emission;
            emission.rateOverTime = maxSplashEmission * intensity;

            // The splash follows the tornado's X/Z as a child; its height has to follow the waves.
            Vector3 pos = splashParticles.transform.position;
            pos.y = WaveManager.SampleHeight(pos);
            splashParticles.transform.position = pos;
        }
    }

    /// <summary>
    /// Turns the tornado's particle systems on or off.
    /// </summary>
    /// <param name="on"> If true, the particles are turned on; if false, they are turned off.</param>
    private void SetParticles(bool on)
    {
        foreach (ParticleSystem ps in new[] { funnelParticles, debrisParticles, splashParticles })
        {
            if (ps == null) continue;
            if (on) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>
    /// Calculates the distance between two points ignoring the y-axis (height).
    /// </summary>
    /// <param name="a">The first point.</param>
    /// <param name="b">The second point.</param>
    /// <returns>The flat distance between the two points.</returns>
    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, outerRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, innerRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, damageRadius);
    }
}
