using UnityEngine;

/// <summary>
/// Raycasts from the camera and lets the player press E on any IInteractable.
/// Put this on the Player (same object as PlayerController).
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float reach = 3f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private LayerMask interactMask = ~0; // everything by default

    private IInteractable current;

    private void Awake()
    {
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
    }

    private void Update()
    {
        current = FindTarget();

        if (current != null && Input.GetKeyDown(interactKey))
            current.Interact(this);
    }

    private IInteractable FindTarget()
    {
        if (playerCamera == null) return null;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, reach, interactMask, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<IInteractable>();

        return null;
    }

    // Placeholder prompt + crosshair. Replace with real UI later.
    private void OnGUI()
    {
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        GUI.Label(new Rect(cx - 5, cy - 10, 20, 20), "+");

        string prompt = current?.Prompt;
        if (!string.IsNullOrEmpty(prompt))
            GUI.Label(new Rect(cx - 150, cy + 20, 300, 30), $"[{interactKey}] {prompt}",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 });
    }
}