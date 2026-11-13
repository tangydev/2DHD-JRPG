using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// A ready-made scene piece: a three-level mountain. A ramp on the south side climbs to the first level;
// from there the path spirals up around the summit, past a few trees, to a torch at the top.
//  - The sample scene builder adds one.
//  - Tools > 2D-HD > Add Mountain adds one to whatever scene is open, where the Scene view is looking.
//    Change its shape any time by editing the rows on its TileTerrain component.
public static class Mountain
{
    // The map (see TileTerrain.cs): '.' ground, digits = levels, '^' = a ramp climbing north.
    // The top row is the north edge. Each ramp is two arrows long, so it climbs half a level per tile.
    static readonly string[] Rows =
    {
        "..1111111111..",
        ".111111111111.",
        "11112222222111",
        "11122233332211",
        "11122233332211",
        "11122233332211",
        "111222^^332211",
        "111222^^22^^11",
        "1111222222^^11",
        "11111111111111",
        ".1111^^111111.",
        "..111^^11111..",
    };

    [MenuItem("Tools/2D-HD/Add Mountain")]
    static void AddToOpenScene()
    {
        // Center it where the Scene view is looking, snapped to whole tiles.
        Vector3 pivot = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        GameObject mountain = Create(new Vector2Int(Mathf.FloorToInt(pivot.x) - Rows[0].Length / 2, Mathf.FloorToInt(pivot.z) - Rows.Length / 2));
        if (!mountain) return;
        Undo.RegisterCreatedObjectUndo(mountain, "Add Mountain");
        Selection.activeGameObject = mountain;
    }

    // The tile centers it covers, so other things can stay clear.
    public static IEnumerable<Vector2> Footprint(Vector2Int corner)
    {
        for (int z = 0; z < Rows.Length; z++)
            for (int x = 0; x < Rows[0].Length; x++)
                yield return new Vector2(corner.x + x + 0.5f, corner.y + z + 0.5f);
    }

    // 'corner' is the south-west corner of the map, in tiles.
    public static GameObject Create(Vector2Int corner)
    {
        Material grass = LoadMaterial("Ground"), rock = LoadMaterial("Rock");
        Material sprites = LoadMaterial("SpriteLit"), flame = LoadMaterial("Flame");
        if (!grass || !rock || !sprites || !flame)
        {
            Debug.LogError("The mountain uses the materials made by Tools > 2D-HD > Build Sample Scene. Build it once first.");
            return null;
        }

        var mountain = new GameObject("Mountain");
        mountain.transform.position = new Vector3(corner.x, 0f, corner.y);
        var terrain = mountain.AddComponent<TileTerrain>();
        terrain.rows = (string[])Rows.Clone();
        terrain.grass = Part("Grass", mountain.transform, grass, SurfaceTexture.Pattern.Grass, new Color(0.35f, 0.6f, 0.3f));
        terrain.dirt = Part("Ramps", mountain.transform, grass, SurfaceTexture.Pattern.Dirt, new Color(0.5f, 0.38f, 0.25f));
        terrain.cliffs = Part("Cliffs", mountain.transform, rock, SurfaceTexture.Pattern.Stone, new Color(0.5f, 0.5f, 0.55f));
        terrain.Rebuild();

        // Where to stand something on a tile of the map (x from the west edge, z from the south edge).
        Vector3 OnTile(int x, int z)
        {
            var tile = corner + new Vector2Int(x, z);
            return new Vector3(tile.x + 0.5f, terrain.TileHeight(tile), tile.y + 0.5f);
        }

        // A few trees on the levels (out of the way of the path), and a torch on the summit,
        // plus one at the foot of the second ramp.
        SampleSceneBuilder.CreateTree(mountain.transform, OnTile(1, 6), 200, sprites);
        SampleSceneBuilder.CreateTree(mountain.transform, OnTile(12, 8), 201, sprites);
        SampleSceneBuilder.CreateTree(mountain.transform, OnTile(3, 7), 202, sprites);
        SampleSceneBuilder.CreateTree(mountain.transform, OnTile(9, 8), 203, sprites);
        SampleSceneBuilder.CreateTorch(mountain.transform, OnTile(8, 7), sprites, flame);
        SampleSceneBuilder.CreateTorch(mountain.transform, OnTile(12, 2), sprites, flame);

        return mountain;
    }

    static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");

    // One part of the terrain's look (grass, ramps or cliffs): an empty mesh that TileTerrain fills in,
    // textured by a SurfaceTexture.
    internal static MeshFilter Part(string name, Transform parent, Material material, SurfaceTexture.Pattern pattern, Color color)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        var filter = part.AddComponent<MeshFilter>();
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        var texture = part.AddComponent<SurfaceTexture>();
        texture.pattern = pattern;
        texture.color = color;
        texture.Refresh();
        return filter;
    }
}
