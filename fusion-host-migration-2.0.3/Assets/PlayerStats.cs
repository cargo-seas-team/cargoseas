using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Used to store all of the player's current and default stats.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [SerializeField] private int default_hp;
    public int hp; //todo, make functions for this
    [SerializeField] private float default_moveSpeed;
    public float moveSpeed;
    [SerializeField] private float default_grabRange;
    public float grabRange;
    // Start is called before the first frame update
    void Start()
    {
        hp = default_hp;
        moveSpeed = default_moveSpeed;
        grabRange = default_grabRange;
    }
}
