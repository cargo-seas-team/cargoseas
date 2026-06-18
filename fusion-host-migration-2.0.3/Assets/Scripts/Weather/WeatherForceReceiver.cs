using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class WeatherForceReceiver : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private WeatherPhysicsProfile physicsProfile;
    [SerializeField] private float windMassScale = 0.08f;

    void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        float windMult = physicsProfile != null ? physicsProfile.windSusceptibility : 0.5f;
        float tornadoMult = physicsProfile != null ? physicsProfile.tornadoSusceptibility : 0.5f;

        if (WindForce.Instance != null)
            rb.AddForce(WindForce.Instance.GetWindForce(windMassScale) * windMult, ForceMode.Force);

        if (TornadoController.Instance != null)
            rb.AddForce(TornadoController.Instance.GetForceAtPosition(rb.position) * tornadoMult, ForceMode.Force);
    }
}
