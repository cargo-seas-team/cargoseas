using UnityEngine;

/// <summary>
/// Simple first-person controller for the MVP greybox.
/// Requires a CharacterController on the same GameObject and a Camera as a child.
/// Uses the legacy Input Manager (default in a new 2022.3 project).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    /// <summary> The player this machine controls. Null until joined a session. Set by PlayerNetwork.</summary>
    public static PlayerController Local { get; set; }

    /// <summary>Set by on-screen UI while the mouse is over it, so clicking a button doesn't re-lock the cursor.</summary>
    public static bool BlockCursorRelock { get; set; }

    [Header("References")]
    [SerializeField] private Transform cameraPivot; // the child Camera's transform

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4.5f;
    [SerializeField] private float sprintSpeed = 7.5f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxPitch = 85f;

    /// <summary>When true, WASD and jump are ignored (e.g. while steering the boat). Mouse look still works.</summary>
    public bool MovementLocked { get; set; }

    /// <summary>True while stunned (e.g. struck by lightning).</summary>
    public bool IsStunned => Time.time < stunnedUntil;

    private float stunnedUntil;

    private CharacterController controller;
    private float verticalVelocity;
    private bool grounded;
    private float pitch;

    private bool ownsCursor;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cameraPivot == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraPivot = cam.transform;
        }
    }

    /// <summary>
    /// Locks the cursor when this player is enabled, and unlocks it when disabled.
    /// </summary>
    private void OnEnable()
    {
        if (Local != this) return;
        LockCursor(true);
        ownsCursor = true;
    }

    /// <summary>
    /// Unlocks the cursor when this player is disabled, but only if it owns the cursor (i.e. is the local player).
    /// </summary>
    private void OnDisable()
    {
        if (!ownsCursor) return;
        LockCursor(false);
        ownsCursor = false;
    }

    private void Update()
    {
        HandleCursor();
        if (Cursor.lockState == CursorLockMode.Locked) HandleLook();
        HandleMove();
    }

    private void HandleLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        // Yaw rotates the whole body; pitch only rotates the camera.
        transform.Rotate(Vector3.up * mouseX);

        pitch = Mathf.Clamp(pitch - mouseY, -maxPitch, maxPitch);
        if (cameraPivot != null)
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void HandleMove()
    {
        bool locked = MovementLocked || IsStunned;
        Vector3 input = locked
            ? Vector3.zero
            : new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        input = Vector3.ClampMagnitude(input, 1f);

        float speed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;
        Vector3 move = transform.TransformDirection(input) * speed;

        // Use the grounded result from OUR last Move, not controller.isGrounded:
        // a moving platform (the boat) also calls Move on us and would overwrite it.
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f; // keeps the controller snapped to the ground

        if (grounded && !locked && Input.GetButtonDown("Jump"))
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        CollisionFlags flags = controller.Move(move * Time.deltaTime);
        grounded = (flags & CollisionFlags.Below) != 0;
    }

    /// <summary>
    /// Stuns the player for a number of seconds, preventing movement and jumping. Mouse look still works.
    /// </summary>
    /// <param name="seconds"> The number of seconds to stun the player for. If the player is already stunned, this will extend the stun duration if it's longer than the current stun.</param>
    public void Stun(float seconds)
    {
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
    }

    /// <summary>
    /// Move the player to a position and hold them there for one frame. Use this instead of setting transform.position directly.
    /// </summary>
    /// <param name="position"> The position to hold the player at.</param>
    public void HoldAt(Vector3 position)
    {
        controller.Move(position - transform.position);
        verticalVelocity = 0f;
    }

    /// <summary>
    /// Move the player to a position and rotation, and reset their vertical velocity. Use this instead of setting transform.position directly.
    /// </summary>
    /// <param name="position"> The position to teleport the player to.</param>
    /// <param name="rotation"> The rotation to set the player to. Only the Y axis is used; X and Z are ignored.</param>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false; // CharacterController ignores transform changes while enabled
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
        controller.enabled = true;
        verticalVelocity = 0f;
        grounded = false;
    }

    private void HandleCursor()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked && !BlockCursorRelock) LockCursor(true);
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}