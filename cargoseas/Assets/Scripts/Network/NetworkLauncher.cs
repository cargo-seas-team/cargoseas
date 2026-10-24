using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Temporary Host / Join screen for testing over Unity Transport (LAN or two editors on one PC).
/// </summary>
public class NetworkLauncher : MonoBehaviour
{
    [SerializeField] private string address = "127.0.0.1";
    [SerializeField] private ushort port = 7777;
    [Tooltip("A plain scene camera to look through before you have a player. Switched off once you spawn.")]
    [SerializeField] private GameObject lobbyCamera;

    // Survives the reload so you can still see why you were sent back (e.g. "Host left").
    private static string carriedStatus;

    private NetworkManager nm;
    private string status = "";
    private bool wasInSession;
    private bool reloading;

    private Rect panel => new Rect(Screen.width - 230, 10, 220, 200);

    private void Start()
    {
        nm = NetworkManager.Singleton;
        if (nm == null)
        {
            Debug.LogError("NetworkLauncher: no NetworkManager in the scene.");
            return;
        }
        nm.OnClientConnectedCallback += HandleConnected;
        nm.OnClientDisconnectCallback += HandleDisconnected;

        if (carriedStatus != null)
        {
            status = carriedStatus;
            carriedStatus = null;
        }
    }
    private void OnDestroy()
    {
        if (nm == null) return;
        nm.OnClientConnectedCallback -= HandleConnected;
        nm.OnClientDisconnectCallback -= HandleDisconnected;
    }

    /// <summary>
    /// Register callbacks for client connect / disconnect events.
    /// </summary>
    private void OnEnable()
    {
        if (nm == null) return;
        nm.OnClientConnectedCallback += HandleConnected;
        nm.OnClientDisconnectCallback += HandleDisconnected;
    }

    /// <summary>
    /// Unregister callbacks for client connect / disconnect events.
    /// </summary>
    private void OnDisable()
    {
        if (nm == null) return;
        nm.OnClientConnectedCallback -= HandleConnected;
        nm.OnClientDisconnectCallback -= HandleDisconnected;
    }

    private void Update()
    {
        // IMGUI rects are measured from the top, Input.mousePosition from the bottom.
        Vector2 mouse = Input.mousePosition;
        PlayerController.BlockCursorRelock = panel.Contains(new Vector2(mouse.x, Screen.height - mouse.y));

        // Look through the lobby camera only while we don't have our own player.
        if (lobbyCamera != null)
        {
            bool wantLobby = PlayerController.Local == null;
            if (lobbyCamera.activeSelf != wantLobby) lobbyCamera.SetActive(wantLobby);
        }

        if (nm == null) return;

        // Session ended (for whatever reason) and NGO has finished shutting down -> start fresh.
        if (nm.IsListening) wasInSession = true;
        else if (wasInSession && !nm.ShutdownInProgress && !reloading)
        {
            reloading = true;
            carriedStatus = status;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private UnityTransport Transport => nm.GetComponent<UnityTransport>();

    /// <summary>
    /// Start hosting a game. Listens on all network interfaces so other PCs on the LAN can join.
    /// </summary>
    private void StartHost()
    {
        // Listen on every network interface so other PCs on the LAN can join too.
        Transport.SetConnectionData(address, port, "0.0.0.0");
        status = nm.StartHost() ? "Hosting" : "Failed to start host (port in use?)";
    }

    /// <summary>
    /// Start joining a game. Connects to the given address and port.
    /// </summary>
    private void StartClient()
    {
        Transport.SetConnectionData(address, port);
        status = nm.StartClient() ? $"Connecting to {address}:{port}..." : "Failed to start client";
    }

    /// <summary>
    /// Called when a client connects to the server. Updates the status message.
    /// </summary>
    /// <param name="clientId"> The client id of the connected client.</param>
    private void HandleConnected(ulong clientId)
    {
        if (nm.IsServer) status = $"Hosting. Client {clientId} joined.";
        else if (clientId == nm.LocalClientId) status = $"Connected as client {clientId}";
    }

    /// <summary>
    /// Called when a client disconnects from the server. Updates the status message.
    /// </summary>
    /// <param name="clientId"> The client id of the disconnected client.</param>
    private void HandleDisconnected(ulong clientId)
    {
        if (nm.IsServer) status = $"Hosting. Client {clientId} left.";
        else status = "Disconnected (is the host running?)";
    }

    private void OnGUI()
    {
        if (nm == null) return;

        GUILayout.BeginArea(panel, GUI.skin.box);

        if (!nm.IsClient && !nm.IsServer)
        {
            GUILayout.Label("Address");
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Host")) StartHost();
            if (GUILayout.Button("Join")) StartClient();
        }

        else
        {
            string role = nm.IsHost ? "Host" : nm.IsServer ? "Server" : "Client";
            GUILayout.Label($"{role}  |  id {nm.LocalClientId}");
            if (nm.IsServer) GUILayout.Label($"Players: {nm.ConnectedClientsIds.Count}");
            if (GUILayout.Button("Leave")) nm.Shutdown();
        }

        if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
        GUILayout.EndArea();
    }
}

