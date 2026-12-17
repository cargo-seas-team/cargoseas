using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Storm voyage: every few seconds a red warning circle appears on deck, then lightning strikes it.
/// Each strike damages the hull and starts a fire that keeps burning until a player puts it out (E).
/// Anyone standing in the circle when it hits is stunned.
///
/// Networking: the host picks when and where strikes land and tells everyone with ClientRpcs
/// (warning -> strike -> fire). Each machine stuns only its own player. Fires have ids so a player
/// on any machine can put one out: the request goes to the host, which tells everyone to remove it.
/// </summary>
public class LightningHazard : Hazard
{
    [Header("Timing")]
    [SerializeField] private Vector2 strikeInterval = new Vector2(4f, 8f);
    [SerializeField] private float warningTime = 1.5f;

    [Header("Effect")]
    [SerializeField] private float strikeRadius = 1.5f;
    [SerializeField] private float strikeDamage = 10f;
    [SerializeField] private float stunTime = 2f;
    [SerializeField] private int maxFires = 4;
    [SerializeField] private float fireDamagePerSecond = 2f;

    [Header("Weather")]
    [Tooltip("Seconds for the sky to turn stormy when this hazard starts.")]
    [SerializeField] private float stormFadeIn = 6f;
    [Tooltip("Seconds for the sky to clear when it ends.")]
    [SerializeField] private float stormFadeOut = 10f;

    [Header("Where it strikes")]
    [Tooltip("Strikes land on the ship's surfaces inside the deck trigger, found by casting down onto the ship. " +
         "Surfaces higher than this (boat-local Y), like the bridge roof, are skipped: nobody could reach a fire there.")]
    [SerializeField] private float maxStrikeHeight = 12f;

    [Header("Deck area (boat-local)")]
    [SerializeField] private Vector2 deckHalfExtents = new Vector2(2f, 4.5f); // x = half width, y = half length
    [SerializeField] private float deckHeight = 2f;

    public override string DisplayName => "Lightning storm";

    private Boat boat;
    private BoatHealth health;
    private bool running; // every machine: between Begin and End (ignore late RPCs)
    private GameObject marker;
    private readonly Dictionary<int, BoatFire> fires = new Dictionary<int, BoatFire>();
    private int nextFireId; // host only
    private float stunMessageUntil;

    public override void Begin(Boat b)
    {
        boat = b;
        health = b.GetComponent<BoatHealth>();
        running = true;
        if (IsServer)
        {
            StartCoroutine(StrikeLoop());
            if (WeatherManager.I != null) WeatherManager.I.TransitionToWeather(WeatherState.Storm, stormFadeIn);
        }
    }

    public override void End()
    {
        if(running && IsServer && WeatherManager.I != null) 
            WeatherManager.I.TransitionToWeather(WeatherState.Calm, stormFadeOut);

        running = false;
        StopAllCoroutines();
        if (marker != null) Destroy(marker);
        foreach (BoatFire f in fires.Values)
            if (f != null) Destroy(f.gameObject);
        fires.Clear();
    }

    /// <summary>
    /// Coroutine on the host that picks random points on deck, warns everyone, then strikes and spawns fires.
    /// </summary>
    /// <returns> IEnumerator for the coroutine.</returns>
    private IEnumerator StrikeLoop()
    {
        while (running)
        {
            yield return new WaitForSeconds(Random.Range(strikeInterval.x, strikeInterval.y));

            if (!TryPickStrikePoint(out Vector3 local)) continue; // nowhere sensible this time (e.g. cargo everywhere)

            WarnClientRpc(local);
            yield return new WaitForSeconds(warningTime);

            StrikeClientRpc(local);
            health?.Damage(strikeDamage);
            if (!running) yield break; // that strike sank the boat and ended the voyage

            if (CountFires() < maxFires)
                SpawnFireClientRpc(nextFireId++, local);
        }
    }

