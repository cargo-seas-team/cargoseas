using UnityEngine;

/// <summary>
/// A fire on deck left by a lightning strike. Drains hull HP while it burns. Press E to put it out.
/// Created at runtime by LightningHazard; you don't place these by hand.
/// </summary>
public class BoatFire : MonoBehaviour, IInteractable
{
    private BoatHealth health;
    private float damagePerSecond;

    public static BoatFire Spawn(Boat boat, Vector3 localDeckPos, BoatHealth health, float damagePerSecond)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Fire";
        go.transform.SetParent(boat.transform, false);
        go.transform.localPosition = localDeckPos + Vector3.up * 0.3f;
        go.transform.localScale = Vector3.one * 0.6f;
        go.GetComponent<Renderer>().material.color = new Color(1f, 0.45f, 0f);

        BoatFire fire = go.AddComponent<BoatFire>();
        fire.health = health;
        fire.damagePerSecond = damagePerSecond;
        return fire;
    }

    public string Prompt => "Put out fire";

    public void Interact(PlayerInteractor interactor) => Destroy(gameObject);

    private void Update()
    {
        if (health == null) return;
        if (RunManager.I != null && RunManager.I.State == RunState.Sailing)
            health.Damage(damagePerSecond * Time.deltaTime);

        // Cheap flicker so it reads as fire rather than a crate.
        float s = 0.6f + Mathf.Sin(Time.time * 12f + GetInstanceID()) * 0.06f;
        transform.localScale = new Vector3(0.6f, s, 0.6f);
    }
}