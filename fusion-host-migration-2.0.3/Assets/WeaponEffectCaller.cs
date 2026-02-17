using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//todo, rename this to helditemeffectcaller
public class WeaponEffectCaller : MonoBehaviour
{
    public NetworkObject weapon;

    public void OnEffect(GameObject camera, Grabbable item)
    {
        item.spawnedVisual.GetComponent<HeldItemEffect>().effect.Invoke();
    }
}
