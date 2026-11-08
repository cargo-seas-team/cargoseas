using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One big, evenly spaced grid mesh that follows the local camera, drawn with OceanWave.shader.
///
/// The shader computes wave height from world x/z, so the mesh can slide around
/// freely. It snaps in whole-cell steps, so every vertex always lands on a spot another vertex
/// was just on, and the surface never shimmers when it moves.
///
/// Local only (no networking): each machine draws the ocean around its own camera, so a player
/// standing on an island still has water around them even if the boat is far away.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OceanSurface : MonoBehaviour
{
    [Tooltip("Width of the ocean square in metres.")]
    [SerializeField] private float size = 480f;
    [Tooltip("Distance between vertices. Smaller = smoother waves, more vertices. Must divide Size evenly-ish.")]
    [SerializeField] private float cellSize = 2f;
    [Tooltip("What the ocean stays centred on. Empty = the main camera.")]
    [SerializeField] private Transform follow;
    [Tooltip("Extra height added to the mesh bounds so displaced waves are never culled.")]
    [SerializeField] private float boundsHeight = 20f;

    private Mesh mesh;

    private void Awake()
    {
        mesh = BuildGrid(size, cellSize);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, boundsHeight * 2f, size));
        GetComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer renderer = GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        transform.SetPositionAndRotation(transform.position, Quaternion.identity);
        transform.localScale = Vector3.one;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void LateUpdate()
    {
        Transform transformToFollow = follow ? follow : Camera.main?.transform;
        if (!transformToFollow) return;

        Vector3 p = transformToFollow.position;
        float x = Mathf.Round(p.x / cellSize) * cellSize;
        float z = Mathf.Round(p.z / cellSize) * cellSize;
        transform.position = new Vector3(x, 0f, z); // shader sets y position
    }


    /// <summary>
    /// Builds a square grid mesh with the given size and cell size. 
    /// The mesh is centered at the origin, with vertices spaced evenly in the x/z plane. 
    /// The mesh has normals pointing up and UVs mapped from 0 to 1 across the grid.
    /// </summary>
    /// <param name="size"> The total width and height of the grid in world units.</param>
    /// <param name="cellSize"> The distance between adjacent vertices in world units.</param>
    /// <returns> A Mesh object representing the grid.</returns>
    private static Mesh BuildGrid(float size, float cellSize)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(size / cellSize)); // number of cells along one sides
        int side = n + 1; // number of vertices along one side
        float half = n * cellSize * 0.5f; // half the size of the grid in world units

        var vertices = new Vector3[side * side];
        var uvs = new Vector2[vertices.Length];
        var normals = new Vector3[vertices.Length];
        for (int z = 0, i = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++, i++)
            {
                vertices[i] = new Vector3(x * cellSize - half, 0f, z * cellSize - half);
                uvs[i] = new Vector2((float)x / n, (float)z / n);
                normals[i] = Vector3.up;
            }
        }

        var triangles = new int[n * n * 6];
        for (int z = 0, ti = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int v = z * side + x;
                triangles[ti++] = v;
                triangles[ti++] = v + side;
                triangles[ti++] = v + 1;
                triangles[ti++] = v + 1;
                triangles[ti++] = v + side;
                triangles[ti++] = v + side + 1;
            }
        }

        var mesh = new Mesh {name = "Ocean Grid"};
        if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = triangles;
        return mesh;
    }
}
