using System.Collections;
using UnityEngine;

/// <summary>
/// A rogue wave event: the ocean rises up and crashes down on the boat, then fades away.
/// </summary>
[CreateAssetMenu(fileName = "New Rogue Wave Event", menuName = "Ocean Events/Rogue Wave Event")]
public class RogueWaveEvent : OceanEvent
{
    public float boost = 4f;
    public float buildTime = 4f;
    public float holdTime = 6f;
    public float fadeTime = 10f;

    public override IEnumerator Run(Boat boat)
    {
        if (WaveManager.I != null) WaveManager.I.TriggerRogueWave(boost, buildTime, holdTime, fadeTime);
        yield break; // WaveManager plays it out on every machine from the shared clock
    }
}