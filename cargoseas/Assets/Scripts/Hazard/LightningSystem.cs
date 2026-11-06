using System.Collections;
using UnityEngine;

/// <summary>
/// The look and sound of a lightning strike: sky flash, jagged bolt, delayed thunder.
/// Purely cosmetic and local; it reacts to WeatherManager.OnLightningStrike, which fires on
/// every machine for both background strikes and LightningHazard's deck strikes.
/// </summary>
public class LightningSystem : MonoBehaviour
{
    [Header("Flash (added on top of the weather's sun intensity)")]
    [SerializeField] private float flashIntensity = 6f;
    [SerializeField] private float flashDuration = 0.12f;
    [SerializeField] private float flashFade = 0.15f;

    [Header("Bolt")]
    [Tooltip("Empty = one is created automatically.")]
    [SerializeField] private LineRenderer boltRenderer;
    [Tooltip("Height above the strike point where the bolt starts.")]
    [SerializeField] private float boltOriginHeight = 90f;
    [Tooltip("More = more jagged.")]
    [SerializeField] private int boltSegments = 8;
    [Tooltip("How wide the zigzag is.")]
    [SerializeField] private float boltJitter = 6f;
    [SerializeField] private float boltVisibleDuration = 0.08f;

    [Header("Thunder")]
    [SerializeField] private AudioSource thunderAudio;
    [SerializeField] private AudioClip[] thunderClips;
    [SerializeField] private float speedOfSound = 340f;
    [Tooltip("Thunder is silent beyond this distance.")]
    [SerializeField] private float thunderRange = 150f;

    private Coroutine flashRoutine, boltRoutine;
    private bool subscribed;

    private void Awake()
    {
        if (boltRenderer == null) boltRenderer = MakeBoltRenderer();
        boltRenderer.enabled = false;
    }

    private void OnEnable() => TrySubscribe();
    private void Start() => TrySubscribe(); // in case WeatherManager woke up later than us

    private void TrySubscribe()
    {
        if (subscribed || WeatherManager.I == null) return;
        WeatherManager.I.OnLightningStrike += HandleStrike;
        subscribed = true;
    }

    private void OnDisable()
    {
        if (subscribed && WeatherManager.I != null) WeatherManager.I.OnLightningStrike -= HandleStrike;
        subscribed = false;
        if (WeatherManager.I != null) WeatherManager.I.LightFlash = 0f;
    }

    /// <summary>
    /// Called when WeatherManager fires OnLightningStrike. Starts the flash, bolt, and thunder coroutines.
    /// </summary>
    /// <param name="strikePos"> The world position of the lightning strike.</param>
    private void HandleStrike(Vector3 strikePos)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(DoFlash());

        if (boltRoutine != null) StopCoroutine(boltRoutine);
        boltRoutine = StartCoroutine(DrawBolt(strikePos));
        
        StartCoroutine(PlayThunder(strikePos));
    }

    /// <summary>
    /// Coroutine that flashes the sun light to simulate a lightning flash. 
    /// It sets WeatherManager.LightFlash to flashIntensity, waits a short time, then fades it back to zero over flashFade seconds.
    /// </summary>
    /// <returns> IEnumerator for the coroutine.</returns>
    private IEnumerator DoFlash()
    {
        WeatherManager w = WeatherManager.I;
        if (w == null) yield break;

        w.LightFlash = flashIntensity * 0.5f;
        yield return new WaitForSeconds(0.04f);
        w.LightFlash = 0f;
        yield return new WaitForSeconds(0.03f);
        w.LightFlash = flashIntensity;
        yield return new WaitForSeconds(flashDuration);

        // Fade the flash back to zero over flashFade seconds
        for (float e = 0f; e < flashFade; e += Time.deltaTime)
        {
            w.LightFlash = Mathf.Lerp(flashIntensity, 0f, e / flashFade);
            yield return null;
        }
        w.LightFlash = 0f;
    }

    /// <summary>
    /// Coroutine that plays a thunder sound after a delay based on the distance from the strike position to the camera. 
    /// The delay is calculated as distance / speedOfSound. If the distance is greater than thunderRange, no sound is played.
    /// </summary>
    /// <param name="strikePos"> The world position of the lightning strike.</param>
    /// <returns> IEnumerator for the coroutine.</returns>
    private IEnumerator DrawBolt(Vector3 strikePos)
    {
        Vector3 origin = strikePos + Vector3.up * boltOriginHeight;
        boltRenderer.positionCount = boltSegments + 1;

        for (int i = 0; i <= boltSegments; i++)
        {
            float t = (float)i / boltSegments;
            Vector3 pos = Vector3.Lerp(origin, strikePos, t);
            if (i > 0 && i < boltSegments) // don't jitter the endpoints
            {
                pos.x += Random.Range(-boltJitter, boltJitter);
                pos.z += Random.Range(-boltJitter, boltJitter);
            }
            boltRenderer.SetPosition(i, pos);
        }

        boltRenderer.enabled = true;
        yield return new WaitForSeconds(boltVisibleDuration);
        boltRenderer.enabled = false;
    }

    /// <summary>
    /// Coroutine that plays a thunder sound after a delay based on the distance from the strike position to the camera.
    /// </summary>
    /// <param name="strikePos"> The world position of the lightning strike.</param>
    /// <returns> IEnumerator for the coroutine.</returns>
    private IEnumerator PlayThunder(Vector3 strikePos)
    {
        if (thunderAudio == null || thunderClips == null || thunderClips.Length == 0) yield break;

        Transform listener = Camera.main?.transform;
        float distance = listener != null ? Vector3.Distance(listener.position, strikePos) : 0f;
        float volume = Mathf.Clamp01(1f - distance / thunderRange);
        if(volume <= 0f) yield break;

        float delay = distance / speedOfSound;
        yield return new WaitForSeconds(delay);
        thunderAudio.PlayOneShot(thunderClips[Random.Range(0, thunderClips.Length)], volume);
    }

    /// <summary>
    /// Creates a new GameObject with a LineRenderer for the lightning bolt, and sets it up with default parameters.
    /// </summary>
    /// <returns> The new LineRenderer component.</returns>
    private LineRenderer MakeBoltRenderer()
    {
        GameObject go = new GameObject("LightningBolt");
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.widthMultiplier = 0.6f;
        lr.positionCount = boltSegments + 1;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = new Color(1f, 1f, 0.85f);
        lr.receiveShadows = false;
        return lr;
    }
}
