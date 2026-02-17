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

        [Networked, OnChangedRender(nameof(OnChangeColor))]
        public Color PlayerColor { get; set; }

        List<Material> instantiatedMaterials;

        private void Awake()
        {
            maxPitchAngle = maxPitch;
            minPitchAngle = minPitch;
            instantiatedMaterials = new List<Material>();
            var renderers = GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                instantiatedMaterials.Add(r.material);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < instantiatedMaterials.Count; i++)
            {
                if (instantiatedMaterials[i] != null)
                    Destroy(instantiatedMaterials[i]);
            }

            instantiatedMaterials.Clear();
            instantiatedMaterials = null;
        }

        public override void Spawned()
        {

            Log.Info($"Player {Object.Id} spawned! {Object.InputAuthority} / {Token}");

            _nrb = GetComponent<NetworkRigidbody3D>();
            if (Object.HasStateAuthority && !Object.IsResume)
            {
                PlayerColor = Random.ColorHSV(0f, 1f, 1f, 1f, 1f, 1f);
            }
            OnChangeColor();
        }

        public void Collect(InteractableController interactable)
        {
            if (Object.HasStateAuthority)
            {
                Points += interactable.Size;

                Runner.PushHostMigrationSnapshot();
            }
        }

        void OnChangeColor()
        {
            for (int i = 0; i < instantiatedMaterials.Count; i++)
            {
                var c = instantiatedMaterials[i].color;
                c.r = PlayerColor.r;
                c.g = PlayerColor.g;
                c.b = PlayerColor.b;
                instantiatedMaterials[i].color = c;
            }
        }

        public override void Render()
        {
            //todo, add local camera movement code here
        }

        public override void FixedUpdateNetwork()
        {
            Vector3 direction = default;

            if (GetInput(out PlayerInput input))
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
                    inventory.leftHand?.onUse.Invoke(gameObject, inventory.leftHand);
                }
                if (input.rightHand) {
                    inventory.rightHand?.onUse.Invoke(gameObject, inventory.rightHand);
                }
            }
            

            if (_nrb && _nrb.Rigidbody.isKinematic == false)
            {
                _nrb.Rigidbody.velocity = direction * stats.moveSpeed;
            }

            //clamp pitch (up/down) and apply it to camera rig
            cameraRig.localRotation = Quaternion.Euler(cameraRig.localEulerAngles.x + (float)input.look.y, 0, 0);
            _nrb.transform.Rotate(0, (float)input.look.x, 0);
        }
    }
}