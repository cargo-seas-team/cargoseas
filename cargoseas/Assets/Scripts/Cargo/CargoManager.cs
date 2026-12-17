using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Ties cargo to the run (host decides, everyone sees the HUD):
///   - Contract accepted: its containers appear in the origin island's CargoYard.
///   - Leaving port: anything not loaded is left behind (despawned).
///   - At sea: hull damage wears the cargo down, and big hits can shake a container's lashing loose.
///   - Arrival: pay = contract payout x (total condition of the cargo aboard / containers in the contract).
///     Delivered containers are then unloaded (despawned for now; crane unloading can come later).
///   - Run failed: all cargo is lost.
/// Put on the RunManager object (it has a NetworkObject).
/// </summary>
public class CargoManager : NetworkBehaviour
{
    public static CargoManager I { get; private set; }

    [Tooltip("The container prefab (Cargo Seas > Create Container Prefab makes it and registers it).")]
    [SerializeField] private CargoContainer containerPrefab;
    [SerializeField] private BoatHealth boatHealth;

    [Header("Damage at sea")]
    [Tooltip("Condition lost by EVERY container aboard per point of hull damage. 0.004 = 100 hull damage ruins 40% of each.")]
    [SerializeField] private float conditionPerHullDamage = 0.004f;
    [Tooltip("Every this much hull damage, roll for a container's lashing to come loose.")]
    [SerializeField] private float unlashEveryDamage = 15f;
    [Tooltip("Chance that a roll shakes a container loose.")]
    [SerializeField, Range(0f, 1f)] private float unlashChance = 0.4f;
    [Tooltip("Seconds the crew has to re-lash a loose container before it goes overboard.")]
    [SerializeField] private float secondsToLash = 20f;

    private float damageSinceRoll;

