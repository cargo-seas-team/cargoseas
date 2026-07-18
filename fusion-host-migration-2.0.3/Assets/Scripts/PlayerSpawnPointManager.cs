using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerSpawnPointManager : MonoBehaviour
{
    public static PlayerSpawnPointManager singleton;

    public List<PlayerSpawnPoint> spawnPoints = new List<PlayerSpawnPoint>();

    // Start is called before the first frame update
    void Start()
    {
        singleton = this;
    }

    public static void RegisterSpawnPoint(PlayerSpawnPoint sp)
    {
        singleton.spawnPoints.Add(sp);
    }

    //TODO - build a better system for providing spawn point
    public static Transform GetSpawnPoint()
    {
        return singleton.spawnPoints[0].transform;
    }
}
