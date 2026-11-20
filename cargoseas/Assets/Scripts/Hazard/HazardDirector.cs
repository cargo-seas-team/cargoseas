using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Runs everything that goes wrong on a voyage. Two layers:
///
/// 1. The HAZARD: one per voyage (shark, lightning, tornado...), picked when the boat sets sail,
///    weighted by each Hazard's Weight and filtered by the contract's danger. Stops on arrival/fail.
/// 2. OCEAN EVENTS (the old OceanEventManager): short events (rogue waves, squalls) that fire
///    repeatedly while sailing, also weighted and danger-gated. Higher danger = more often.
///
/// Networking: everything is decided on the host. The hazard index is a NetworkVariable, so every
/// machine starts/stops the same hazard (late joiners included). Events don't need their own
/// syncing: they call WaveManager / WeatherManager on the host, which sync themselves.
/// </summary>
public class HazardDirector : NetworkBehaviour
{
    [SerializeField] private Boat boat;
    [SerializeField] private Hazard[] hazards;

    [Header("Ocean events")]
    [SerializeField] private List<OceanEvent> possibleEvents = new List<OceanEvent>();
    [Tooltip("Quiet time at the start of a voyage before the first event.")]
    [SerializeField] private float firstEventDelay = 20f;
    [Tooltip("Gap between events at danger 1.")]
    [SerializeField] private float minTimeBetweenEvents = 30f;
    [Tooltip("Gap between events at danger 0.")]
    [SerializeField] private float maxTimeBetweenEvents = 90f;
    [Tooltip("Random +/- added to each gap.")]
    [SerializeField] private float eventJitter = 10f;
    [Tooltip("Danger used when there's no contract (e.g. testing).")]
    [SerializeField, Range(0f, 1f)] private float fallbackDanger = 0.5f;
    [Tooltip("How long the sky takes to clear after a voyage ends (arrived or failed). Purely visual: wind stops pushing the boat immediately.")]
    [SerializeField] private float calmAfterVoyageTime = 5f;

    private readonly NetworkVariable<int> activeIndex = new NetworkVariable<int>(-1);

    private Hazard active;
    private Coroutine eventLoop;
    private readonly List<Coroutine> runningEvents = new List<Coroutine>(); // host only

    /// <summary>
    /// Returns the danger level of the current contract, or fallbackDanger if there is no contract. 0-1
    /// </summary>
    public float DangerLevel
    {
        get
        {
            ContractDefinition c = RunManager.I != null ? RunManager.I.ActiveContract : null;
            return c != null ? c.Danger : fallbackDanger;
        }
    }

    private void Start()
    {
        if (boat == null) boat = FindObjectOfType<Boat>();
        foreach (Hazard h in hazards)
            if (h != null && h != active) h.End(); // everything starts switched off

        if (RunManager.I != null) RunManager.I.OnStateChanged += HandleStateChanged;
    }

