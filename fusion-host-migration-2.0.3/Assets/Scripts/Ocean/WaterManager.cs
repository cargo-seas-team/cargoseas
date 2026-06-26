using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WaterManager : MonoBehaviour
{
    [SerializeField] private Transform playerBoat; // Reference to the player's boat transform
    [SerializeField] private float fullUpdateDistance = 120f; // Distance at which to perform a full update of the water mesh
    [SerializeField] private int farUpdateInterval = 4; // Number of frames to wait before performing a far update of the water mesh
    [SerializeField] private int normalUpdateInterval = 1; // Number of frames to wait before performing a normal update of the water mesh

    private MeshFilter meshFilter;
    private Vector3[] cachedVertices; // read from the mesh ONCE — reused every frame, no GC alloc
    private int frameOffset; // staggers tiles so they don't all update on the same frame
    private int frameCounter; // counts frames to determine when to perform updates

    void Awake()
    {
        playerBoat = GameObject.FindGameObjectWithTag("Player").transform; // Find the player's boat by tag
        meshFilter = GetComponent<MeshFilter>();
        meshFilter.mesh.MarkDynamic(); // Mark the mesh as dynamic for better performance when updating vertices
        cachedVertices = meshFilter.mesh.vertices; // Cache the original vertices of the mesh for later use
        frameOffset = Random.Range(0, farUpdateInterval); // Randomize the frame offset to stagger updates across multiple water tiles
    }

    // Update is called once per frame
    void Update()
    {
        frameCounter++;

        bool isNear = playerBoat != null && (transform.position - playerBoat.position).sqrMagnitude < fullUpdateDistance * fullUpdateDistance;

        // Distant tiles update less often — wave motion differences are barely
        // visible at range, so this is a near-free win
        if (!isNear && (frameCounter + frameOffset) % farUpdateInterval != 0)
        {
            return;
        }

        for (int i = 0; i < cachedVertices.Length; i++)
        {
            cachedVertices[i].y = WaveManager.Instance.GetWaveHeight(
                cachedVertices[i].x + transform.position.x, 
                cachedVertices[i].z + transform.position.z);
        }
        meshFilter.mesh.vertices = cachedVertices;

        // Lighting differences from one frame's wave motion are subtle —
        // recalculating every other update instead of every frame is unnoticeable
        if (frameCounter % normalUpdateInterval == 0) meshFilter.mesh.RecalculateNormals();
    }
}
