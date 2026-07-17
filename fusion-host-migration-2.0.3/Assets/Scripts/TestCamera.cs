using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TestCamera : MonoBehaviour
{
    // Start is called before the first frame update
    [Tooltip("The transform the camera will follow (e.g., the ship)")]
    public Transform target;
    [Tooltip("Follow smoothing speed; set high to snap")]
    public float followSpeed = 10f;

    Vector3 offset;
    Quaternion initialRotation;

    void Start()
    {
        if (target != null)
            offset = transform.position - target.position; // world-space offset so camera won't inherit ship rotation
        initialRotation = transform.rotation;
    }

    // Use LateUpdate for camera follow (after physics and movement)
    void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 desiredPos = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPos, followSpeed * Time.deltaTime);

        // Keep the camera's original rotation so it's not affected by the ship's rotation/movement
        transform.rotation = initialRotation;
    }
}
