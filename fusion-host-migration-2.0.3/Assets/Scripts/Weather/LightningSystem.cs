using UnityEngine;
using System.Collections;

public class LightningSystem : MonoBehaviour
{
    [Header("Flash")]
    [SerializeField] private Light sunLight; // Directional light
    [SerializeField] private float flashIntensity = 6f;
    [SerializeField] private float flashDuration = 0.12f;

    [Header("Bolt")]
    [SerializeField] private LineRenderer boltRenderer;
    [SerializeField] private float boltOriginHeight = 90f; // how high the bolt starts
    [SerializeField] private int boltSegments = 8; // more = more jagged
    [SerializeField] private float boltJitter = 6f; // how wide the zigzag
    [SerializeField] private float boltVisibleDuration = 0.08f;

    [Header("Thunder")]
    [SerializeField] private AudioSource thunderAudio;
    [SerializeField] private AudioClip[] thunderClips; // a few clips for variety
    [SerializeField] private float speedOfSound = 340f; // metres per second
    private Transform playerBoat;

    private float baseSunIntensity = 0.25f;

    void Start()
    {
        // Hide the bolt until a strike fires
        if (boltRenderer != null) boltRenderer.enabled = false;

        // Subscribe to WeatherManager's event
        if (WeatherManager.Instance != null)
            WeatherManager.Instance.OnLightningStrike += HandleStrike;

        playerBoat = GameObject.FindWithTag("Player")?.transform;
    }

    void OnDestroy()
    {
        if (WeatherManager.Instance != null)
            WeatherManager.Instance.OnLightningStrike -= HandleStrike;
    }

    /// <summary>
    /// Called by WeatherManager when a lightning strike should occur. Handles the flash, bolt, and thunder effects.
    /// </summary>
    /// <param name="strikePos"> The position where the lightning strike occurs. </param>
    private void HandleStrike(Vector3 strikePos)
    {
        StartCoroutine(DoFlash());
        StartCoroutine(DrawBolt(strikePos));
        StartCoroutine(PlayThunder(strikePos));
    }

    /// <summary>
    /// Handles the flash effect of a lightning strike.
    /// </summary>
    /// <returns>An IEnumerator for coroutine handling.</returns>
    private IEnumerator DoFlash()
    {
        if (sunLight == null) yield break;

        // Quick double-flash: most lightning flickers once before the main strike
        sunLight.intensity = flashIntensity * 0.5f;
        yield return new WaitForSeconds(0.04f);
        sunLight.intensity = baseSunIntensity;
        yield return new WaitForSeconds(0.03f);
        sunLight.intensity = flashIntensity;
        yield return new WaitForSeconds(flashDuration);

        // Smoothly fade back to normal over a few frames
        float elapsed = 0f, fadeDuration = 0.15f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            sunLight.intensity = Mathf.Lerp(flashIntensity, baseSunIntensity, elapsed / fadeDuration);
            yield return null;
        }
        sunLight.intensity = baseSunIntensity;
    }

    /// <summary>
    /// Draws the lightning bolt from the sky to the strike position.
    /// </summary>
    /// <param name="strikePos">The position where the lightning strike occurs.</param>
    /// <returns>An IEnumerator for coroutine handling.</returns>
    private IEnumerator DrawBolt(Vector3 strikePos)
    {
        if (boltRenderer == null) yield break;

        Vector3 origin = new Vector3(strikePos.x, boltOriginHeight, strikePos.z);
        boltRenderer.positionCount = boltSegments + 1;

        // Build the zigzag path from top down to the strike point
        for (int i = 0; i <= boltSegments; i++)
        {
            float t = (float)i / boltSegments;
            Vector3 point = Vector3.Lerp(origin, strikePos, t);

            // Jitter X and Z (not the first or last point — keep those anchored)
            if (i > 0 && i < boltSegments)
            {
                point.x += Random.Range(-boltJitter, boltJitter);
                point.z += Random.Range(-boltJitter, boltJitter);
            }
            boltRenderer.SetPosition(i, point);
        }

        boltRenderer.enabled = true;
        yield return new WaitForSeconds(boltVisibleDuration);
        boltRenderer.enabled = false;
    }

    /// <summary>
    /// Plays the thunder sound effect for a lightning strike.
    /// </summary>
    /// <param name="strikePos">The position where the lightning strike occurs.</param>
    /// <returns>An IEnumerator for coroutine handling.</returns>
    private IEnumerator PlayThunder(Vector3 strikePos)
    {
        if (thunderAudio == null || thunderClips.Length == 0) yield break;

        float distance = playerBoat != null
            ? Vector3.Distance(playerBoat.position, strikePos)
            : 0f;

        // Sound travels at ~340 m/s — wait that long before playing
        float delay = distance / speedOfSound;
        yield return new WaitForSeconds(delay);

        AudioClip clip = thunderClips[Random.Range(0, thunderClips.Length)];

        // Distant thunder is quieter — fall off linearly past 20m
        float volume = Mathf.Clamp01(1f - (distance / 150f));
        thunderAudio.PlayOneShot(clip, volume);
    }
}