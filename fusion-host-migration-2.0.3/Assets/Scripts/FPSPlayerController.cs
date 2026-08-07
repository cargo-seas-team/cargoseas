using Fusion.Addons.Physics;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Windows;

namespace Fusion.Samples.HostMigration
{
    /// <summary>
    /// Controls the Player in-game
    /// 
    /// It is also used to store the Player Token, later used to identify a particular Player as being
    /// from a particular remote client
    /// </summary>
    public class FPSPlayerController : NetworkBehaviour
    {

        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerInventory inventory;

        // Remote Client Token Hash
        [Networked] public int Token { get; set; }

        private NetworkRigidbody3D _nrb;

        public float maxPitch = 75f, minPitch =-85f;
        private Angle maxPitchAngle, minPitchAngle;
        public Transform cameraRig;
        public GameObject playerCamera;

        private PlayerInput previousInput;

        public float groundedCheckDist;
        public LayerMask groundLayers;

        private Vector3 targetDirection;
        private Vector3 projectedDirection;

        [Networked]
        public Color PlayerColor { get; set; }

        [Networked] public NetworkBool interacting { get; set; } = false;

        [Networked] public NetworkBool movementLocked { get; set; } = false;

        [Networked] public NetworkBool lookLocked { get; set; } = false;

        private void Awake()
        {
            maxPitchAngle = maxPitch;
            minPitchAngle = minPitch;
        }

        private void OnDestroy()
        {
        }

        public void LockMovement(bool l)
        {
            movementLocked = l;
        }

        public void LockLook(bool l)
        {
            lookLocked = l;

            if (lookLocked)
            {
                LockCursor(false);
            }
            else
            {
                LockCursor(true);
            }
        }

        public void LockCursor(bool l)
        {
            if (l && Object.HasInputAuthority)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (!l && Object.HasInputAuthority)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public override void Spawned()
        {
            Log.Info($"Player {Object.Id} spawned! {Object.InputAuthority} / {Token}");

            _nrb = GetComponent<NetworkRigidbody3D>();

            if (Object.HasInputAuthority)
            {
                var inputManager = GetComponent<PlayerInputManager>();
                GameController.Instance.SetInputManager(inputManager);
            }

            transform.position = PlayerSpawnPointManager.GetSpawnPoint().position;

            LockCursor(true);
        }

        public override void Render()
        {
            //TODO - add local movement smoothing code here
        }

        public override void FixedUpdateNetwork()
        {
            Vector3 direction = default;

            bool hasInput = GetInput(out PlayerInput input);

            if (Object.HasStateAuthority && hasInput)
            {
                //don't receive movement input if movement is locked
                if (!movementLocked)
                {
                    direction = (transform.right * input.movement.normalized.x) + (transform.forward * input.movement.normalized.y);

                    if (input.holsterLeft)
                    {
                        inventory.Holster(PlayerInventory.PlayerHand.Left);
                    }
                    if (input.holsterRight)
                    {
                        inventory.Holster(PlayerInventory.PlayerHand.Right);
                    }

                    //TODO - this should probably be a method in PlayerInventory instead and not be affected by movement lock
                    if (input.leftHand && inventory.leftHand)
                    {
                        RPC_RequestInteract(Object, PlayerInventory.PlayerHand.Left);
                    }
                    if (input.rightHand && inventory.rightHand)
                    {
                        RPC_RequestInteract(Object, PlayerInventory.PlayerHand.Right);
                    }
                }

                //clamp pitch (up/down) and apply it to camera rig
                //TODO - make camerarig a class that can apply camera effects

                //don't apply camera movement if look is locked
                if (!lookLocked)
                {
                    cameraRig.localRotation = Quaternion.Euler(cameraRig.localEulerAngles.x + (float)input.look.y, 0, 0);
                    _nrb.transform.Rotate(0, (float)input.look.x, 0);
                }

                previousInput = input;
            }
            else if(!hasInput)
            {
                previousInput = new PlayerInput();
            }

            if (_nrb && _nrb.Rigidbody.isKinematic == false)
            {
                //check for ground plane below
                //TODO - can use this for swimming/triggering drowning state as well
                targetDirection = direction;
                Vector3 groundVelocity = Vector3.zero;

                if (Physics.SphereCast(transform.position, .2f, Vector3.down, out var hitInfo, groundedCheckDist, groundLayers))
                {
                    Debug.Log("Projecting along " + hitInfo.normal);
                    direction = Vector3.ProjectOnPlane(direction, hitInfo.normal);
                    groundVelocity = hitInfo.rigidbody.velocity;
                }
                projectedDirection = direction;
                Vector3 relativeVelocity = _nrb.Rigidbody.velocity - groundVelocity;

                Vector3 desiredRelativeVelocity = direction * stats.moveSpeed;

                Vector3 delta = desiredRelativeVelocity - relativeVelocity;

                _nrb.Rigidbody.AddForce(delta, ForceMode.VelocityChange);
                //_nrb.Rigidbody.velocity = new Vector3(playerMovementVelocity.x, _nrb.Rigidbody.velocity.y + playerMovementVelocity.y, playerMovementVelocity.z);
                //TODO - change setting _nrb.Rigidbody.velocity directly to instead work based on physics forces OR only set directly if player is in a good "incline/decline threshold"
                //TODO - project movement on the plane directly below the player
            }


        }

        public PlayerInput GetPreviousInput()
        {
            return previousInput;
        }

        /// <summary>
        /// returns a <Transform, GameObject> tuple of the player's camera's transform parent and the player's camera's GameObject
        /// </summary>
        /// <returns></returns>
        public Tuple<Transform, GameObject> GetCamera()
        {
            return new Tuple<Transform, GameObject>(cameraRig, playerCamera);
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_RequestInteract(NetworkObject interactableObject, PlayerInventory.PlayerHand hand)
        {
            var interactable = interactableObject.GetComponent<PlayerInteractionObject>();

            if (interactable == null)
                return;

            var inventory = GetComponent<PlayerInventory>();

            interactable.Interact(hand, inventory, this);
        }

        private void OnDrawGizmosSelected()
        {
            var groundedCheckPos = new Vector3(transform.position.x, transform.position.y - groundedCheckDist, transform.position.z);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, .2f);
            Gizmos.DrawLine(transform.position, groundedCheckPos);
            Gizmos.DrawSphere(groundedCheckPos, .05f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + targetDirection);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, transform.position + projectedDirection);
        }
    }
}