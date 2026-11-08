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
        if (boat != null || IsHost || Windforce.I == null) return;

        boat.AddDrift(Windforce.I.CurrentWind * WindMult * boatDriftScale);
        //TODO: Tornado
    }

    private void FixedUpdate()
    {
        if (rb == null || !IsHost || rb.isKinematic || boat != null) return;

        if (Windforce.I != null)
        {
            rb.AddForce(Windforce.I.GetWindForce(windMassScale) * WindMult, ForceMode.Force);
        }
        //TODO: Tornado
    }
}
