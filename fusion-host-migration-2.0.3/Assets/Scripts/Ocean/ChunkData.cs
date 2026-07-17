using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public struct ChunkCoord
{
    public int x;
    public int z;

    public ChunkCoord(int x, int z)
    {
        this.x = x;
        this.z = z;
    }

    public bool Equals(ChunkCoord other)
    {
        return x == other.x && z == other.z;
    }
}

public class ChunkData
{
    [SerializeField]
    private ChunkCoord coord;
    [SerializeField]
    private GameObject chunkRoot; // Parent object for all tiles in this chunk
    [SerializeField]
    private List<GameObject> spawnedHazards; // rocks, islands, etc. spawned in this chunk
    
    public ChunkData(ChunkCoord coord, GameObject chunkRoot)
    {
        this.coord = coord;
        this.chunkRoot = chunkRoot;
        this.spawnedHazards = new List<GameObject>();
    }

    public void SetChunkCoord(ChunkCoord newCoord)
    {
        this.coord = newCoord;
    }

    public ChunkCoord GetChunkCoord()
    {
        return coord;
    }

    public GameObject GetChunkRoot()
    {
        return chunkRoot;
    }

    public List<GameObject> GetSpawnedHazards()
    {
        return spawnedHazards;
    }

    public void AddHazard(GameObject hazard)
    {
        spawnedHazards.Add(hazard);
    }
}
