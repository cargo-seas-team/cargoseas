using UnityEngine;

namespace Fusion.Samples.HostMigration {
  public class GoalController : NetworkBehaviour {
    public override void Spawned() {
      // Do not Randomize the Goal Object if it is from a Resume State
      // This happens when the Host Migrates, and this is in fact a re-created Network Object
      if (Object.HasStateAuthority && Object.IsResume == false) {
        Randomize();
      }
    }

    /// <summary>
    /// Randomize the Goal Position
    /// </summary>
    private void Randomize() {
      if (Object.HasStateAuthority == false) return;

      var newPos = Random.onUnitSphere * 20;
      newPos.y = 0;

      transform.position = newPos;
    }

    /// <summary>
    /// Check if any interactable touches the goal
    /// </summary>
    /// <param name="other"></param>
    private void OnTriggerStay(Collider other) {
      if (Object != null && Object.HasStateAuthority && other.isTrigger == false && other.TryGetComponent<InteractableController>(out var interactable)) {
        if (interactable.NearbyPlayer != null) {
          interactable.NearbyPlayer.Collect(interactable);
          Randomize();
        }

        interactable.Randomize();
      }
    }
  }
}