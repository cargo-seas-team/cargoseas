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
    [Tooltip("0 = safe, 1 = deadly. Gates which hazards and ocean events can roll, and how often events fire.")]
    [SerializeField, Range(0f, 1f)] private float danger = 0.5f;
    [Tooltip("Shipping containers to load at the origin. Pay scales with how many arrive and their condition. 0 = no cargo (pays in full).")]
    [SerializeField, Min(0)] private int containers = 6;

    [Header("Route (ids)")]
    [Tooltip("DockZone id where the voyage starts. If the run fails, players respawn there.")]
    [SerializeField] private string originDockId = "start";
    [Tooltip("TargetCoordinate id the boat must pass through. Leave empty for none.")]
    [SerializeField] private string targetId = "";
    [Tooltip("DockZone id to deliver to.")]
    [SerializeField] private string destinationDockId = "end";

    public string Name => displayName;
    public int Payout => payout;
    public float Danger => danger;
    public int Containers => containers;
    public string OriginDockId => originDockId;
    public string TargetId => targetId;
    public string DestinationDockId => destinationDockId;
    public bool HasTarget => !string.IsNullOrEmpty(targetId);
}