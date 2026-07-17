using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public interface IChunkPopulator
{
    /// <summary>
    /// Populates the given chunk with objects or terrain features.
    /// </summary>
    /// <param name="chunk">The chunk to populate.</param>
    public void PopulateChunk(ChunkData chunk);
    
    /// <summary>
    /// Called when a chunk is unloaded, allowing for cleanup or resource management.
    /// </summary>
    /// <param name="chunk">The chunk being unloaded.</param>
    public void OnUnloadChunk(ChunkData chunk);
}
