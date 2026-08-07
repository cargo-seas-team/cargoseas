using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OceanGenerator : MonoBehaviour
{
    public const int CHUNK_SIZE = 9; // Number of tiles per chunk (e.g., 5x5 grid of tiles)
    public const int TILE_SIZE = 10; // Size of each tile in world units (e.g., 10 units per tile)
    public const int CHUNK_WORLD_SIZE = CHUNK_SIZE * TILE_SIZE; // Total size of a chunk in world units (e.g., 90 units for a 3x3 grid of 10-unit tiles)

    private Transform playerBoat; // Reference to the player's boat transform
    private Dictionary<ChunkCoord, ChunkData> activeChunks; // Active chunks currently in the scene
    private ChunkCoord lastBoatChunkCoord; // The chunk coordinate where the boat was last located
    public GameObject waterTilePrefab; // Prefab for the water tile to instantiate in each chunk
    List<IChunkPopulator> chunkPopulators; // List of chunk populators to add hazards or features to chunks
    
    void Start()
    {
        activeChunks = new Dictionary<ChunkCoord, ChunkData>();
        lastBoatChunkCoord = new ChunkCoord(int.MaxValue, int.MaxValue); // Initialize to an invalid chunk coordinate to force initial generation
        chunkPopulators = new List<IChunkPopulator>(GetComponents<IChunkPopulator>());
    }

    // Update is called once per frame
    void Update()
    {
        if (playerBoat == null)
        {
            var boat = GameObject.FindGameObjectWithTag("Player");
            if (boat == null)
            {
                Debug.LogWarning("Player boat not found in the scene. Please ensure it has the 'Player' tag.");
                return;
            }
            playerBoat = boat.transform;
        }

        ChunkCoord boatChunk = WorldToChunkCoord(playerBoat.position);
        if (!boatChunk.Equals(lastBoatChunkCoord))
        {
           lastBoatChunkCoord = boatChunk;
           RefreshChunks(boatChunk);
        }
    }

    public void RefreshChunks(ChunkCoord centerChunk)
    {
        // needed = set of all ChunkCoords in 5x5 grid around centerChunk
        List<ChunkCoord> neededChunks = new List<ChunkCoord>();
        for (int x = -2; x <= 2; x++)
        {
            for (int z = -2; z <= 2; z++)
            {
                neededChunks.Add(new ChunkCoord(centerChunk.x + x, centerChunk.z + z));
            }
        }

        // Unload chunks that are no longer needed
        List<ChunkCoord> chunksToUnload = new List<ChunkCoord>();
        foreach (var kvp in activeChunks)
        {
            if (!neededChunks.Contains(kvp.Key))
            {
                chunksToUnload.Add(kvp.Key);
            }
        }

        foreach (var chunkCoord in chunksToUnload)
        {
            UnloadChunk(chunkCoord);
        }

        // Load chunks that are needed but not currently active
        foreach (var chunkCoord in neededChunks)
        {
            if (!activeChunks.ContainsKey(chunkCoord))
            {
                LoadChunk(chunkCoord);
            }
        }
    }

    public void LoadChunk(ChunkCoord coord)
    {
        if (!activeChunks.ContainsKey(coord))
        {
            Vector3 origin = ChunkCoordToWorld(coord);
            GameObject chunkRoot = new GameObject($"Chunk_{coord.x}_{coord.z}");
            chunkRoot.transform.position = origin;
            ChunkData newChunkData = new ChunkData(coord, chunkRoot);

            //Spawn water tiles for the chunk
            for (int x = 0; x < CHUNK_SIZE; x++)
            {
                for (int z = 0; z < CHUNK_SIZE; z++)
                {
                    Vector3 tilePos = origin + new Vector3(x * TILE_SIZE, 0, z * TILE_SIZE);
                    GameObject waterTile = Instantiate(waterTilePrefab, tilePos, Quaternion.identity, chunkRoot.transform);
                    waterTile.name = $"WaterTile_{x}_{z}";
                }
            }

            // Use chunk populators to add hazards or features to the chunk
            foreach (var populator in chunkPopulators)
            {
                populator.PopulateChunk(newChunkData);
            }

            activeChunks.Add(coord, newChunkData);
        }
    }

    public void UnloadChunk(ChunkCoord coord)
    {
        ChunkData chunkData;
        if (activeChunks.TryGetValue(coord, out chunkData))
        {
            foreach (var populator in chunkPopulators)
            {
                populator.OnUnloadChunk(chunkData);
            }
            // Destroy the chunk's GameObject and remove it from the active chunks dictionary
            Destroy(chunkData.GetChunkRoot());
            activeChunks.Remove(coord);
        }
    }


    /// <summary>
    /// Converts a world position to the corresponding chunk coordinate. This is used to determine which chunk the player is currently in and manage chunk loading/unloading accordingly.
    /// </summary>
    /// <param name="worldPos">The world position to convert.</param>
    /// <returns>The chunk coordinate corresponding to the given world position.</returns>
    public ChunkCoord WorldToChunkCoord(Vector3 worldPos)
    {
        int chunkX = Mathf.FloorToInt(worldPos.x / CHUNK_WORLD_SIZE);
        int chunkZ = Mathf.FloorToInt(worldPos.z / CHUNK_WORLD_SIZE);
        return new ChunkCoord(chunkX, chunkZ);
    }

    /// <summary>
    /// Converts a chunk coordinate back to a world position, specifically the world position of the chunk's origin (bottom-left corner). This is useful for positioning chunks correctly in the world when they are generated or loaded.
    /// </summary>
    /// <param name="chunkCoord">The chunk coordinate to convert.</param>
    /// <returns>The world position corresponding to the given chunk coordinate.</returns>
    public Vector3 ChunkCoordToWorld(ChunkCoord chunkCoord)
    {
        float worldX = chunkCoord.x * CHUNK_WORLD_SIZE;
        float worldZ = chunkCoord.z * CHUNK_WORLD_SIZE;
        return new Vector3(worldX, 0, worldZ);
    }
}
