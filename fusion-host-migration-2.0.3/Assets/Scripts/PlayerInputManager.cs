using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputManager : MonoBehaviour
{
    private PlayerInput currentInput;
    public PlayerInput CurrentInput => currentInput;

    public InputAction moveAction;
    public InputAction lookAction;
    public InputAction jumpAction;
    public InputAction sprintAction;
    public InputAction crouchAction;

    public InputAction leftHandAction;
    private float leftHandHeldTime;
    public InputAction rightHandAction;
    private float rightHandHeldTime;
    public InputAction stashLeftAction;
    private float stashLeftHeldTime;
    public InputAction stashRightAction;
    private float stashRightHeldTime;

    // Start is called before the first frame update
    void OnEnable()
    {
        currentInput = default;

        moveAction.Enable();
        lookAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        crouchAction.Enable();

        leftHandAction.Enable();
        rightHandAction.Enable();
        stashLeftAction.Enable();
        stashRightAction.Enable();
    }

    void OnDisable()
    {
        moveAction?.Disable();
        lookAction?.Disable();
        jumpAction?.Disable();
        sprintAction?.Disable();
        crouchAction?.Disable();

        leftHandAction?.Disable();
        rightHandAction?.Disable();
        stashLeftAction?.Disable();
        stashRightAction?.Disable();
    }

    // Update is called once per frame
    public PlayerInput CollectInput()
    {
        currentInput.movement = moveAction.ReadValue<Vector2>();
        currentInput.look = lookAction.ReadValue<Vector2>();
        currentInput.jump = jumpAction.IsPressed();

        currentInput.leftHand = leftHandAction.IsPressed();
        currentInput.rightHand = rightHandAction.IsPressed();

        //we're tracking key RELEASES for holster, not presses
        currentInput.holsterLeft = currentInput.stashLeft && !stashLeftAction.IsPressed();
        currentInput.stashLeft = stashLeftAction.IsPressed();

        currentInput.holsterRight = currentInput.stashRight && !stashRightAction.IsPressed();
        currentInput.stashRight = stashRightAction.IsPressed();

        leftHandHeldTime = UpdateHeldTime(currentInput.leftHand, leftHandHeldTime, Time.deltaTime);
        currentInput.leftHandHeldTime = leftHandHeldTime;

        rightHandHeldTime = UpdateHeldTime(currentInput.rightHand, rightHandHeldTime, Time.deltaTime);
        currentInput.rightHandHeldTime = rightHandHeldTime;

        stashLeftHeldTime = UpdateHeldTime(currentInput.stashLeft, stashLeftHeldTime, Time.deltaTime);
        currentInput.stashLeftHeldTime = stashLeftHeldTime;

        stashRightHeldTime = UpdateHeldTime(currentInput.stashRight, stashRightHeldTime, Time.deltaTime);
        currentInput.stashRightHeldTime = stashRightHeldTime;

        return currentInput;
    }

    private static float UpdateHeldTime(bool isHeld, float heldTime, float delta)
    {
        return isHeld ? heldTime + delta : 0f;
    }



}

public struct PlayerInput : INetworkInput
{
    public Vector2 movement;
    public Vector2 look;
    public NetworkBool jump;

    public NetworkBool leftHand;
    public NetworkBool leftHandReleased;
    public float leftHandHeldTime;

    public NetworkBool rightHand;
    public NetworkBool rightHandReleased;
    public float rightHandHeldTime;

    public NetworkBool stashLeft;
    public NetworkBool holsterLeft;
    public float stashLeftHeldTime;

    public NetworkBool stashRight;
    public NetworkBool holsterRight;
    public float stashRightHeldTime;
}