    public override void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged -= HandleStateChanged;
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        activeIndex.OnValueChanged += HandleActiveChanged;
        Apply(activeIndex.Value); // joining mid-voyage: start whatever is already running
    }

    public override void OnNetworkDespawn()
    {
        activeIndex.OnValueChanged -= HandleActiveChanged;
        StopEvents();
        Apply(-1);
    }

    /// <summary>
    /// Called on all machines when the host rolls a new hazard or ends the voyage.
    /// </summary>
    /// <param name="state"> The new hazard index, or -1 if none.</param>
    private void HandleStateChanged(RunState state)
    {
        if (!IsServer) return;

        if (state == RunState.Sailing)
        {
            float danger = DangerLevel;
            int i = PickHazard(danger);
            Debug.Log(i >= 0
                ? $"Hazard this voyage: {hazards[i].DisplayName} (danger {danger:0.##})"
                : $"No hazard eligible at danger {danger:0.##}");
            activeIndex.Value = i;

            StopEvents();
            if(possibleEvents.Count > 0) eventLoop = StartCoroutine(EventLoop());
        }
        else
        {
            StopEvents();
            activeIndex.Value = -1;
            if (WeatherManager.I != null) WeatherManager.I.TransitionToWeather(WeatherState.Calm, calmAfterVoyageTime);
            if (WaveManager.I != null) WaveManager.I.ResetWaves();
        }
    }

    /// <summary>
    /// Called on all machines when the host rolls a new hazard or ends the voyage.
    /// </summary>
    /// <param name="previous"> The previous hazard index, or -1 if none.</param>
    /// <param name="current"> The new hazard index, or -1 if none.</param>
    private void HandleActiveChanged(int previous, int current) => Apply(current);

    /// <summary>
    /// Applies the hazard at the given index, stopping the previous one if any.
    /// </summary>
    /// <param name="index"> The index of the hazard to apply, or -1 to stop all hazards.</param>
    private void Apply(int index)
    {
        Hazard next = hazards != null && index >= 0 && index < hazards.Length ? hazards[index] : null;
        if (next == active) return;

        if (active != null) active.End();
        active = next;
        if (active != null) active.Begin(boat);
    }

    /// <summary>
    /// Picks a hazard index from the hazards array, weighted by each hazard's Weight and filtered by the current danger level. 
    /// Returns -1 if no hazards are eligible.
    /// </summary>
    /// <param name="danger"> The current danger level (0-1).</param>
    /// <returns> The index of the picked hazard, or -1 if none are eligible.</returns>
    private int PickHazard(float danger)
    {
        if (hazards == null) return -1;

        float total = 0f;
        foreach(Hazard h in hazards)
            if (Eligible(h, danger)) total += h.Weight;
        if(total <= 0f) return -1;

        float roll = Random.Range(0f, total);
        int last = -1;
        for(int i = 0; i < hazards.Length; i++)
        {
            Hazard h = hazards[i];
            if (!Eligible(h, danger)) continue;
            last = i;
            roll -= h.Weight;
            if (roll <= 0f) return i;
        }
        return last;
    }

    /// <summary>
    /// Returns true if the hazard is eligible to be picked at the given danger level.
    /// </summary>
    /// <param name="h"> The hazard to check.</param>
    /// <param name="danger"> The current danger level (0-1).</param>
    /// <returns> True if the hazard is eligible, false otherwise.</returns>
    private static bool Eligible(Hazard h, float danger) => h != null && h.Weight > 0f && danger >= h.MinDangerLevel;

    /// <summary>
    /// Picks an OceanEvent from the possibleEvents list, weighted by each event's weight and filtered by the current danger level.
    /// </summary>
    /// <param name="danger"> The current danger level (0-1).</param>
    /// <returns> The picked OceanEvent, or null if none are eligible.</returns>
    private OceanEvent PickEvent(float danger)
    {
        float total = 0f;
        foreach (OceanEvent e in possibleEvents)
            if (e != null && e.weight > 0f && danger >= e.minDangerLevel) total += e.weight;
        if (total <= 0f) return null;

        float roll = Random.Range(0f, total);
        OceanEvent last = null;
        foreach (OceanEvent e in possibleEvents)
        {
            if (e == null || e.weight <= 0f || danger < e.minDangerLevel) continue;
            last = e;
            roll -= e.weight;
            if (roll <= 0f) return e;
        }
        return last;
    }

    /// <summary>
    /// Coroutine that runs the ocean event loop. 
    /// Waits for firstEventDelay seconds, then repeatedly picks and triggers an event, 
    /// waiting a time based on the current danger level plus some random jitter. 
    /// Stops when the voyage ends or the hazard changes.
    /// </summary>
    /// <returns> IEnumerator for the coroutine.</returns>
    private IEnumerator EventLoop()
    {
        yield return new WaitForSeconds(firstEventDelay);

        while(RunManager.I != null && RunManager.I.State == RunState.Sailing)
        {
            float danger = DangerLevel;
            TriggerEvent(PickEvent(danger));
            
            float wait = Mathf.Lerp(maxTimeBetweenEvents, minTimeBetweenEvents, danger) + Random.Range(-eventJitter, eventJitter);
            yield return new WaitForSeconds(Mathf.Max(10f, wait));
        }
        eventLoop = null;
    }

    /// <summary>
    /// Triggers the given OceanEvent on the host, starting its coroutine and logging it. Does nothing on clients.
    /// </summary>
    /// <param name="e"> The OceanEvent to trigger.</param>
    private void TriggerEvent(OceanEvent e)
    {
        if (e == null || !IsServer) return;
        Debug.Log($"Ocean event: {e.eventName}");
        runningEvents.Add(StartCoroutine(e.Run(boat)));
    }

    /// <summary>
    /// Stops the event loop and all running events. Called when the voyage ends or the hazard changes.
    /// </summary>
    private void StopEvents()
    {
        if (!IsServer) return;

        if (eventLoop != null) StopCoroutine(eventLoop);
        eventLoop = null;
        foreach (Coroutine c in runningEvents)
            if (c != null) StopCoroutine(c);
        runningEvents.Clear();
    }

    // Replaces the old E hotkey (E is interact now). Right-click the component header while hosting.
    [ContextMenu("Test/Random Ocean Event")]
    private void TestRandomEvent() => TriggerEvent(PickEvent(DangerLevel));

    private void OnGUI()
    {
        if (active == null) return;
        GUI.Box(new Rect(10, 116, 260, 24), $"Hazard: {active.DisplayName}");
    }
}