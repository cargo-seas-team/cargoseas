using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public class TornadoController : NetworkBehaviour
{
    public static TornadoController Instance;

    [Header("Movement")]
    [SerializeField] private float driftSpeed = 3f;
    [SerializeField] private float directionChangeInterval = 7f;

    [Networked] private Vector3 networkedPosition { get; set; }
    [Networked] private Vector3 driftDirection { get; set; }
    [Networked] private float directionTimer { get; set; }

    [Header("Vortex Force")]
    public float outerRadius = 60f;  // full influence zone
    public float innerRadius = 8f;   // the eye — forces drop to zero here
    [SerializeField] private float suctionForce = 25f; // how strongly the tornado pulls objects inward
    [SerializeField] private float rotationalForce = 45f; // how strongly the tornado spins objects around its center
    [SerializeField] private float upliftForce = 15f; // how strongly the tornado lifts objects upward

    [Header("Visuals")]
    [SerializeField] private ParticleSystem funnelParticles;   // the spinning funnel
    [SerializeField] private ParticleSystem debrisParticles;  // objects being flung around
    [SerializeField] private ParticleSystem splashParticles;  // water spray at base
    // Cached emission modules so we can drive them each frame without GC allocs
    private ParticleSystem.EmissionModule funnelEmission;
    private ParticleSystem.EmissionModule debrisEmission;
    private ParticleSystem.EmissionModule splashEmission;

    [SerializeField] private float maxFunnelEmission  = 800f;
    [SerializeField] private float maxDebrisEmission  = 60f;
    [SerializeField] private float maxSplashEmission  = 200f;

    public override void Spawned()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        // Cache the emission modules once — avoids repeated struct copies per frame
        if (funnelParticles != null) {
            funnelEmission = funnelParticles.emission;
            funnelParticles.Play();
        }
        if (debrisParticles != null) {
            debrisEmission = debrisParticles.emission;
            debrisParticles.Play();
        }
        if (splashParticles != null) {
            splashEmission = splashParticles.emission;
            splashParticles.Play();
        }

        if (HasStateAuthority)
        {
            PickNewDriftDirection();
            networkedPosition = transform.position;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (HasStateAuthority)
        {
            // Move the tornado in its current drift direction
            directionTimer -= Runner.DeltaTime;
            if (directionTimer <= 0f) PickNewDriftDirection();
            networkedPosition += driftDirection * driftSpeed * Runner.DeltaTime;
        }
        UpdateParticles();
        UpdateSplashPosition();
    }

    public override void Render()
    {
        transform.position = networkedPosition;
        UpdateParticles();
        UpdateSplashPosition();
    }

    private void PickNewDriftDirection()
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        driftDirection = new Vector3(dir.x, 0f, dir.y);
        directionTimer = directionChangeInterval + Random.Range(-2f, 2f);
    }

    private void UpdateParticles()
    {
        float intensity = WeatherManager.Instance != null ? WeatherManager.Instance.intensity : 1f;

        // Scale all emission rates with global weather intensity so they ramp
        // up during the transition rather than popping on at full blast
        if (funnelParticles != null)
            funnelEmission.rateOverTime = maxFunnelEmission * intensity;

        if (debrisParticles != null)
            debrisEmission.rateOverTime = maxDebrisEmission * intensity;

        if (splashParticles != null)
            splashEmission.rateOverTime = maxSplashEmission * intensity;
    }

    private void UpdateSplashPosition()
    {
        if (splashParticles == null || WaveManager.Instance == null) return;

        // The splash child follows the tornado's XZ automatically (it's a child
        // GameObject), but its Y must track the wave surface manually.
        float waterY = WaveManager.Instance.GetWaveHeight(transform.position.x, transform.position.z);
        Vector3 pos = splashParticles.transform.position;
        pos.y = waterY;
        splashParticles.transform.position = pos;
    }

    /// <summary>
    /// Calculates the force exerted by the tornado at a given world position.
    /// </summary>
    /// <param name="worldPos">The world position to calculate the force for.</param>
    /// <returns>The force vector to apply to an object at the given position.</returns>
    public Vector3 GetForceAtPosition(Vector3 worldPos)
    {
        Vector3 toTornado = transform.position - worldPos;
        toTornado.y = 0f;
        float dist = toTornado.magnitude;

        // Outside the influence zone, or inside the calm eye — no force
        if (dist > outerRadius || dist < innerRadius) return Vector3.zero;

        // Linear falloff: strongest near the funnel wall, weakest at outer edge
        float falloff = 1f - (dist / outerRadius);

        // Pulls the object toward the tornado center
        Vector3 inward = toTornado.normalized * suctionForce * falloff;

        // Cross product of inward direction with up gives a vector perpendicular
        // to both — this is what creates the spinning / rotational motion
        Vector3 tangent = Vector3.Cross(toTornado.normalized, Vector3.up) * rotationalForce * falloff;

        // Lifts objects up — strongest close to the eye, weaker further out
        Vector3 upward = Vector3.up * upliftForce * falloff;

        return inward + tangent + upward;
    }

    /// <summary>
    /// Draws gizmos in the editor to visualize the tornado's influence zones.
    /// </summary>
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, outerRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, innerRadius);
    }
}