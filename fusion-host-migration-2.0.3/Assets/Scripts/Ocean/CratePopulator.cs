using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CratePopulator : MonoBehaviour, IChunkPopulator
{
    public GameObject cratePrefab;
    public int cratesPerChunk = 1;

    public void PopulateChunk(ChunkData chunk)
    {
        for (int i = 0; i < cratesPerChunk; i++)
        {
            // Randomly position crates within the chunk bounds
            float xOffset = Random.Range(0f, OceanGenerator.CHUNK_WORLD_SIZE);
            float zOffset = Random.Range(0f, OceanGenerator.CHUNK_WORLD_SIZE);
            Vector3 spawnPosition = new Vector3(
                chunk.GetChunkCoord().x * OceanGenerator.CHUNK_WORLD_SIZE + xOffset,
                0f, // Start at water level; Crate script will handle vertical movement if needed
                chunk.GetChunkCoord().z * OceanGenerator.CHUNK_WORLD_SIZE + zOffset
            );

            GameObject crate = Instantiate(cratePrefab, spawnPosition, Quaternion.identity, chunk.GetChunkRoot().transform);
            chunk.AddHazard(crate); // Track the spawned crate as a hazard in the chunk
        }
    }

    public void OnUnloadChunk(ChunkData chunk)
    {
        // Destroy all crates in the chunk
        foreach (var crate in chunk.GetSpawnedHazards())
        {
            Destroy(crate);
        }
        chunk.GetSpawnedHazards().Clear();
    }
}
