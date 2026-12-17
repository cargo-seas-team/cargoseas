using UnityEngine;

/// <summary>
/// Debug readout of the run in the top-left corner, plus a "Delivered!" banner.
/// Delete when real UI exists. Put it on the same GameObject as RunManager.
/// </summary>
public class RunDebugHUD : MonoBehaviour
{
    private string banner;
    private float bannerUntil;

    private void Start()
    {
        if (RunManager.I != null) RunManager.I.OnContractCompleted += HandleCompleted;
    }

    private void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnContractCompleted -= HandleCompleted;
    }

    /// <summary>
    /// Shows a "Delivered!" banner for a few seconds when a contract is completed.
    /// </summary>
    /// <param name="c"> The contract that was completed.</param>
    private void HandleCompleted(ContractDefinition c)
    {
        int paid = RunManager.I != null ? RunManager.I.LastPayout : c.Payout;
        banner = paid < c.Payout ? $"Delivered! +${paid} of ${c.Payout}" : $"Delivered! +${paid}";

        bannerUntil = Time.time + 3f;
    }

    private void OnGUI()
    {
        RunManager run = RunManager.I;
        if (run == null) return;

        string contract = run.HasContract ? run.ActiveContract.Name : "none";
        string coord = !run.HasContract ? "-" : run.CoordinateReached ? "reached" : "not yet";

        var style = new GUIStyle(GUI.skin.box) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
        GUI.Box(new Rect(10, 10, 260, 76),
            $" State: {run.State}\n Money: ${run.Money}\n Contract: {contract}\n Coordinate: {coord}", style);

        if (Time.time < bannerUntil)
        {
            var big = new GUIStyle(GUI.skin.box) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2f - 180, Screen.height / 2f - 120, 360, 50), banner, big);
        }
    }
}