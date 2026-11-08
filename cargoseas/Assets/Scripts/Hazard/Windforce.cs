using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Wind that scales with weather intensity, with gentle gusts. Local on every machine
/// (computed from the shared intensity and server clock, so all machines agree closely).
/// </summary>
public class Windforce : MonoBehaviour
{
    public static Windforce I { get; private set; }

    [Header("Wind")]
    [SerializeField] private Vector3 windDirection = new Vector3(1f, 0f, 0.4f);
    [SerializeField] private float maxWindSpeed = 12f;

    [Header("Gust")]
    [Tooltip("How fast gusts oscillate.")]
    [SerializeField] private float gustFrequency = 1.3f;
    [Tooltip("0 = no gusts, 1 = doubles speed at the peak.")]
    [SerializeField, Range(0f, 1f)] private float gustStrength = 0.25f;

    /// <summary> Current wind velocity in world space (m/s). </summary>
    public Vector3 CurrentWind { get; private set; }

    private void Awake()
    {
        if (I != null && I != this) 
        { 
            Destroy(this); 
            return; 
        }
        I = this;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    // Update is called once per frame
    private void Update()
    {
        float intensity = WeatherManager.I != null ? WeatherManager.I.Intensity : 0f;

        NetworkManager nm = NetworkManager.Singleton;
        float t = nm != null && nm.IsListening ? (float)nm.ServerTime.Time : Time.time;

        float gust = 1f + gustStrength * Mathf.Sin(t * gustFrequency);
        Vector3 target = windDirection.normalized * maxWindSpeed * intensity * gust;

        CurrentWind = Vector3.Lerp(CurrentWind, target, 1f - Mathf.Exp(-2f * Time.deltaTime));
    }

    /// <summary>
    /// Returns the wind force to apply to a rigidbody, scaled by mass. The default scale is tuned for a 12kg rigidbody.
    /// </summary>
    /// <param name="massScale"> Scale factor for the mass of the rigidbody. Default is 0.08f, which is tuned for a 12kg rigidbody.</param>
    /// <returns> The wind force to apply to a rigidbody, scaled by mass. </returns>
    public Vector3 GetWindForce(float massScale = 0.08f) => CurrentWind * massScale;
}
