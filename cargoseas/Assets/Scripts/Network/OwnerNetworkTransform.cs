using Unity.Netcode.Components;

/// <summary>
/// NetworkTransform where the OWNING client moves the object and everyone else follows.
/// Used for players: each player moves their own CharacterController locally (no input lag),
/// and the result is sent to the host and other clients.
/// </summary>
public class OwnerNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative() => false;
}
