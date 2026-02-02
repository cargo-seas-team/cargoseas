using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TestPlayerController : MonoBehaviour
{
    public float moveSpeed = 5f;
    private Vector3 moveDirection;

    void Update()
    {
        float moveX = Input.GetAxis("Horizontal");
        float moveZ = Input.GetAxis("Vertical");

        moveDirection = new Vector3(moveX, 0, moveZ).normalized;

        Vector3 velocity = moveDirection * moveSpeed * Time.deltaTime;
        // Stop when no input is given
        if (moveDirection.magnitude < 0.1f)
        {
            velocity = Vector3.zero;
        }
        transform.Translate(velocity, Space.World);
    }
}