    private void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        I = this;
        if (boatHealth == null) boatHealth = FindObjectOfType<BoatHealth>();
    }

    public override void OnDestroy()
    {
        if (RunManager.I != null)
        {
            RunManager.I.OnContractAccepted -= HandleContractAccepted;
            RunManager.I.OnRunFailed -= HandleRunFailed;
        }
        if (boatHealth != null) boatHealth.OnDamaged -= HandleHullDamaged;
        if (I == this) I = null;
        base.OnDestroy();
    }

    private void Start()
    {
        if (RunManager.I != null)
        {
            RunManager.I.OnContractAccepted += HandleContractAccepted;
            RunManager.I.OnRunFailed += HandleRunFailed;
        }
        if (boatHealth != null) boatHealth.OnDamaged += HandleHullDamaged;
        if (containerPrefab == null) Debug.LogWarning("CargoManager: no container prefab. Run Cargo Seas > Create Container Prefab.");
    }

    public override void OnNetworkDespawn()
    {
        CargoContainer.All.Clear();
    }

    private void HandleContractAccepted(ContractDefinition c)
    {
        if (!IsServer || c == null || containerPrefab == null || c.Containers <= 0) return;

        CargoYard yard = CargoYard.Find(c.OriginDockId);
        if (yard == null)
        {
            Debug.LogWarning($"CargoManager: no CargoYard with id '{c.OriginDockId}' is loaded, so the cargo can't appear.");
            return;
        }

        for (int i = 0; i < c.Containers; i++)
        {
            yard.GetSpot(i, out Vector3 pos, out Quaternion rot);
            CargoContainer box = Instantiate(containerPrefab, pos, rot);
            box.name = $"Container {i + 1}";
            box.NetworkObject.Spawn(true);
        }
        Debug.Log($"{c.Containers} containers are waiting in the yard.");
    }

    private void HandleRunFailed(string reason)
    {
        if (IsServer) DespawnWhere(_ => true);
    }

    private void HandleHullDamaged(float amount)
    {
        if (!IsServer || RunManager.I == null || RunManager.I.State != RunState.Sailing) return;

        foreach (CargoContainer c in CargoContainer.All)
            if (c.Aboard) c.ServerDamage(amount * conditionPerHullDamage);

        damageSinceRoll += amount;
        while (damageSinceRoll >= unlashEveryDamage)
        {
            damageSinceRoll -= unlashEveryDamage;
            if (Random.value < unlashChance) UnlashRandom();
        }
    }

    /// <summary>
    /// Pick a random container aboard and shake its lashing loose (if any are aboard). 
    /// The crew has <see cref="secondsToLash"/> seconds to re-lash it before it goes overboard.
    /// </summary>
    private void UnlashRandom()
    {
        var lashed = new List<CargoContainer>();
        foreach (CargoContainer c in CargoContainer.All)
            if (c.State == CargoContainer.CargoState.Loaded) lashed.Add(c);
        if (lashed.Count == 0) return;
        CargoContainer pick = lashed[Random.Range(0, lashed.Count)];
        pick.ServerUnlash(secondsToLash);
        Debug.Log($"{pick.name}'s lashing came loose!");
    }

    /// <summary> How many containers are aboard right now (any machine). </summary>
    public int CountAboard() => CargoHold.I != null ? CargoHold.I.CountAboard() : 0;

    /// <summary>
    /// True while there's cargo waiting on the dock and none of it is loaded yet (any machine).
    /// If no containers exist at all (e.g. no CargoYard set up, or all dropped in the sea), the ship may leave.
    /// </summary>
    public bool BlocksDeparture()
    {
        RunManager run = RunManager.I;
        if (run == null || !run.HasContract || run.State != RunState.AtIsland || run.ActiveContract.Containers <= 0) return false;
        return CargoContainer.All.Count > 0 && CountAboard() == 0;
    }

    /// <summary>
    /// Server, on leaving port: despawn any containers still on the dock (not aboard). Reset the damage counter for unlash rolls.
    /// </summary>
    public void ServerLeavePort()
    {
        if (!IsServer) return;
        int left = DespawnWhere(c => !c.Aboard);
        if (left > 0) Debug.Log($"{left} container(s) were left behind on the dock.");
        damageSinceRoll = 0f;
    }

    /// <summary>
    /// Server, on arrival: calculate the payout based on how many containers were aboard and their average condition, then despawn all containers (unloaded at the destination).
    /// </summary>
    /// <param name="c">The contract definition.</param>
    /// <returns>The payout amount.</returns>
    public int ServerSettle(ContractDefinition c)
    {
        if (!IsServer || c == null) return 0;
        if (c.Containers <= 0) return c.Payout;

        float delivered = 0f;
        int count = 0;
        foreach (CargoContainer box in CargoContainer.All)
        {
            if (!box.Aboard) continue;
            delivered += box.Condition;
            count++;
        }
        float share = Mathf.Clamp01(delivered / c.Containers);
        int pay = Mathf.RoundToInt(c.Payout * share);
        Debug.Log($"Cargo delivered: {count}/{c.Containers}, average condition {(count > 0 ? delivered / count : 0f):P0}. Pay {pay} of {c.Payout}.");

        DespawnWhere(_ => true); // unloaded at the destination
        return pay;
    }

    /// <summary>
    /// Despawn all containers that match the given predicate. Returns how many were despawned.
    /// </summary>
    /// <param name="which">The predicate to test each container.</param>
    /// <returns>The number of containers despawned.</returns>
    private int DespawnWhere(System.Predicate<CargoContainer> which)
    {
        var doomed = new List<CargoContainer>();
        foreach (CargoContainer box in CargoContainer.All) if (which(box)) doomed.Add(box);
        foreach (CargoContainer box in doomed)
            if (box != null && box.IsSpawned) box.NetworkObject.Despawn(true);
        return doomed.Count;
    }

    private void OnGUI()
    {
        if (!IsSpawned || RunManager.I == null || !RunManager.I.HasContract) return;
        ContractDefinition c = RunManager.I.ActiveContract;
        if (c.Containers <= 0) return;

        int aboard = 0, loose = 0;
        float total = 0f;
        foreach (CargoContainer box in CargoContainer.All)
        {
            if (!box.Aboard) continue;
            aboard++;
            total += box.Condition;
            if (box.State == CargoContainer.CargoState.Unlashed) loose++;
        }
        string cond = aboard > 0 ? $", condition {total / aboard:P0}" : "";
        string warn = loose > 0 ? $"   {loose} LOOSE: re-lash!" : "";
        GUI.Box(new Rect(10, 116, 340, 24), $"Cargo aboard {aboard}/{c.Containers}{cond}{warn}");
    }
}
