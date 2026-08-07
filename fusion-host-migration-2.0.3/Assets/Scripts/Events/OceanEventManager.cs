using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public class OceanEventManager : NetworkBehaviour
{
    public static OceanEventManager Instance;

    [Header("Voyage Settings")]
    [Range(0f, 1f)]
    public float dangerLevel = 0.5f; // set this when contract is accepted
    public Transform playerBoat;

    [Header("Event Pool")]
    [SerializeField] private List<OceanEvent> possibleEvents;
    [SerializeField] private float minTimeBetweenEvents = 30f;
    [SerializeField] private float maxTimeBetweenEvents = 90f;

    private bool voyageActive = false;
    private Coroutine eventLoop;

    public override void Spawned()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }
    
    /// <summary>
    /// Call this when the ship leaves port to start a voyage. This will start the event loop.
    /// </summary>
    /// <param name="danger"> The danger level of the voyage, between 0 and 1. Higher = more events. </param>
    public void BeginVoyage(float danger)
    {
        if(!HasStateAuthority) return;
        dangerLevel = danger;
        voyageActive = true;
        if (eventLoop != null) StopCoroutine(eventLoop);
        eventLoop = StartCoroutine(EventLoop());
    }

    /// <summary>
    /// Call this when the ship returns to port to end a voyage. This will stop the event loop.
    /// </summary>
    public void EndVoyage()
    {
        if(!HasStateAuthority) return;
        voyageActive = false;
        if (eventLoop != null) StopCoroutine(eventLoop);
    }

    /// <summary>
    /// Coroutine that runs while a voyage is active, picking and triggering events at intervals based on the danger level.
    /// </summary>
    /// <returns> IEnumerator for the coroutine. </returns>
    private IEnumerator EventLoop()
    {
        // Small delay at voyage start before first event fires
        yield return new WaitForSeconds(20f);

        while (voyageActive)
        {
            OceanEvent picked = PickEvent();
            if (picked != null)
                picked.TriggerEvent(this, playerBoat);

            // Higher danger = shorter wait between events
            float wait = Mathf.Lerp(maxTimeBetweenEvents, minTimeBetweenEvents, dangerLevel);
            wait += Random.Range(-10f, 10f);
            yield return new WaitForSeconds(Mathf.Max(10f, wait));
        }
    }

    /// <summary>
    /// Picks a random event from the list of possible events, weighted by their weight and filtered by the current danger level. 
    /// Returns null if no events are eligible.
    /// </summary>
    /// <returns> The picked OceanEvent, or null if none are eligible. </returns>
    private OceanEvent PickEvent()
    {
        // Filter to events that can fire at the current danger level,
        // then do a weighted random pick so rare events stay rare.
        List<OceanEvent> eligible = new List<OceanEvent>();
        float totalWeight = 0f;

        foreach (var e in possibleEvents)
        {
            if (dangerLevel >= e.minDangerLevel)
            {
                eligible.Add(e);
                totalWeight += e.weight;
            }
        }
        if (eligible.Count == 0) return null;

        float roll = Random.Range(0f, totalWeight);
        float running = 0f;
        foreach (var e in eligible)
        {
            running += e.weight;
            if (roll <= running) return e;
        }
        return eligible[eligible.Count - 1];
    }

    // Quick test key — press E in Play mode to force a random event
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E) && possibleEvents.Count > 0)
        {
            OceanEvent e = PickEvent();
            if (e != null) e.TriggerEvent(this, playerBoat);
        }
    }
}
