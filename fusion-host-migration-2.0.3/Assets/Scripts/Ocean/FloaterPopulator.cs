using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FloaterPopulator : MonoBehaviour, IChunkPopulator
{
    public GameObject floaterPrefab; // Prefab for the floater to instantiate in each chunk
    public int floatersPerChunk = 3; // Number of floaters to spawn in

    public void PopulateChunk(ChunkData chunk)
    {
        for (int i = 0; i < floatersPerChunk; i++)
        {
            // Randomly position floaters within the chunk bounds
            float xOffset = Random.Range(0f, OceanGenerator.CHUNK_WORLD_SIZE);
            float zOffset = Random.Range(0f, OceanGenerator.CHUNK_WORLD_SIZE);
            Vector3 spawnPosition = new Vector3(
                chunk.GetChunkCoord().x * OceanGenerator.CHUNK_WORLD_SIZE + xOffset,
                0f, // Start at water level; Floater script will handle vertical movement
                chunk.GetChunkCoord().z * OceanGenerator.CHUNK_WORLD_SIZE + zOffset
            );

            GameObject floater = Instantiate(floaterPrefab, spawnPosition, Quaternion.identity, chunk.GetChunkRoot().transform);
            chunk.AddHazard(floater); // Track the spawned floater as a hazard in the chunk
        }
    }

    public void OnUnloadChunk(ChunkData chunk)
    {
        // Destroy all floaters in the chunk
        foreach (var floater in chunk.GetSpawnedHazards())
        {
            Destroy(floater);
        }
        chunk.GetSpawnedHazards().Clear();
    }
}
