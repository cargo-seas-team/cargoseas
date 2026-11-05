using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The NetworkManager survives scene loads. When the scene is reloaded (after leaving a session),
/// the scene's own copy of the NetworkManager would be a second one. This removes that copy.
/// </summary>
[DefaultExecutionOrder(-1000)] // before NetworkManager's own Awake/OnEnable
public class NetworkManagerGuard : MonoBehaviour
{
    private void Awake()
    {
        NetworkManager mine = GetComponent<NetworkManager>();
        if (NetworkManager.Singleton != null && NetworkManager.Singleton != mine)
        {
            gameObject.SetActive(false); // stop the duplicate's other components from starting up
            Destroy(gameObject);
        }
    }
}