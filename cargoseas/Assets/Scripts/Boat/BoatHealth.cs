using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Hull HP. Only takes damage while Sailing. At 0 the run fails.
///
/// Networking: HP lives on the host (hazards and fires only run there) and is synced so every
/// player sees the same bar. Damage/Repair called on a client do nothing.
/// </summary>
[RequireComponent(typeof(Boat))]
public class BoatHealth : NetworkBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    private readonly NetworkVariable<float> current = new NetworkVariable<float>(0f);

    public float Current => current.Value;
    public float Max => maxHealth;
    /// <summary> Host only: fired with the amount every time the hull takes damage while sailing. </summary>
    public event Action<float> OnDamaged;

    public override void OnNetworkSpawn()
    {
        if (IsServer) current.Value = maxHealth;
        if (RunManager.I != null) RunManager.I.OnStateChanged += HandleStateChanged;
    }

    public override void OnNetworkDespawn()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged -= HandleStateChanged;
    }

    /// <summary>
    /// Repairs the boat for free after every delivery. (MVP)
    /// </summary>
    /// <param name="state"> The new run state.</param>
    private void HandleStateChanged(RunState state)
    {
        // MVP: the harbour patches the hull for free after every delivery.
        // TODO: charge money for repairs instead.
        if (state == RunState.Arrived) Repair();
    }

    /// <summary>
    /// Called by hazards and fires to damage the boat. 
    /// Only the host runs hazards and fires, so only it can take damage.
    /// </summary>
    /// <param name="amount"> The amount of damage to take. </param>
    public void Damage(float amount)
    {
        if (!IsServer) return; // only the host runs hazards and fires, so only it can take damage
        if (amount <= 0f || current.Value <= 0f) return;
        if (RunManager.I == null || RunManager.I.State != RunState.Sailing) return;

        current.Value = Mathf.Max(0f, current.Value - amount);
        OnDamaged?.Invoke(amount);
        if (current.Value <= 0f) RunManager.I.FailRun("Your boat sank");
    }

    /// <summary>
    /// Repairs the boat to full health. Only the host can do this, so only it sets the value.
    /// </summary>
    public void Repair()
    {
        if (IsServer) current.Value = maxHealth;
    }

    private void OnGUI()
    {
        if (!IsSpawned) return;

        // Placeholder HP bar under the debug state box.
        Rect back = new Rect(10, 90, 260, 22);
        GUI.Box(back, GUIContent.none);
        float t = maxHealth > 0f ? Current / maxHealth : 0f;
        Color old = GUI.color;
        GUI.color = Color.Lerp(Color.red, Color.green, t);
        GUI.DrawTexture(new Rect(back.x + 2, back.y + 2, (back.width - 4) * t, back.height - 4), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(back.x + 8, back.y + 1, back.width, back.height), $"Hull {Current:0}/{maxHealth:0}");
    }
}