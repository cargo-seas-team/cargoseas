/// <summary>
/// Anything the player can press E on. Needs a Collider on the same GameObject (or a parent).
/// </summary>
public interface IInteractable
{
    /// <summary>Text shown when the player looks at it, e.g. "Accept contract". Return null to hide.</summary>
    string Prompt { get; }

    /// <summary>Called when the player presses the interact key while looking at it.</summary>
    void Interact(PlayerInteractor interactor);
}