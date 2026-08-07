using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Floater : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    public float depthBeforeSubmerged = 1f;
    public float displacementAmount = 3f;
    public float waterDrag = 0.99f;
    public float waterAngularDrag = 0.5f;
    public int floaterCount = 1;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (WaveManager.Instance == null) return;

        rb.AddForceAtPosition(Physics.gravity / floaterCount, transform.position, ForceMode.Acceleration);
        float waveHeight = WaveManager.Instance.GetWaveHeight(transform.position.x, transform.position.z);
        if (transform.position.y < waveHeight)
        {
            float submersion = -(transform.position.y - waveHeight);
            float displacementMultiplier = Mathf.Clamp01(submersion / depthBeforeSubmerged) * displacementAmount;
            Vector3 uplift = new Vector3(0f, Mathf.Abs(Physics.gravity.y) * displacementMultiplier, 0f);

            rb.AddForceAtPosition(uplift, transform.position, ForceMode.Acceleration);
            rb.AddForce(displacementMultiplier * Time.fixedDeltaTime * waterDrag * -rb.velocity, ForceMode.VelocityChange);
            rb.AddTorque(displacementMultiplier * Time.fixedDeltaTime * waterAngularDrag * -rb.angularVelocity, ForceMode.VelocityChange);
        }
    }
}
