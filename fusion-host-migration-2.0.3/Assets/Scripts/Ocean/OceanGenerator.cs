using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OceanGenerator : MonoBehaviour
{
    public GameObject ocean;
    public GameObject waterPlanePrefab;
    private GameObject[,] waterTiles;
    private Vector3 startPosition = Vector3.zero;
    private int gridSize = 10;
    private float spacing = 10f;
    
    void Start()
    {
        waterTiles = new GameObject[gridSize, gridSize];
        GenerateOcean();
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    /// <summary>
    /// Generates the ocean grid-style by instantiating multiple water planes in a grid pattern. 
    /// The size of the grid and the spacing between the planes can be adjusted as needed.
    /// </summary>
    public void GenerateOcean()
    {
        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                Vector3 position = startPosition + new Vector3(x * spacing, 0, z * spacing);
                GameObject waterTile = Instantiate(waterPlanePrefab, position, Quaternion.identity, ocean.transform);
                waterTile.name = $"WaterTile_{x}_{z}";
                waterTiles[x, z] = waterTile;
            }
        }
    }

    /// <summary>
    /// Converts a world position to tile coordinates based on the starting position and spacing of the water tiles.
    /// </summary>
    /// <param name="worldPosition">The world position to convert.</param>
    /// <returns>The tile coordinates as a Vector3.</returns>
    private Vector3 WorldToTileCoordinates(Vector3 worldPosition)
    {
        int x = Mathf.FloorToInt((worldPosition.x - startPosition.x) / spacing);
        int z = Mathf.FloorToInt((worldPosition.z - startPosition.z) / spacing);
        return new Vector3(x, 0, z);
    }
}
