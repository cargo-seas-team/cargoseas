using Fusion.Addons.Physics;
using System.Collections.Generic;
using UnityEngine;

namespace Fusion.Samples.HostMigration {
  /// <summary>
  /// Controls the Player in-game
  /// 
  /// It is also used to store the Player Token, later used to identify a particular Player as being
  /// from a particular remote client
  /// </summary>
  public class PlayerController : NetworkBehaviour {

    // Move Speed
    [SerializeField] private float Speed = 6f;

    // Total points for this particular Player
    [Networked] public float Points { get; set; }

    // Remote Client Token Hash
    [Networked] public int Token { get; set; }

    private NetworkRigidbody3D _nrb;

    [Networked, OnChangedRender(nameof(OnChangeColor))]
    public Color PlayerColor {get;set;}

    List<Material> instantiatedMaterials;

    private void Awake() {
      instantiatedMaterials = new List<Material>();
      var renderers = GetComponentsInChildren<MeshRenderer>();
      foreach (var r in renderers) {
        instantiatedMaterials.Add(r.material);
      }
    }

    private void OnDestroy() {
      for (int i = 0; i < instantiatedMaterials.Count; i++) {
        if (instantiatedMaterials[i] != null)
          Destroy(instantiatedMaterials[i]);
      }

      instantiatedMaterials.Clear();
      instantiatedMaterials = null;
    }

    public override void Spawned() {
      
      Log.Info($"Player {Object.Id} spawned! {Object.InputAuthority} / {Token}");
      
      _nrb = GetComponent<NetworkRigidbody3D>();
      if (Object.HasStateAuthority && !Object.IsResume) {
        PlayerColor = Random.ColorHSV(0f, 1f, 1f, 1f, 1f, 1f);
      }
      OnChangeColor();
    }

    public void Collect(InteractableController interactable) {
      if (Object.HasStateAuthority) {
        Points += interactable.Size;

        Runner.PushHostMigrationSnapshot();
      }
    }

    void OnChangeColor() {
      for (int i = 0; i < instantiatedMaterials.Count; i++) {
        var c = instantiatedMaterials[i].color;
        c.r = PlayerColor.r;
        c.g = PlayerColor.g;
        c.b = PlayerColor.b;
        instantiatedMaterials[i].color = c;
      }
    }

    public override void FixedUpdateNetwork() {
      Vector3 direction = default;

      if (GetInput(out NetworkInputPrototype input)) {
        if (input.IsDown(NetworkInputPrototype.BUTTON_FORWARD)) {
          direction += transform.forward;
        }

        if (input.IsDown(NetworkInputPrototype.BUTTON_BACKWARD)) {
          direction -= transform.forward;
        }

        if (input.IsDown(NetworkInputPrototype.BUTTON_LEFT)) {
          direction -= transform.right;
        }

        if (input.IsDown(NetworkInputPrototype.BUTTON_RIGHT)) {
          direction += transform.right;
        }

        direction = direction.normalized;
      }

      if (_nrb && _nrb.Rigidbody.isKinematic == false) {
        _nrb.Rigidbody.AddForce(direction * Speed, ForceMode.Impulse);
      }

      if (transform.position.y < -1f) {
        _nrb.Rigidbody.velocity = Vector3.zero;
        _nrb.Rigidbody.angularVelocity = Vector3.zero;
        _nrb.Teleport(Vector3.up * 3f);
      }
    }
  }
}