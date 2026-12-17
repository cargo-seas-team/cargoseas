using UnityEngine;

/// <summary>
/// The part of a DockCrane you press E on to operate it. Needs a collider. Kept separate from the crane
/// so looking at the tower or boom doesn't offer the prompt.
/// </summary>
public class CraneConsole : MonoBehaviour, IInteractable
{
    [SerializeField] private DockCrane crane;

    private void Awake()
    {
        if (crane == null) crane = GetComponentInParent<DockCrane>();
    }

    public string Prompt => crane != null ? crane.ConsolePrompt : null;

    public void Interact(PlayerInteractor interactor)
    {
        if (crane != null) crane.TryOperate();
    }
}
