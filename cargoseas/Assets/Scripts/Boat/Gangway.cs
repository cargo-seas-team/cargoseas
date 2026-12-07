using UnityEngine;

/// <summary>
/// The boarding ramp from the dock up to the deck. Shown only while the ship is in port, so it never
/// sticks out into the ocean. Runs locally on every machine from already-synced state, so it needs no networking.
/// Built by Cargo Seas > Build Greybox Ship; for the real model, point Ramp at the gangway mesh.
/// </summary>
public class Gangway : MonoBehaviour
{
    [Tooltip("The ramp object (meshes + colliders) to show in port and hide at sea.")]
    [SerializeField] private GameObject ramp;

    private void Update()
    {
        if (ramp == null) return;

        // With scene changes, "in port" = the VoyageDirector has the ship at a dock.
        // Without them (e.g. the MVP scene), anything but sailing counts as in port.
        bool inPort = VoyageDirector.I != null
            ? !VoyageDirector.I.AtSea
            : RunManager.I == null || RunManager.I.State != RunState.Sailing;

        if (ramp.activeSelf != inPort) ramp.SetActive(inPort);
    }
}