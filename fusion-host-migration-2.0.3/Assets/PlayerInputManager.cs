using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInputManager : MonoBehaviour
{
    private PlayerInput currentInput;
    public PlayerInput CurrentInput => currentInput;

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}

public struct PlayerInput
{
    public Vector2 Movement;
    public Vector2 Look;
    public bool jump;

    public bool leftHand;
    public float leftHandHeldTime;
    public bool rightHand;
    public float rightHandHeldTime;

    public bool stashLeft;
    public float stashLeftHeldTime;
    public bool stashRight;
    public float stashRightHeldTime;
}
