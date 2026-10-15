using UnityEngine;

/// <summary>
/// Hull HP. Only takes damage while Sailing. At 0 the run fails.
/// Put on the Boat root next to the Boat script.
/// </summary>
[RequireComponent(typeof(Boat))]
public class BoatHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    public float Current { get; private set; }
    public float Max => maxHealth;

    private void Awake() => Current = maxHealth;

    private void Start()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged += HandleStateChanged;
    }

    private void OnDestroy()
    {
        if (RunManager.I != null) RunManager.I.OnStateChanged -= HandleStateChanged;
    }

    // MVP: the harbour patches the hull for free after every delivery.
    // Later this is a good place to charge money for repairs instead.
    private void HandleStateChanged(RunState state)
    {
        if (state == RunState.Arrived) Repair();
    }

    public void Damage(float amount)
    {
        if (amount <= 0f || Current <= 0f) return;
        if (RunManager.I == null || RunManager.I.State != RunState.Sailing) return;

        Current = Mathf.Max(0f, Current - amount);
        if (Current <= 0f)
            RunManager.I.FailRun("Your boat sank");
    }

    public void Repair() => Current = maxHealth;

    private void OnGUI()
    {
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