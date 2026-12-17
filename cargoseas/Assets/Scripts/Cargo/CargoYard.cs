using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where a contract's containers appear when it's accepted: a grid of spots on an island, laid out
/// from this object (its blue arrow = the containers' long side). One per island, id = that island's dock id.
/// The yellow boxes in the scene view show each spot.
/// </summary>
public class CargoYard : MonoBehaviour
{
    [Tooltip("The dock id contracts use for this island, e.g. 'start'.")]
    [SerializeField] private string id = "start";
    [SerializeField] private int columns = 3;
    [SerializeField] private int rows = 2;
    [Tooltip("Gap between containers, in metres.")]
    [SerializeField] private float gap = 1.5f;

    private const float L = 6.06f, W = 2.44f, H = 2.59f;

    private static readonly Dictionary<string, CargoYard> all = new Dictionary<string, CargoYard>();

    public string Id => id;
    public int Capacity => columns * rows;

    public static CargoYard Find(string yardId) =>
        !string.IsNullOrEmpty(yardId) && all.TryGetValue(yardId, out CargoYard y) ? y : null;

    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(id)) all[id] = this;
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(id) && all.TryGetValue(id, out CargoYard y) && y == this) all.Remove(id);
    }

    /// <summary>
    /// Get the world position and rotation of the i-th spot in this yard. 
    /// Spots are laid out in a grid, with the first spot at the bottom left (from above) and the last at the top right. 
    /// If there are more containers than spots, they stack vertically.
    /// </summary>
    /// <param name="i"> The index of the spot. </param>
    /// <param name="position"> The world position of the spot's center. </param>
    /// <param name="rotation"> The world rotation of the spot. </param>
    public void GetSpot(int i, out Vector3 position, out Quaternion rotation)
    {
        int n = Mathf.Max(1, Capacity);
        int layer = i / n; // more containers than spots: stack them
        int k = i % n;
        int col = k % columns, row = k / columns;
        float x = (col - (columns - 1) * 0.5f) * (W + gap);
        float z = (row - (rows - 1) * 0.5f) * (L + gap);
        position = transform.TransformPoint(new Vector3(x, H * 0.5f + layer * H, z));
        rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        for (int i = 0; i < Capacity; i++)
        {
            GetSpot(i, out Vector3 p, out Quaternion r);
            Gizmos.matrix = Matrix4x4.TRS(p, r, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(W, H, L));
        }
    }
}
