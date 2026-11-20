using UnityEngine;
using Unity.Netcode;

/// <summary>
/// The one place weather pushes an object
/// </summary>
[DefaultExecutionOrder(-150)]
public class WeatherForceReceiver : MonoBehaviour
{
    [SerializeField] private WeatherPhysicsProfile physicsProfile;

    [Header("Boat")]
    [Tooltip("Drift speed (m/s) per m/s of wind, before the profile's wind susceptibility.")]
    [SerializeField] private float boatDriftScale = 1f;
    [Tooltip("Drift speed (m/s) per unit of tornado force, before the profile's tornado susceptibility.")]
    [SerializeField] private float boatTornadoScale = 1f;

    [Header("Rigidbodies")]
    [SerializeField] private float windMassScale = 0.08f;

    private Boat boat;
    private Rigidbody rb;

    private float WindMult => physicsProfile != null ? physicsProfile.windSusceptibility : 0.5f;
    private float TornadoMult => physicsProfile != null ? physicsProfile.tornadoSusceptibility : 0.5f;

    private static bool IsHost
    {
        get
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && nm.IsServer;
        }
    }

    private void Awake()
    {
        boat = GetComponent<Boat>();
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (boat == null || !IsHost) return;

        if (RunManager.I != null && RunManager.I.State != RunState.Sailing) return;

        if (Windforce.I != null)
            boat.AddDrift(Windforce.I.CurrentWind * WindMult * boatDriftScale);

        // The boat stays on the water, so only the sideways part (suction + spin) applies; AddDrift drops Y.
        if (TornadoHazard.Active != null)
            boat.AddDrift(TornadoHazard.Active.GetForceAtPosition(transform.position) * TornadoMult * boatTornadoScale);
    }

    private void FixedUpdate()
    {
        if (rb == null || !IsHost || rb.isKinematic || boat != null) return;

        if (Windforce.I != null)
            rb.AddForce(Windforce.I.GetWindForce(windMassScale) * WindMult, ForceMode.Force);

        if (TornadoHazard.Active != null)
            rb.AddForce(TornadoHazard.Active.GetForceAtPosition(rb.position) * TornadoMult, ForceMode.Force);
    }
}
