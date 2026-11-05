using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// In-session panel (role, player count, Leave), plus two jobs:
///  - shows a placeholder camera until your player has spawned;
///  - when the session ends for any reason (Leave, host left, connection lost), loads the Bootstrap
///    scene. Loading Bootstrap unloads Core and every island/ocean scene, so the next session
///    starts completely fresh.
///
/// Lives in the Core scene on its own GameObject.
/// </summary>
public class SessionHUD : MonoBehaviour
{
    [Tooltip("A plain camera in Core to look through until your player spawns.")]
    [SerializeField] private GameObject waitingCamera;
    [Tooltip("Build index of the Bootstrap scene.")]
    [SerializeField] private int bootstrapSceneIndex = 0;

    private NetworkManager nm;
    private string endReason;
    private bool leaving;
    private Rect panel => new Rect(Screen.width - 230, 10, 220, 110);

    private void Start()
    {
        nm = NetworkManager.Singleton;
        if (nm != null) nm.OnClientDisconnectCallback += HandleDisconnected;
    }

    private void OnDestroy()
    {
        if (nm != null) nm.OnClientDisconnectCallback -= HandleDisconnected;
    }

    /// <summary>
    /// Called when a client disconnects from the server. 
    /// If this is the local client, and we haven't already set an end reason, we set it to "Disconnected from the host".
    /// </summary>
    /// <param name="clientId"> The ID of the client that disconnected.</param>
    private void HandleDisconnected(ulong clientId)
    {
        // On a client this fires for ourselves when the host goes away.
        if (!nm.IsServer && clientId == nm.LocalClientId && endReason == null)
            endReason = "Disconnected from the host";
    }

    private void Update()
    {
        Vector2 mouse = Input.mousePosition;
        PlayerController.BlockCursorRelock = panel.Contains(new Vector2(mouse.x, Screen.height - mouse.y));

        // Show the waiting camera until our player has spawned.
        if (waitingCamera != null)
        {
            bool want = PlayerController.Local == null;
            if (waitingCamera.activeSelf != want) waitingCamera.SetActive(want);
        }

        // Session over and NGO done shutting down -> back to the menu.
        if (nm == null || leaving) return;
        if (!nm.IsListening && !nm.ShutdownInProgress)
        {
            leaving = true;
            NetworkLauncher.CarriedStatus = endReason ?? "Session ended";
            SceneManager.LoadScene(bootstrapSceneIndex);
        }
    }

    private void OnGUI()
    {
        if (nm == null || !nm.IsListening) return;

        GUILayout.BeginArea(panel, GUI.skin.box);
        string role = nm.IsHost ? "Host" : nm.IsServer ? "Server" : "Client";
        GUILayout.Label($"{role}  |  id {nm.LocalClientId}");
        if (nm.IsServer) GUILayout.Label($"Players: {nm.ConnectedClientsIds.Count}");
        if (GUILayout.Button("Leave"))
        {
            endReason = "Left the session";
            nm.Shutdown();
        }
        GUILayout.EndArea();
    }
}
