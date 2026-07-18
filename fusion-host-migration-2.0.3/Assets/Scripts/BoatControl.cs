using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoatControl : MonoBehaviour
{
    public Rigidbody rb;
    public float thrustForce = 10f;
    public float turnTorque = 5f;

    public InputReader boatInput;

    void FixedUpdate()
    {
        PlayerInput input = boatInput.GetInput();
        float moveInput = input.movement.x;
        float turnInput = input.movement.y;

        Debug.Log(moveInput);
        Debug.Log(turnInput);

        Vector3 thrust = transform.forward * moveInput * thrustForce;
        rb.AddForce(thrust, ForceMode.Force);

        Vector3 torque = Vector3.up * turnInput * turnTorque;
        rb.AddTorque(torque, ForceMode.Force);
    }
}
