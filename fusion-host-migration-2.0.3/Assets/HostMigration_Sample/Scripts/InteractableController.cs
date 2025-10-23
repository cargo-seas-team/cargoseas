using UnityEngine;

namespace Fusion.Samples.HostMigration {
  /// <summary>
  /// Controller of all Interactable Spheres in the Game
  /// </summary>
  public class InteractableController : NetworkBehaviour {
    [Networked, OnChangedRender(nameof(OnColorChanged))] public Color Color { get; set; }
    [Networked, OnChangedRender(nameof(OnSizeChanged))] public float Size { get; set; }

    // Current Player which is attracting this Interactable
    public PlayerController NearbyPlayer;
    private readonly object _lock = new object();

    private Rigidbody _rb;
    private Material _material;

    private void Awake() {
      _rb = GetComponent<Rigidbody>();
      _material = GetComponentInChildren<MeshRenderer>().material;
    }

    public override void Spawned() {
      // Do not Randomize the Interactable Object if it is from a Resume State
      // This happens when the Host Migrates, and this is in fact a re-created Network Object
      if (Object.HasStateAuthority && Object.IsResume == false) {
        Randomize();
      }

      OnColorChanged();
      OnSizeChanged();
    }

    public override void FixedUpdateNetwork() {
      if (NearbyPlayer != null) {
        _rb.AddForce((NearbyPlayer.transform.position - transform.position) * 3);
      }

      if (transform.position.y < -1f) {
        Randomize();
      }
    }

    public void OnSizeChanged() {
      transform.localScale = Vector3.one * Size;
      _rb.mass = Size;
    }

    public void OnColorChanged() {
      _material.color = Color;
    }

    public void Randomize() {
      if (Object.HasStateAuthority) {
        Color = Random.ColorHSV(0, 1, 1, 1, 1, 1, 0.5f, 1);
        Size = Random.Range(0.5f, 2f);

        _rb.mass = Size;

        var newPos = Random.onUnitSphere * 15;
        newPos.y = 2;

        transform.position = newPos;
      }
    }

    private void OnTriggerStay(Collider other) {
      if (Object != null && Object.HasStateAuthority && other.TryGetComponent<PlayerController>(out var player) && NearbyPlayer == null) {
        lock (_lock) {
          NearbyPlayer = player;
        }
      }
    }

    private void OnTriggerExit(Collider other) {
      if (Object != null && Object.HasStateAuthority && other.TryGetComponent<PlayerController>(out var player) && NearbyPlayer == player) {
        lock (_lock) {
          NearbyPlayer = null;
        }
      }
    }
  }
}