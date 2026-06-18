using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Crates : MonoBehaviour
{
    public Rigidbody rb;
    public float currentStrength = 100f; // strength of wave/current-driven drift
    public float slopeEpsilon = 0.5f; // sample distance for wave slope
    public float submersionThreshold = 0.5f; // how close to surface to apply drift
    public float perlinScale = 0.1f; // scale for Perlin noise jitter
    public float perlinStrength = 0.5f; // strength of Perlin-based jitter

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        // If WaveManager exists, compute local wave slope to drive horizontal current
        Vector3 current = Vector3.zero;
        if (WaveManager.Instance != null)
        {
            Vector3 pos = rb.position;
            float h = WaveManager.Instance.GetWaveHeight(pos.x, pos.z);

            // only apply current when the crate is near or below the surface
            if (pos.y <= h + submersionThreshold)
            {
                float hx = WaveManager.Instance.GetWaveHeight(pos.x + slopeEpsilon, pos.z);
                float hz = WaveManager.Instance.GetWaveHeight(pos.x, pos.z + slopeEpsilon);

                // slope approximations
                float dhdx = (hx - h) / slopeEpsilon;
                float dhdz = (hz - h) / slopeEpsilon;

                // flow direction is along the negative gradient (water moves from high to low)
                Vector3 slopeDir = new Vector3(-dhdx, 0f, -dhdz);
                if (slopeDir.sqrMagnitude > 0.0001f)
                    slopeDir.Normalize();

                // add a small Perlin noise-based jitter for natural movement
                float t = Time.time * 0.1f;
                float px = Mathf.PerlinNoise(pos.x * perlinScale + t, pos.z * perlinScale) - 0.5f;
                float pz = Mathf.PerlinNoise(pos.x * perlinScale, pos.z * perlinScale + t) - 0.5f;
                Vector3 perlin = new Vector3(px, 0f, pz) * perlinStrength;

                current = (slopeDir * currentStrength) + perlin;
            }
        }

        Vector3 total = current;
        rb.AddForce(total, ForceMode.Force);
    }
}
