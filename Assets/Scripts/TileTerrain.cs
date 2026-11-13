using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// The four corner heights of one tile. Flat tiles have all four the same; ramps are higher on one side.
public struct TileCorners
{
    public float sw, se, ne, nw; // south-west, south-east, north-east, north-west (south = -z, west = -x)

    public TileCorners(float sw, float se, float ne, float nw)
    {
        this.sw = sw;
        this.se = se;
        this.ne = ne;
        this.nw = nw;
    }

    public static TileCorners Flat(float height) => new(height, height, height, height);

    public float Center => (sw + se + ne + nw) / 4f;
    public float Highest => Mathf.Max(Mathf.Max(sw, se), Mathf.Max(ne, nw));

    // The height at (u, v) inside the tile, where u goes 0..1 along x and v goes 0..1 along z.
    public float HeightAt(float u, float v) => Mathf.Lerp(Mathf.Lerp(sw, se, u), Mathf.Lerp(nw, ne, u), v);

    // The two heights along one edge, ordered by x (north/south edges) or by z (east/west edges),
    // so the edge two neighboring tiles share comes out in the same order from both sides.
    public Vector2 Edge(Vector2Int direction)
    {
        if (direction.x > 0) return new Vector2(se, ne);
        if (direction.x < 0) return new Vector2(sw, nw);
        if (direction.y > 0) return new Vector2(nw, ne);
        return new Vector2(sw, se);
    }
}

// Raised ground made of tiles: flat plateaus at different heights, ramps you can walk up, and stone
// cliffs wherever two heights meet without a ramp. It's drawn as text, like the character templates:
//   .        plain ground (height 0)
//   1 to 9   a plateau that many levels up (Level Height each)
//   ^ v < >  a ramp climbing north, south, west or east. A straight line of the same arrow is one ramp:
//            it climbs evenly from the tile before it to the tile after it, so start and end it on flat tiles.
// The top row is the north edge. The object's position is the south-west corner: keep it on whole
// numbers, and don't rotate or scale it. PlayerController asks it how high tiles are and where you can step.
[ExecuteAlways]
public class TileTerrain : MonoBehaviour
{
    [Tooltip("The map, top row = north. See the comment at the top of TileTerrain.cs for the symbols.")]
    public string[] rows = { "...", ".1.", "..." };
    [Tooltip("Optional: what each tile's ground is made of, laid out like Rows. g = grass, d = dirt, " +
             "s = stone floor, w = water (drawn by PaintedMap). Anything else: grass on flat tiles, dirt on ramps.")]
    public string[] surfaces = { };
    public float levelHeight = 1f;

    [Header("Parts (each has a MeshFilter, MeshRenderer and SurfaceTexture)")]
    [FormerlySerializedAs("tops")] public MeshFilter grass; // grass tops, plus a grassy fringe over their cliff edges
    [FormerlySerializedAs("ramps")] public MeshFilter dirt; // ramps, dirt paths, and the bed under water
    public MeshFilter stoneFloor;                            // paved stone (town squares, floors)
    public MeshFilter cliffs;                                // stone cliff faces

    static readonly List<TileTerrain> active = new();
    public static IReadOnlyList<TileTerrain> Active => active;

    // The highest point of any terrain. TileGrid.MouseTile starts searching from here.
    public static float MaxHeight { get; private set; }

    static readonly Vector2Int[] Directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    TileCorners[,] corners; // [column, row counted from the south]
    int width, depth;
    Vector2Int origin;      // the world tile at the south-west corner
    readonly List<Mesh> meshes = new();
    bool dirty;

    // ---------- Asking about the world ----------

    // The corner heights of any tile in the world. Tiles outside every terrain are flat ground.
    public static TileCorners CornersAt(Vector2Int tile)
    {
        foreach (TileTerrain terrain in active)
            if (terrain.TryGetCorners(tile, out TileCorners found)) return found;
        return TileCorners.Flat(0f);
    }

    public static float Height(Vector2Int tile) => CornersAt(tile).Center;

    // The ground height at any point in the world.
    public static float HeightAt(Vector3 point)
    {
        var tile = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
        return CornersAt(tile).HeightAt(point.x - tile.x, point.z - tile.y);
    }

    // Can you walk straight from a tile to the one beside it (not diagonally)?
    // Yes if their ground meets along the edge between them; no if there's a cliff in the way.
    public static bool CanStep(Vector2Int from, Vector2Int to)
    {
        Vector2Int direction = to - from;
        Vector2 mine = CornersAt(from).Edge(direction), theirs = CornersAt(to).Edge(-direction);
        return Mathf.Abs(mine.x - theirs.x) < 0.01f && Mathf.Abs(mine.y - theirs.y) < 0.01f;
    }

