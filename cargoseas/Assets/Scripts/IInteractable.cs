/// <summary>
/// Anything the player can press E on. Needs a Collider on the same GameObject (or a parent).
/// </summary>
public interface IInteractable
{
    /// <summary>
    /// The prompt to show when the player is close enough to interact with it.
    /// </summary>
    string Prompt { get; }

    /// <summary>
    /// Called when the player presses E on this object.
    /// </summary>
    /// <param name="interactor"> The PlayerInteractor that is interacting with this object.</param>
    void Interact(PlayerInteractor interactor);
}