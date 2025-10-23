using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public class ObstacleController : NetworkBehaviour {
  [Networked, OnChangedRender(nameof(OnColorChanged))]
  public Color CurrentColor { get; set; }

  private readonly Color _color1 = Color.red;
  private readonly Color _color2 = Color.blue;

  public override void Spawned() {
    base.Spawned();
    OnColorChanged();
  }

  public override void FixedUpdateNetwork() {
    if (transform.position.y < -1f) {
      transform.position = Vector3.up * 3f;
    }
  }

  public void OnColorChanged() {
    GetComponentInChildren<MeshRenderer>().material.color = CurrentColor;
  }

  private void OnCollisionEnter(Collision collision) {
    if (Object && Object.HasStateAuthority && collision.gameObject.CompareTag("Player")) {
      CurrentColor = CurrentColor == _color1 ? _color2 : _color1;
    }
  }
}