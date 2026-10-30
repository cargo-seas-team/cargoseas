using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Temporary Host / Join menu for testing over Unity Transport (LAN, Tailscale, or two editors on one PC).
/// Gets replaced by Steam lobbies later.
///
/// Lives in the Bootstrap scene. Hosting loads the Core scene for everyone through NGO's scene
/// manager; joining makes NGO load whatever scenes the host has. While in a session, SessionHUD
/// (in Core) takes over, and sends everyone back here when the session ends.
/// </summary>
public class NetworkLauncher : MonoBehaviour
{
    /// <summary>Set by SessionHUD before returning here, so the menu can say why (e.g. "Host left").</summary>
    public static string CarriedStatus;

    [SerializeField] private string address = "127.0.0.1";
    [SerializeField] private ushort port = 7777;
    [Tooltip("Scene loaded for everyone when you host. Must be in Build Settings.")]
    [SerializeField] private string coreScene = "Core";

    private NetworkManager nm;
    private string status = "";
    private Rect panel => new Rect(Screen.width - 230, 10, 220, 200);

    private void Start()
    {
        nm = NetworkManager.Singleton;
        if (nm == null)
        {
            Debug.LogError("NetworkLauncher: no NetworkManager. Is the Bootstrap scene first in Build Settings?");
            return;
        }
        nm.OnClientDisconnectCallback += HandleDisconnected;

        if (CarriedStatus != null)
        {
            status = CarriedStatus;
            CarriedStatus = null;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    private void OnDestroy()
    {
        if (nm != null) nm.OnClientDisconnectCallback -= HandleDisconnected;
    }

    private UnityTransport Transport => nm.GetComponent<UnityTransport>();

    /// <summary>
    /// Start hosting a game. Listens on the given port, and loads the core scene for everyone.
    /// </summary>
    private void StartHost()
    {
        // Listen on every network interface so other PCs on the LAN can join too.
        Transport.SetConnectionData(address, port, "0.0.0.0");
        if (!nm.StartHost())
        {
            status = "Failed to start host (port in use?)";
            return;
        }

        SceneEventProgressStatus load = nm.SceneManager.LoadScene(coreScene, LoadSceneMode.Single);
        if (load != SceneEventProgressStatus.Started)
        {
            status = $"Couldn't load '{coreScene}': {load}. Is it in Build Settings?";
            nm.Shutdown();
        }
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
    /// Called when a client disconnects. If we were trying to connect, show an error message.
    /// </summary>
    /// <param name="clientId"> The id of the client that disconnected.</param>
    private void HandleDisconnected(ulong clientId)
    {
        if (!nm.IsServer) status = "Couldn't connect (is the host running?)";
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
        else if (GUILayout.Button("Cancel"))
        {
            nm.Shutdown();
            status = "";
        }

        if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
        GUILayout.EndArea();
    }
}