    // Every tile of this terrain that's above the ground, in world tile coordinates.
    public IEnumerable<Vector2Int> RaisedTiles()
    {
        for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                if (corners[x, z].Highest > 0f) yield return origin + new Vector2Int(x, z);
    }

    // The height of one tile of this terrain (it doesn't need to be enabled, unlike Height()).
    public float TileHeight(Vector2Int tile) => TryGetCorners(tile, out TileCorners found) ? found.Center : 0f;

    bool TryGetCorners(Vector2Int tile, out TileCorners found)
    {
        found = TileCorners.Flat(0f);
        if (corners == null) return false;
        int x = tile.x - origin.x, z = tile.y - origin.y;
        if (x < 0 || z < 0 || x >= width || z >= depth) return false;
        found = corners[x, z];
        return true;
    }

    // ---------- Keeping up to date ----------

    void OnEnable()
    {
        active.Add(this);
        Rebuild();
    }

    void OnDisable()
    {
        active.Remove(this);
        DestroyMeshes();
        UpdateMaxHeight();
    }

    void OnValidate() => dirty = true; // rebuilt in Update, see PixelSprite.OnValidate

    void Update()
    {
        if (dirty) Rebuild();
    }

    // Re-reads the map and rebuilds the meshes. Call this after changing it from code.
    public void Rebuild()
    {
        dirty = false;
        ReadMap();
        BuildMeshes();
        UpdateMaxHeight();
    }

    static void UpdateMaxHeight()
    {
        MaxHeight = 0f;
        foreach (TileTerrain terrain in active)
            if (terrain.corners != null)
                foreach (TileCorners c in terrain.corners) MaxHeight = Mathf.Max(MaxHeight, c.Highest);
    }

    // ---------- Reading the map ----------

    void ReadMap()
    {
        origin = new Vector2Int(Mathf.RoundToInt(transform.position.x), Mathf.RoundToInt(transform.position.z));
        depth = rows.Length;
        width = 0;
        foreach (string row in rows) width = Mathf.Max(width, row.Length);

        corners = new TileCorners[width, depth];
        for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                corners[x, z] = ReadTile(x, z);
    }

    // The symbol at a tile (z counts rows from the south). Off the map is plain ground.
    char Symbol(int x, int z)
    {
        if (z < 0 || z >= depth) return '.';
        string row = rows[depth - 1 - z];
        return x >= 0 && x < row.Length ? row[x] : '.';
    }

    // What the ground at a tile is made of: 'g' grass, 'd' dirt, 's' stone floor or 'w' water.
    char Ground(int x, int z, bool isRamp)
    {
        int row = depth - 1 - z; // like Rows, the top row is the north edge
        bool onMap = surfaces != null && row >= 0 && row < surfaces.Length && x >= 0 && x < surfaces[row].Length;
        char c = onMap ? surfaces[row][x] : '.';
        return c == 'g' || c == 'd' || c == 's' || c == 'w' ? c : isRamp ? 'd' : 'g';
    }

    float FlatHeight(int x, int z)
    {
        char c = Symbol(x, z);
        return c >= '1' && c <= '9' ? (c - '0') * levelHeight : 0f;
    }

    static Vector2Int Uphill(char c) => c switch
    {
        '^' => new Vector2Int(0, 1),
        'v' => new Vector2Int(0, -1),
        '>' => new Vector2Int(1, 0),
        '<' => new Vector2Int(-1, 0),
        _ => Vector2Int.zero,
    };

    TileCorners ReadTile(int x, int z)
    {
        char c = Symbol(x, z);
        Vector2Int up = Uphill(c);
        if (up == Vector2Int.zero) return TileCorners.Flat(FlatHeight(x, z));

        // A ramp. Count the matching arrows below and above this one to find the whole ramp, then
        // climb evenly from the flat tile at its bottom to the flat tile at its top.
        int below = 0, above = 0;
        while (Symbol(x - up.x * (below + 1), z - up.y * (below + 1)) == c) below++;
        while (Symbol(x + up.x * (above + 1), z + up.y * (above + 1)) == c) above++;
        float bottom = FlatHeight(x - up.x * (below + 1), z - up.y * (below + 1));
        float top = FlatHeight(x + up.x * (above + 1), z + up.y * (above + 1));
        int length = below + 1 + above;
        float low = Mathf.Lerp(bottom, top, below / (float)length);
        float high = Mathf.Lerp(bottom, top, (below + 1) / (float)length);

        // Raise the uphill side of the tile.
        if (up.y > 0) return new TileCorners(low, low, high, high);   // north side up
        if (up.y < 0) return new TileCorners(high, high, low, low);   // south side up
        if (up.x > 0) return new TileCorners(low, high, high, low);   // east side up
        return new TileCorners(high, low, low, high);                 // west side up
    }