    /// <summary>
    /// Host: a random spot on a walkable surface of the ship (boat-local), by casting straight down
    /// at random points over the deck area. Works for any ship model, no numbers to keep in sync.
    /// </summary>
    private bool TryPickStrikePoint(out Vector3 local)
    {
        Bounds deck = boat.LocalDeckBounds;
        Transform t = boat.transform;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            var above = new Vector3(Random.Range(deck.min.x, deck.max.x), deck.max.y + 1f, Random.Range(deck.min.z, deck.max.z));
            if (!Physics.Raycast(t.TransformPoint(above), -t.up, out RaycastHit hit, deck.size.y + 5f, ~0, QueryTriggerInteraction.Ignore))
                continue; // missed the ship (e.g. past the pointed bow)
            if (!hit.collider.transform.IsChildOf(t)) continue; // hit cargo or a player first
            if (Vector3.Dot(hit.normal, t.up) < 0.8f) continue; // a wall or railing edge, not a floor

            local = t.InverseTransformPoint(hit.point);
            if (local.y <= maxStrikeHeight) return true;
        }
        local = default;
        return false;
    }

    /// <summary>
    /// ClientRpc called by the host to warn everyone that lightning is about to strike a given point on deck.
    /// </summary>
    /// <param name="local"> The point on deck (boat-local) where lightning will strike.</param>
    [ClientRpc]
    private void WarnClientRpc(Vector3 local)
    {
        if (!running || boat == null) return;
        if (marker != null) Destroy(marker);
        marker = MakeWarningMarker(local);
    }

    /// <summary>
    /// ClientRpc called by the host to tell everyone that lightning has struck a given point on deck.
    /// </summary>
    /// <param name="local"> The point on deck (boat-local) where lightning struck.</param>
    [ClientRpc]
    private void StrikeClientRpc(Vector3 local)
    {
        if (!running || boat == null) return;
        if (marker != null) Destroy(marker);

        Vector3 world = boat.transform.TransformPoint(local);
        if(WeatherManager.I != null) WeatherManager.I.PlayStrikeLocal(world);
        else MakeFlash(world);

        // Each machine checks only its own player.
        PlayerController me = PlayerController.Local;
        if (me != null && FlatDistance(me.transform.position, world) < strikeRadius)
        {
            me.Stun(stunTime);
            stunMessageUntil = Time.time + stunTime;
        }
    }

    /// <summary>
    /// ClientRpc called by the host to tell everyone to spawn a fire at a given point on deck.
    /// </summary>
    /// <param name="fireId"> The id of the fire to spawn. Used to identify it later when a player puts it out.</param>
    /// <param name="local"> The point on deck (boat-local) where the fire should be spawned.</param>
    [ClientRpc]
    private void SpawnFireClientRpc(int fireId, Vector3 local)
    {
        if (!running || boat == null) return;
        fires[fireId] = BoatFire.Spawn(boat, local, health, fireDamagePerSecond, this, fireId);
    }

    /// <summary>
    /// Counts the number of active fires on deck. Used to limit the number of fires spawned.
    /// </summary>
    /// <returns> The number of active fires on deck.</returns>
    private int CountFires()
    {
        int n = 0;
        foreach (BoatFire f in fires.Values) if (f != null) n++;
        return n;
    }

    /// <summary>
    /// Called by a player on any machine to request that the host put out a fire. 
    /// The host will then tell everyone to remove it.
    /// </summary>
    /// <param name="fireId"> The id of the fire to put out.</param>
    public void RequestPutOut(int fireId) => PutOutServerRpc(fireId);

    /// <summary>
    /// ServerRpc called by a player on any machine to request that the host put out a fire.
    /// </summary>
    /// <param name="fireId"> The id of the fire to put out.</param>
    [ServerRpc(RequireOwnership = false)]
    private void PutOutServerRpc(int fireId)
    {
        if (fires.ContainsKey(fireId)) FireOutClientRpc(fireId); // ignore if someone already put it out
    }

    /// <summary>
    /// ClientRpc called by the host to tell everyone to remove a fire from deck.
    /// </summary>
    /// <param name="fireId"> The id of the fire to remove.</param>
    [ClientRpc]
    private void FireOutClientRpc(int fireId)
    {
        if (fires.TryGetValue(fireId, out BoatFire f))
        {
            if (f != null) Destroy(f.gameObject);
            fires.Remove(fireId);
        }
    }

    private GameObject MakeWarningMarker(Vector3 local)
    {
        GameObject m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        m.name = "LightningWarning";
        Destroy(m.GetComponent<Collider>());
        m.transform.SetParent(boat.transform, false); // rides along with the boat
        m.transform.localPosition = local + Vector3.up * 0.03f;
        m.transform.localScale = new Vector3(strikeRadius * 2f, 0.02f, strikeRadius * 2f);
        m.GetComponent<Renderer>().material.color = new Color(1f, 0.1f, 0.1f);
        return m;
    }

    private static void MakeFlash(Vector3 world)
    {
        GameObject bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bolt.name = "LightningBolt";
        Destroy(bolt.GetComponent<Collider>());
        bolt.transform.position = world + Vector3.up * 15f;
        bolt.transform.localScale = new Vector3(0.3f, 15f, 0.3f);
        bolt.GetComponent<Renderer>().material.color = new Color(1f, 1f, 0.6f);

        Light light = bolt.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 30f;
        light.intensity = 8f;

        Destroy(bolt, 0.15f);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void OnGUI()
    {
        if (Time.time >= stunMessageUntil) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 150, 50, 300, 36), "Struck by lightning!", style);
    }
}