using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Floater : MonoBehaviour
{
    public Rigidbody rigidBody;
    public float depthBeforeSubmerged = 1f;
    public float displacementAmount = 3f;
    public int numberOfFloaters = 1;
    public float waterDrag = 0.99f;
    public float waterAngularDrag = 0.5f;

    void FixedUpdate()
    {
        rigidBody.AddForceAtPosition(Physics.gravity / numberOfFloaters, transform.position, ForceMode.Acceleration);
        float waveHeight = WaveManager.instance.GetWaveHeight(transform.position.x);
        if (transform.position.y < waveHeight)
        {
            float displacementMultiplier = Mathf.Clamp01((waveHeight - transform.position.y) / depthBeforeSubmerged) * displacementAmount;
            rigidBody.AddForceAtPosition(new Vector3(0f, Mathf.Abs(Physics.gravity.y) * displacementMultiplier, 0f), transform.position, ForceMode.Acceleration);
            rigidBody.AddForce(rigidBody.velocity * -waterDrag * displacementMultiplier * Time.fixedDeltaTime, ForceMode.VelocityChange);
            rigidBody.AddTorque(rigidBody.angularVelocity * -waterAngularDrag * displacementMultiplier * Time.fixedDeltaTime, ForceMode.VelocityChange);
        }
    }
}
