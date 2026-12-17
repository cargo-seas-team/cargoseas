using UnityEditor;
using UnityEngine;

/// <summary>
/// Cargo Seas > Build Greybox Dock Crane. Select an empty on the dock (in an island scene) first;
/// the crane is built there. The building itself is in CargoBuilder.
/// </summary>
public class DockCraneWizard : ScriptableWizard
{
    [Tooltip("Height of the boom above the dock. The hook can rise to about 3 m below it.")]
    public float towerHeight = 24f;
    public float minReach = 6f;
    [Tooltip("Must reach the far side of the ship's container slots from where the crane stands.")]
    public float maxReach = 32f;

    [MenuItem("Cargo Seas/Build Greybox Dock Crane")]
    private static void Open() => DisplayWizard<DockCraneWizard>("Build Greybox Dock Crane", "Build");

    private void OnWizardUpdate()
    {
        helpString = "Builds a crane at the selected object's position (put an empty on the dock and select it), " +
                     "in that object's scene. It belongs in an island scene, not Core.";
    }

    private void OnWizardCreate() => CargoBuilder.BuildCrane(towerHeight, minReach, maxReach);
}
