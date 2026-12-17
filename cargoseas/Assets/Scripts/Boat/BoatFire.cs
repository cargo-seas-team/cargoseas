using UnityEngine;

/// <summary>
/// A fire on deck left by a lightning strike. Drains hull HP while it burns. Press E to put it out.
/// Created at runtime by LightningHazard on every machine;
///
/// Networking: every machine has its own copy (same id). Only the host's copy actually deals damage
/// (BoatHealth ignores damage on clients). Putting it out asks the host, which removes it everywhere.
/// </summary>
public class BoatFire : MonoBehaviour, IInteractable
{
    private BoatHealth health;
    private float damagePerSecond;
    private LightningHazard owner;
    private int id;
    private bool requested;
    private const float BaseSize = 1.2f;


    /// <summary>
    /// Spawns a fire on the given boat at the given local position. 
    /// The fire will damage the given health component at the given rate.
    /// </summary>
    /// <param name="boat"> The boat to spawn the fire on.</param>
    /// <param name="localDeckPos"> The local position on the boat's deck to spawn the fire at.</param>
    /// <param name="health"> The health component to damage while the fire is burning.</param>
    /// <param name="damagePerSecond"> The amount of damage to deal per second while the fire is burning.</param>
    /// <param name="owner"> The LightningHazard that spawned this fire. Used to request putting it out.</param>
    /// <param name="id"> The unique id of this fire. Used to identify it when requesting to put it out.</param>
    /// <returns> The BoatFire component on the newly spawned fire.</returns>
    public static BoatFire Spawn(Boat boat, Vector3 localDeckPos, BoatHealth health, float damagePerSecond,
                                 LightningHazard owner, int id)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = $"Fire {id}";
        go.transform.SetParent(boat.transform, false);
        go.transform.localPosition = localDeckPos + Vector3.up * BaseSize * 0.5f;
        go.transform.localScale = Vector3.one * BaseSize;
        go.GetComponent<Renderer>().material.color = new Color(1f, 0.45f, 0f);

        // A glow, so fires are easy to spot across a big deck in a dark storm.
        Light glow = go.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.1f);
        glow.range = 8f;
        glow.intensity = 2.5f;

        BoatFire fire = go.AddComponent<BoatFire>();
        fire.health = health;
        fire.damagePerSecond = damagePerSecond;
        fire.owner = owner;
        fire.id = id;
        return fire;
    }

    public string Prompt => requested ? null : "Put out fire";

    public void Interact(PlayerInteractor interactor)
    {
        if (requested || owner == null) return;
        requested = true;
        owner.RequestPutOut(id);
    }

    private void Update()
    {
        if (health == null) return;
        if (RunManager.I != null && RunManager.I.State == RunState.Sailing)
            health.Damage(damagePerSecond * Time.deltaTime);

        // Cheap flicker so it reads as fire rather than a crate.
        float s = BaseSize + Mathf.Sin(Time.time * 12f + GetInstanceID()) * BaseSize * 0.1f;
        transform.localScale = new Vector3(BaseSize, s, BaseSize);
    }
}