    // Corners of a tile in this terrain's own map, or flat ground off its edge.
    TileCorners Local(int x, int z) => x >= 0 && z >= 0 && x < width && z < depth ? corners[x, z] : TileCorners.Flat(0f);

    // ---------- Building the meshes ----------

    void BuildMeshes()
    {
        DestroyMeshes();
        var grassTops = new MeshBuilder();
        var dirtTops = new MeshBuilder();
        var stoneTops = new MeshBuilder();
        var cliff = new MeshBuilder();

        for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                TileCorners c = corners[x, z];
                bool isRamp = Uphill(Symbol(x, z)) != Vector2Int.zero;
                char ground = Ground(x, z, isRamp);
                MeshBuilder top = ground == 's' ? stoneTops : ground == 'g' ? grassTops : dirtTops; // water has a dirt bed

                // The surface you walk on. Plain grass at ground level is skipped: the ground plane is
                // already there. Anything else at ground level sits a hair above it, so they don't flicker.
                if (c.Highest > 0f) top.AddTile(x, z, c);
                else if (ground != 'g') top.AddTile(x, z, TileCorners.Flat(0.01f));

                // A cliff wherever this tile is higher than its neighbor along their shared edge.
                foreach (Vector2Int d in Directions)
                {
                    Vector2 mine = c.Edge(d), theirs = Local(x + d.x, z + d.y).Edge(-d);
                    if (mine.x <= theirs.x + 0.01f && mine.y <= theirs.y + 0.01f) continue;
                    Vector2 cliffTop = Vector2.Max(mine, theirs);
                    EdgeEnds(x, z, d, out Vector3 a, out Vector3 b);
                    cliff.AddWall(a, b, theirs, cliffTop, d);

                    // A fringe of the top's surface (grass, dirt...) hanging over plateau cliffs, 2 or 3 pixels deep.
                    if (isRamp) continue;
                    float fringe = (((x + z + d.x * 3 + d.y * 5) & 1) == 0 ? 2f : 3f) / PixelSprite.PixelsPerUnit;
                    Vector3 outward = new Vector3(d.x, 0f, d.y) * 0.01f; // just in front of the stone
                    top.AddWall(a + outward, b + outward, Vector2.Max(cliffTop - Vector2.one * fringe, theirs), cliffTop, d);
                }
            }

        Assign(grass, grassTops.ToMesh("Terrain Grass"));
        Assign(dirt, dirtTops.ToMesh("Terrain Dirt"));
        Assign(stoneFloor, stoneTops.ToMesh("Terrain Stone Floor"));
        Assign(cliffs, cliff.ToMesh("Terrain Cliffs"));
    }

    // The two ends of one edge of a tile, in the same order as TileCorners.Edge.
    static void EdgeEnds(int x, int z, Vector2Int d, out Vector3 a, out Vector3 b)
    {
        if (d.x > 0) { a = new Vector3(x + 1, 0f, z); b = new Vector3(x + 1, 0f, z + 1); }
        else if (d.x < 0) { a = new Vector3(x, 0f, z); b = new Vector3(x, 0f, z + 1); }
        else if (d.y > 0) { a = new Vector3(x, 0f, z + 1); b = new Vector3(x + 1, 0f, z + 1); }
        else { a = new Vector3(x, 0f, z); b = new Vector3(x + 1, 0f, z); }
    }

    void Assign(MeshFilter filter, Mesh mesh)
    {
        meshes.Add(mesh);
        if (filter) filter.sharedMesh = mesh;
    }

    void DestroyMeshes()
    {
        foreach (Mesh mesh in meshes)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
        meshes.Clear();
    }

    // Collects quads (4 corners, 2 triangles each) for one mesh. The PixelLit shader textures them
    // by world position (World Pixels), so no UVs are needed.
    class MeshBuilder
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<int> triangles = new();

        // A tile's top surface, following its corner heights.
        public void AddTile(int x, int z, TileCorners c)
        {
            var sw = new Vector3(x, c.sw, z);
            var nw = new Vector3(x, c.nw, z + 1);
            var ne = new Vector3(x + 1, c.ne, z + 1);
            var se = new Vector3(x + 1, c.se, z);
            AddQuad(sw, nw, ne, se, Vector3.Cross(nw - sw, se - sw).normalized);
        }

        // An upright wall along an edge from a to b (given at height 0), between two heights at each end.
        public void AddWall(Vector3 a, Vector3 b, Vector2 bottom, Vector2 top, Vector2Int facing)
        {
            AddQuad(a + Vector3.up * bottom.x, a + Vector3.up * top.x, b + Vector3.up * top.y, b + Vector3.up * bottom.y,
                    new Vector3(facing.x, 0f, facing.y));
        }

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int first = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            for (int i = 0; i < 4; i++) normals.Add(normal);
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave }; // rebuilt on load, never saved
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
