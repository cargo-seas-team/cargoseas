using Fusion.Addons.Physics;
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

        // Total points for this particular Player
        [Networked] public float Points { get; set; }

        // Remote Client Token Hash
        [Networked] public int Token { get; set; }

        private NetworkRigidbody3D _nrb;

        public float maxPitch = 75f, minPitch =-85f;
        private Angle maxPitchAngle, minPitchAngle;
        public Transform cameraRig;

        [Networked]
        public Color PlayerColor { get; set; }

        List<Material> instantiatedMaterials;

        public bool interacting = false;

        public bool movementLocked = false;

        public bool lookLocked = false;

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

            LockCursor(true);
        }

        public override void Render()
        {
            //TODO - add local movement smoothing code here
        }

        public override void FixedUpdateNetwork()
        {
            Debug.Log($"HasInput: {GetInput(out PlayerInput i)} | HasState: {Object.HasStateAuthority} | HasInputAuth: {Object.HasInputAuthority}");
            Vector3 direction = default;

            if (GetInput(out PlayerInput input))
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

                    if (input.leftHand)
                    {
                        //this should be a method in PlayerInventory instead
                        inventory.leftHand?.onUse.Invoke(gameObject, inventory.leftHand);
                    }
                    if (input.rightHand)
                    {
                        inventory.rightHand?.onUse.Invoke(gameObject, inventory.rightHand);
                    }
                }
            }

            if (_nrb && _nrb.Rigidbody.isKinematic == false)
            {
                _nrb.Rigidbody.velocity = direction * stats.moveSpeed;
            }

            //clamp pitch (up/down) and apply it to camera rig
            //TODO - make camerarig a class that can apply camera effects

            //don't apply camera movement if look is locked
            if (!lookLocked)
            {
                cameraRig.localRotation = Quaternion.Euler(cameraRig.localEulerAngles.x + (float)input.look.y, 0, 0);
                _nrb.transform.Rotate(0, (float)input.look.x, 0);
            }
        }
    }
}