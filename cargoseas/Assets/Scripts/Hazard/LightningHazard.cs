using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Storm voyage: every few seconds a red warning circle appears on deck, then lightning strikes it.
/// Each strike damages the hull and starts a fire that keeps burning until the player puts it out (E).
/// Anyone standing in the circle when it hits is stunned.
/// Put on an empty object "Lightning". Visuals are made at runtime, no prefabs needed.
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

    [Header("Deck area (boat-local)")]
    [SerializeField] private Vector2 deckHalfExtents = new Vector2(2f, 4.5f); // x = half width, y = half length
    [SerializeField] private float deckHeight = 2f;

    public override string DisplayName => "Lightning storm";

    private Boat boat;
    private BoatHealth health;
    private PlayerController player;
    private GameObject marker;
    private readonly List<BoatFire> fires = new List<BoatFire>();
    private float stunMessageUntil;

    public override void Begin(Boat b)
    {
        boat = b;
        health = b.GetComponent<BoatHealth>();
        player = FindObjectOfType<PlayerController>();
        gameObject.SetActive(true); // must be active before starting a coroutine
        StartCoroutine(StrikeLoop());
    }

    public override void End()
    {
        StopAllCoroutines();
        if (marker != null) Destroy(marker);
        foreach (BoatFire f in fires)
            if (f != null) Destroy(f.gameObject);
        fires.Clear();
        gameObject.SetActive(false);
    }

    private IEnumerator StrikeLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(strikeInterval.x, strikeInterval.y));

            Vector3 local = new Vector3(
                Random.Range(-deckHalfExtents.x, deckHalfExtents.x),
                deckHeight,
                Random.Range(-deckHalfExtents.y, deckHalfExtents.y));

            marker = MakeWarningMarker(local);
            yield return new WaitForSeconds(warningTime);
            if (marker != null) Destroy(marker);

            Vector3 world = boat.transform.TransformPoint(local);
            MakeFlash(world);

            if (player != null && FlatDistance(player.transform.position, world) < strikeRadius)
            {
                player.Stun(stunTime);
                stunMessageUntil = Time.time + stunTime;
            }

            health?.Damage(strikeDamage);
            if (!isActiveAndEnabled) yield break; // that strike sank the boat and ended the voyage

            fires.RemoveAll(f => f == null);
            if (fires.Count < maxFires)
                fires.Add(BoatFire.Spawn(boat, local, health, fireDamagePerSecond));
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