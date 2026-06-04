using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoatControl : MonoBehaviour
{
    public Rigidbody rb;
    public float thrustForce = 10f;
    public float turnTorque = 5f;

    void FixedUpdate()
    {
        float moveInput = Input.GetAxis("Vertical");
        float turnInput = Input.GetAxis("Horizontal");

        Vector3 thrust = transform.forward * moveInput * thrustForce;
        rb.AddForce(thrust, ForceMode.Force);

        Vector3 torque = Vector3.up * turnInput * turnTorque;
        rb.AddTorque(torque, ForceMode.Force);

        if (WindForce.Instance != null)
        {
            rb.AddForce(WindForce.Instance.GetWindForce(rb.mass, 0.15f), ForceMode.Force);
        }

        if (TornadoController.Instance != null)
        {
            Vector3 tornadoForce = TornadoController.Instance.GetForceAtPosition(transform.position);
            rb.AddForce(tornadoForce * 0.6f, ForceMode.Force);
        }
    }
}
