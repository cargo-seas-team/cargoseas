using UnityEngine;

/// <summary>
/// Shows the current run state in the top-left corner. Debug only; delete when real UI exists.
/// Put it on the same GameObject as RunManager.
/// </summary>
public class RunDebugHUD : MonoBehaviour
{
    private void OnGUI()
    {
        if (RunManager.I == null) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
        GUI.Box(new Rect(10, 10, 260, 70),
            $" State: {RunManager.I.state}\n Contract: {(RunManager.I.hasContract ? "yes" : "no")}" +
            $"\n Coordinate: {(RunManager.I.coordinateReached ? "reached" : "not yet")}", style);
    }
}