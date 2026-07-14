using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Rogue Wave Event", menuName = "Ocean Events/Rogue Wave Event")]
public class RogueWaveEvent : OceanEvent
{
    public float boost = 4f;
    public float buildTime = 4f;
    public float holdTime = 6f;
    public float fadeTime = 10f;

    public override void TriggerEvent(MonoBehaviour host, Transform playerBoat)
    {
        host.StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        WaveManager.Instance.TriggerRogueWave(boost, buildTime, holdTime, fadeTime);
        yield return null;
    }
}
