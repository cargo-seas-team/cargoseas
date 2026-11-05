using UnityEngine;

/// <summary>
/// One delivery job, as an asset: start at a dock, (optionally) pass through a target coordinate,
/// deliver to another dock. Create with Assets > Create > Cargo Seas > Contract.
///
/// Docks and targets are named by id (the Id field on DockZone / TargetCoordinate) because they
/// live in different scenes, and Unity can't save a reference from one scene to another.
/// </summary>
[CreateAssetMenu(menuName = "Cargo Seas/Contract", fileName = "Contract_")]
public class ContractDefinition : ScriptableObject
{
    [SerializeField] private string displayName = "Deliver cargo";
    [SerializeField] private int payout = 100;

    [Header("Route (ids)")]
    [Tooltip("DockZone id where the voyage starts. If the run fails, players respawn there.")]
    [SerializeField] private string originDockId = "start";
    [Tooltip("TargetCoordinate id the boat must pass through. Leave empty for none.")]
    [SerializeField] private string targetId = "";
    [Tooltip("DockZone id to deliver to.")]
    [SerializeField] private string destinationDockId = "end";

    public string Name => displayName;
    public int Payout => payout;
    public string OriginDockId => originDockId;
    public string TargetId => targetId;
    public string DestinationDockId => destinationDockId;
    public bool HasTarget => !string.IsNullOrEmpty(targetId);
}