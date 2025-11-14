using Fusion.Samples.HostMigration;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NetworkCamera : MonoBehaviour
{
    private FPSPlayerController _controller;
    void Start()
    {
        //on start, get a reference to controller. if this is NOT the local player (checked by HasInputAuthority), disable.
        _controller = GetComponentInParent<FPSPlayerController>();
        if (!_controller.HasInputAuthority)
        {
            gameObject.SetActive(false);
        }
    }
}
