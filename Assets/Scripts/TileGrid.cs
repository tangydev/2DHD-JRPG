using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Draws the tile grid around the player and highlights the tile under the mouse.
//  - The grid is one mesh of thin flat strips (one per grid line). It's built once and then just
//    moved along with the player, one whole tile at a time, so it looks like an endless grid.
//  - Raised ground (TileTerrain) gets its own lines, draped over each of its tiles.
//  - The hover highlight sits on whichever tile the mouse points at.
public class TileGrid : MonoBehaviour
{
    [Tooltip("The grid is centered on this. Usually the player.")]
    public Transform target;
    [Tooltip("How many tiles the grid reaches in each direction from the target.")]
    public int radius = 20;
    public Color lineColor = new(0f, 0f, 0f, 0.175f);
    public float lineWidth = 0.04f;
    public Color hoverColor = new(0f, 0f, 0f, 0.3f); // a soft 30% black, so the art shows through

    Transform grid;
    TileMarker hover;

    void Awake()
    {
        if (!target) target = transform;

        grid = new GameObject("Tile Grid").transform;
        grid.gameObject.AddComponent<MeshFilter>().sharedMesh = BuildGridMesh();
        var renderer = grid.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = TileMarker.MakeMaterial(lineColor);
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        hover = TileMarker.Create("Hover Tile", TileMarker.Style.Fill, hoverColor);
    }

    // In Start, not Awake, so every terrain has read its map first.
    void Start() => BuildTerrainLines();

    void Update()
    {
        // Slide the grid along with the target, always landing exactly on tile corners.
        grid.position = new Vector3(Mathf.Floor(target.position.x), 0.03f, Mathf.Floor(target.position.z));

        if (!PauseMenu.IsPaused && MouseTile(out Vector2Int tile)) hover.Show(tile);
        else hover.Hide();
    }

    // Which tile is the mouse pointing at? Walk along the mouse ray in small steps until it dips
    // below the ground, which can be raised (see TileTerrain). The flat ground at y = 0 is the floor.
    public static bool MouseTile(out Vector2Int tile)
    {
        tile = default;
        if (Mouse.current == null || !Camera.main) return false;
        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (ray.direction.y >= 0f) return false; // pointing at the sky

        // Start where the ray comes down past the highest terrain, and stop where it reaches y = 0.
        float start = Mathf.Max(0f, (ray.origin.y - TileTerrain.MaxHeight) / -ray.direction.y);
        float end = ray.origin.y / -ray.direction.y;
        for (float t = start; t < end; t += 0.05f)
        {
            Vector3 p = ray.GetPoint(t);
            if (p.y <= TileTerrain.HeightAt(p))
            {
                tile = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
                return true;
            }
        }
        Vector3 ground = ray.GetPoint(end);
        tile = new Vector2Int(Mathf.FloorToInt(ground.x), Mathf.FloorToInt(ground.z));
        return true;
    }

    // Each grid line is a long thin rectangle lying flat. Every rectangle is 4 corners and 2 triangles.
    Mesh BuildGridMesh()
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        float half = lineWidth * 0.5f;
        int min = -radius, max = radius + 1; // lines run along tile edges, so there's one more line than tiles

        for (int i = min; i <= max; i++)
        {
            AddStrip(new Vector3(i - half, 0f, min), new Vector3(i + half, 0f, max)); // runs along z
            AddStrip(new Vector3(min, 0f, i - half), new Vector3(max, 0f, i + half)); // runs along x
        }

        void AddStrip(Vector3 a, Vector3 b)
        {
            int first = vertices.Count;
            vertices.Add(new Vector3(a.x, 0f, a.z));
            vertices.Add(new Vector3(a.x, 0f, b.z));
            vertices.Add(new Vector3(b.x, 0f, b.z));
            vertices.Add(new Vector3(b.x, 0f, a.z));
            // Wound so the front face points up. A flat mesh facing down would be culled (invisible).
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        var mesh = new Mesh { name = "Tile Grid" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }

    // Grid lines on raised ground. Each tile draws half a line along its own edges (its neighbor draws
    // the other half), following its slope, so the lines sit on every level and run up the ramps.
    void BuildTerrainLines()
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        float w = lineWidth * 0.5f;
        foreach (TileTerrain terrain in TileTerrain.Active)
            foreach (Vector2Int tile in terrain.RaisedTiles())
            {
                TileMarker.AddRect(vertices, triangles, tile, 0f, 0f, 1f, w);          // south edge
                TileMarker.AddRect(vertices, triangles, tile, 0f, 1f - w, 1f, 1f);     // north edge
                TileMarker.AddRect(vertices, triangles, tile, 0f, w, w, 1f - w);       // west edge
                TileMarker.AddRect(vertices, triangles, tile, 1f - w, w, 1f, 1f - w);  // east edge
            }
        if (vertices.Count == 0) return;

        var mesh = new Mesh { name = "Terrain Grid" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var lines = new GameObject("Terrain Grid");
        lines.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = lines.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = TileMarker.MakeMaterial(lineColor);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
