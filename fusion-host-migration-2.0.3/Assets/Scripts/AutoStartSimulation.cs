using UnityEngine;
using Fusion.Samples.HostMigration; // needed for GameState enum

public class AutoStartSimulation : MonoBehaviour
{
    void Start()
    {
        // Triggers the exact same flow as pressing the play button in OnGUI.
        // ChangeGameState → Run_StartGame → StartSimulation → Spawned() fires on all NetworkBehaviours.
        GameController.Instance.ChangeGameState(GameState.StartAuto);
    }
}