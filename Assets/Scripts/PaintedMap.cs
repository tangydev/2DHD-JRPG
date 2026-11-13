using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

// A map you paint like in RPG Maker, with the Tile Palette (Window > 2D > Tile Palette) and the Map Palette.
// It has two painted layers on a grid lying flat on the ground:
//  - Height: how high each tile is (levels 0-5) and where the ramps are.
//  - Surface: what the ground is made of (grass, dirt, stone floor or water).
// The Map Brush puts each brush on the right layer for you, so you never have to switch layers.
// Whenever you paint, the layers are turned into the text maps TileTerrain reads, so cliffs, ramps and
// grass fringes appear on their own. Water becomes a PixelWater pond on each level it's painted on.
// Tip: paint from straight above (click the green Y arrow on the Scene view gizmo), so the brush
// lines up with raised ground.
[ExecuteAlways]
public class PaintedMap : MonoBehaviour
{
    public Tilemap heightLayer;
    public Tilemap surfaceLayer;
    public TileTerrain terrain;
    [Tooltip("For painted water (Assets/Materials/Water.mat).")]
    public Material waterMaterial;

    readonly List<GameObject> waters = new();
    bool dirty;

    void OnEnable()
    {
        Tilemap.tilemapTileChanged += OnTilesChanged;
        Rebuild();
    }

    void OnDisable()
    {
        Tilemap.tilemapTileChanged -= OnTilesChanged;
        ClearWater();
    }

    // Unity calls this whenever tiles are painted or erased, on any Tilemap.
    void OnTilesChanged(Tilemap tilemap, Tilemap.SyncTile[] tiles)
    {
        if (tilemap == heightLayer || tilemap == surfaceLayer) dirty = true;
    }

    void Update()
    {
        if (dirty) Rebuild();
    }

    // Turns the painted layers into terrain and water. Call it after painting from code.
    public void Rebuild()
    {
        dirty = false;
        if (!heightLayer || !surfaceLayer || !terrain) return;

        // The painted area: the rectangle around everything on either layer.
        BoundsInt area = PaintedArea();
        Vector3 corner = heightLayer.layoutGrid.CellToWorld(area.min);
        terrain.transform.position = new Vector3(Mathf.Round(corner.x), 0f, Mathf.Round(corner.z));
        terrain.rows = ReadLayer(heightLayer, area);
        terrain.surfaces = ReadLayer(surfaceLayer, area);
        terrain.Rebuild();
        BuildWater(area);
    }

    BoundsInt PaintedArea()
    {
        heightLayer.CompressBounds(); // shrink to what's actually painted (it doesn't shrink by itself after erasing)
        surfaceLayer.CompressBounds();
        BoundsInt a = heightLayer.cellBounds, b = surfaceLayer.cellBounds;
        if (heightLayer.GetUsedTilesCount() == 0) return b;
        if (surfaceLayer.GetUsedTilesCount() == 0) return a;
        Vector3Int min = Vector3Int.Min(a.min, b.min), max = Vector3Int.Max(a.max, b.max);
        return new BoundsInt(min, max - min);
    }

    // One line of text per row, north edge first, one character per tile ('.' where nothing is painted).
    static string[] ReadLayer(Tilemap layer, BoundsInt area)
    {
        var rows = new string[area.size.y];
        var row = new StringBuilder();
        for (int y = area.yMax - 1; y >= area.yMin; y--)
        {
            row.Clear();
            for (int x = area.xMin; x < area.xMax; x++)
                row.Append(layer.GetTile(new Vector3Int(x, y, area.zMin)) is MapTile tile ? tile.Symbol : '.');
            rows[area.yMax - 1 - y] = row.ToString();
        }
        return rows;
    }

    // ---------- Water ----------

    // One flat PixelWater pond per level, shaped from the water tiles painted on that level.
    void BuildWater(BoundsInt area)
    {
        ClearWater();
        if (!waterMaterial) return;

        var tilesByHeight = new Dictionary<float, List<Vector2Int>>();
        foreach (Vector3Int cell in area.allPositionsWithin)
        {
            if (surfaceLayer.GetTile(cell) is not MapTile tile || tile.Symbol != 'w') continue;
            Vector3 world = heightLayer.layoutGrid.CellToWorld(cell);
            var worldTile = new Vector2Int(Mathf.RoundToInt(world.x), Mathf.RoundToInt(world.z));
            float height = terrain.TileHeight(worldTile);
            if (!tilesByHeight.TryGetValue(height, out var tiles)) tilesByHeight[height] = tiles = new List<Vector2Int>();
            tiles.Add(worldTile);
        }
        foreach (var level in tilesByHeight) waters.Add(MakeWater(level.Value, level.Key));
    }

    GameObject MakeWater(List<Vector2Int> tiles, float height)
    {
        // The rectangle around the tiles, and which art pixels of it are inside a water tile.
        Vector2Int min = tiles[0], max = tiles[0];
        foreach (Vector2Int t in tiles)
        {
            min = Vector2Int.Min(min, t);
            max = Vector2Int.Max(max, t);
        }
        Vector2Int size = max - min + Vector2Int.one;
        int ppu = (int)PixelSprite.PixelsPerUnit;
        int width = size.x * ppu, depth = size.y * ppu;
        var painted = new bool[width, depth];
        foreach (Vector2Int t in tiles)
            for (int py = 0; py < ppu; py++)
                for (int px = 0; px < ppu; px++)
                    painted[(t.x - min.x) * ppu + px, (t.y - min.y) * ppu + py] = true;

        // The water itself stays a few pixels in from the edge of the painted tiles, which leaves room
        // for the muddy bank. Measuring that as a round distance also rounds off the corners.
        bool Painted(int x, int y) => x >= 0 && y >= 0 && x < width && y < depth && painted[x, y];
        var water = new bool[width, depth];
        for (int y = 0; y < depth; y++)
            for (int x = 0; x < width; x++)
            {
                if (!painted[x, y]) continue;
                bool nearEdge = false;
                for (int oy = -2; oy <= 2 && !nearEdge; oy++)
                    for (int ox = -2; ox <= 2; ox++)
                        if (ox * ox + oy * oy <= 6 && !Painted(x + ox, y + oy)) { nearEdge = true; break; }
                water[x, y] = !nearEdge;
            }

        // A flat Quad over the rectangle, just above the ground, drawn by the PixelWater shader.
        // It's rebuilt whenever you paint, so it's never saved with the scene.
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Painted Water";
        quad.hideFlags = HideFlags.HideAndDontSave;
        DestroyNow(quad.GetComponent<Collider>()); // the water blocks tiles with its own blockers instead
        quad.transform.SetParent(transform, true);
        quad.transform.SetPositionAndRotation(new Vector3(min.x + size.x / 2f, height + 0.03f, min.y + size.y / 2f),
                                              Quaternion.Euler(90f, 0f, 0f)); // lying flat, facing up
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = waterMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quad.AddComponent<WaterSurface>().UseShape(PixelArt.WaterShape(water));
        return quad;
    }

    void ClearWater()
    {
        foreach (GameObject water in waters) DestroyNow(water);
        waters.Clear();
    }

    static void DestroyNow(Object o)
    {
        if (!o) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
