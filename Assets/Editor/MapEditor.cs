using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// The map editor's setup:
//  - Tools > 2D-HD > New Map: a new map scene, ready to paint (sky, light, player, camera, and a small
//    example: a hill with ramps, a dirt path, a stone square and a pond).
//  - Tools > 2D-HD > Rebuild Map Palette: (re)makes the brushes and their icons in Assets/Map.
// To paint: Window > 2D > Tile Palette, pick "Map Palette", pick a brush, and paint in the Scene view.
public static class MapEditor
{
    const string Folder = "Assets/Map";
    const string TileFolder = Folder + "/Tiles";
    const string PalettePath = Folder + "/Map Palette.prefab";

    // Every brush: its name, what it means (see MapTile), and where it sits in the palette (row, column).
    static readonly (string name, string symbol, int row, int column)[] Brushes =
    {
        ("Level 0", "0", 0, 0), ("Level 1", "1", 0, 1), ("Level 2", "2", 0, 2),
        ("Level 3", "3", 0, 3), ("Level 4", "4", 0, 4), ("Level 5", "5", 0, 5),
        ("Ramp North", "^", 1, 0), ("Ramp South", "v", 1, 1), ("Ramp West", "<", 1, 2), ("Ramp East", ">", 1, 3),
        ("Grass", "g", 2, 0), ("Dirt", "d", 2, 1), ("Stone Floor", "s", 2, 2), ("Water", "w", 2, 3),
    };

    // ---------- New Map ----------

    [MenuItem("Tools/2D-HD/New Map")]
    static void NewMap()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Maps")) AssetDatabase.CreateFolder("Assets/Scenes", "Maps");
        string path = EditorUtility.SaveFilePanelInProject("New Map", "NewMap", "unity", "Save the new map scene as:", "Assets/Scenes/Maps");
        if (string.IsNullOrEmpty(path)) return;
        MakeMapScene(path, PaintExample, new Vector3(1f, 0f, 4f));
    }

    // Makes and saves a map scene: sky, light, ground, the painted map (filled in by 'paint'), the player
    // at the origin, the camera and the pause menu. Then opens the Tile Palette, ready to paint.
    static PaintedMap MakeMapScene(string path, System.Action<PaintedMap> paint, Vector3 lookAt)
    {
        Material sprites = LoadMaterial("SpriteLit"), ground = LoadMaterial("Ground"), rock = LoadMaterial("Rock");
        if (!sprites || !ground || !rock)
        {
            Debug.LogError("Maps use the materials made by Tools > 2D-HD > Build Sample Scene. Build it once first.");
            return null;
        }

        GameObject palette = MakePalette();
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/OverworldVolumeProfile.asset");
        if (!profile) profile = SampleSceneBuilder.CreateVolumeProfile();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SampleSceneBuilder.CreateSkyAndLighting();
        SampleSceneBuilder.CreateGround(ground);
        PaintedMap map = CreateMap(ground, rock);
        paint(map);
        PlayerController player = SampleSceneBuilder.CreatePlayer(new Vector3(0.5f, 0f, 0.5f), sprites);
        SampleSceneBuilder.CreateCamera(player.transform, profile);
        SampleSceneBuilder.CreatePauseMenu();

        EditorSceneManager.SaveScene(scene, path);
        if (EditorBuildSettings.scenes.All(s => s.path != path))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(path, true)).ToArray();

        // Ready to paint: the Tile Palette open on the Map Palette, aimed at this map, looking straight down.
        EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
        GridPaintingState.scenePaintTarget = map.heightLayer.gameObject;
        try { GridPaintingState.palette = palette; }
        catch (System.ArgumentException) { } // a brand-new palette isn't always listed yet: pick "Map Palette" in the window
        Selection.activeGameObject = map.gameObject;
        if (SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(lookAt, Quaternion.Euler(90f, 0f, 0f), 12f);
        Debug.Log($"Made {path}. Pick a brush in the Tile Palette and paint in the Scene view.");
        return map;
    }

    // ---------- Surprise Map: Lantern Isle ----------

    // An island in a lake. A causeway leads from the south shore up three ramps, spiraling around the
    // island to a stone plaza ringed with torches. It starts at sunset, so the lanterns are just lighting up.
    // Height: digits = levels, ^ = ramp north. Surface: w water, d dirt, s stone floor, . grass.
    // The map's bottom row is z = 0, and the causeway's x = 14 column lines up with the player at the origin.
    static readonly string[] IsleHeight =
    {
        "000000000000000000000000000000",
        "000000000000000000000000000000",
        "000000000000000000000000000000",
        "000000000000000000000000000000",
        "000000000000000000000000000000",
        "000000000000111111000000000000",
        "000000000011112211110000000000",
        "000000001112222222211100000000",
        "000000011122233332221110000000",
        "000000011222333333222110000000",
        "000000011222333333222110000000",
        "000000011222333333222110000000",
        "0000000112222^^332222110000000",
        "000000011122222222221110000000",
        "00000001111222222^^11110000000",
        "000000001111112211111100000000",
        "000000000011111111110000000000",
        "00000000000011^^11000000000000",
        "000000000000000000000000000000",
        "000000000000000000000001100000",
        "000000000000000000000011110000",
        "000000000000000000000011110000",
        "000000000000000000000001100000",
        "000000000000000000000000000000",
        "000000000000000000000000000000",
        "000000000000000000000000000000",
    };

    static readonly string[] IsleSurface =
    {
        "..............................",
        "...........wwwwwwww...........",
        "........wwwwwwwwwwwwww........",
        "......wwwwwwwwwwwwwwwwww......",
        ".....wwwwwwwwwwwwwwwwwwww.....",
        "....wwwwwwww......wwwwwwww....",
        "...wwwwwww..........wwwwwww...",
        "...wwwww..............wwwww...",
        "..wwwww......ssss......wwwww..",
        "..wwwww.....ssssss.....wwwww..",
        "..wwwww.....ssssss.....wwwww..",
        "..wwwww.....ssssss.....wwwww..",
        "..wwwww......ssss......wwwww..",
        "..wwwww................wwwww..",
        "..wwwww................wwwww..",
        "..wwwwww..............wwwwww..",
        "...wwwwwww..........wwwwwww...",
        "...wwwwwwwww..dd..wwwwwwwww...",
        "....wwwwwwwwwwddwwwwwwwwww....",
        ".....wwwwwwwwwddwwwwwww.......",
        "......wwwwwwwwddwwwwww........",
        "........wwwwwwddwwwwww........",
        "...........wwwddwww...........",
        "..............dd..............",
        "..............dd..............",
        "..............dd..............",
    };

    const int IsleLeft = -14; // world x of the map's left column

    [MenuItem("Tools/2D-HD/Surprise Map (Lantern Isle)")]
    static void SurpriseMap()
    {
        const string path = "Assets/Scenes/Maps/LanternIsle.unity";
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(path) && !EditorUtility.DisplayDialog("Lantern Isle", $"{path} already exists. Make it again?", "Make it", "Cancel"))
            return;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Maps")) AssetDatabase.CreateFolder("Assets/Scenes", "Maps");

        PaintedMap map = MakeMapScene(path, PaintIsle, new Vector3(1f, 0f, 13f));
        if (!map) return;

        // Decorations, standing on whatever level their tile is. Positions are in map columns/rows.
        Material sprites = LoadMaterial("SpriteLit"), flame = LoadMaterial("Flame");
        var decor = new GameObject("Decor").transform;
        Vector3 OnTile(int x, int z) => new(IsleLeft + x + 0.5f, map.terrain.TileHeight(new Vector2Int(IsleLeft + x, z)), z + 0.5f);

        int[][] torches = { new[] { 12, 1 }, new[] { 17, 1 },      // the start of the causeway
                            new[] { 12, 9 }, new[] { 17, 9 },      // where it reaches the island
                            new[] { 12, 15 }, new[] { 17, 15 }, new[] { 13, 17 }, new[] { 16, 17 } }; // the plaza
        foreach (int[] t in torches) SampleSceneBuilder.CreateTorch(decor, OnTile(t[0], t[1]), sprites, flame);

        int[][] trees = { new[] { 8, 13 }, new[] { 21, 13 }, new[] { 8, 16 }, new[] { 22, 16 }, new[] { 10, 15 }, // on the island
                          new[] { 24, 5 },                                                                       // alone on the islet
                          new[] { 3, 3 }, new[] { 26, 4 }, new[] { 2, 20 }, new[] { 27, 19 }, new[] { 6, 24 }, new[] { 24, 24 } }; // the shore
        for (int i = 0; i < trees.Length; i++)
        {
            TreeSprite tree = SampleSceneBuilder.CreateTree(decor, OnTile(trees[i][0], trees[i][1]), 300 + i, sprites);
            tree.leaves = Color.HSVToRGB(0.24f + 0.02f * (i % 4), 0.6f, 0.55f);
            tree.Refresh();
        }

        // Sunset, so the lanterns are just coming on.
        var cycle = Object.FindAnyObjectByType<DayNightCycle>();
        cycle.hour = 18.3f;
        cycle.Apply();
        EditorSceneManager.SaveScene(map.gameObject.scene);
    }

    static void PaintIsle(PaintedMap map)
    {
        string TileName(char c) => c switch
        {
            >= '1' and <= '9' => $"Level {c}",
            '^' => "Ramp North",
            'w' => "Water",
            'd' => "Dirt",
            's' => "Stone Floor",
            _ => null, // level 0 or grass: plain ground, nothing to paint
        };

        void Paint(string[] rows)
        {
            for (int row = 0; row < rows.Length; row++)
                for (int x = 0; x < rows[row].Length; x++)
                {
                    string name = TileName(rows[row][x]);
                    if (name == null) continue;
                    MapTile tile = LoadTile(name);
                    Tilemap layer = tile.IsSurface ? map.surfaceLayer : map.heightLayer;
                    layer.SetTile(new Vector3Int(IsleLeft + x, rows.Length - 1 - row, 0), tile); // top row = north
                }
        }

        Paint(IsleHeight);
        Paint(IsleSurface);
        map.Rebuild();
    }

    // The map: a grid lying flat on the ground with the two painted layers, and the terrain built from them.
    static PaintedMap CreateMap(Material groundMaterial, Material rockMaterial)
    {
        var mapObject = new GameObject("Map");
        var grid = mapObject.AddComponent<Grid>();
        grid.cellSize = Vector3.one;
        grid.cellSwizzle = GridLayout.CellSwizzle.XZY; // lie flat: the grid's rows run along the ground (z)

        var terrainObject = new GameObject("Terrain");
        terrainObject.transform.SetParent(mapObject.transform, false);
        var terrain = terrainObject.AddComponent<TileTerrain>();
        terrain.rows = new string[0];
        terrain.grass = Mountain.Part("Grass", terrainObject.transform, groundMaterial, SurfaceTexture.Pattern.Grass, new Color(0.35f, 0.6f, 0.3f));
        terrain.dirt = Mountain.Part("Dirt", terrainObject.transform, groundMaterial, SurfaceTexture.Pattern.Dirt, new Color(0.5f, 0.38f, 0.25f));
        terrain.stoneFloor = Mountain.Part("Stone Floor", terrainObject.transform, rockMaterial, SurfaceTexture.Pattern.Stone, new Color(0.62f, 0.6f, 0.58f));
        terrain.cliffs = Mountain.Part("Cliffs", terrainObject.transform, rockMaterial, SurfaceTexture.Pattern.Stone, new Color(0.5f, 0.5f, 0.55f));

        var map = mapObject.AddComponent<PaintedMap>();
        map.heightLayer = Layer("Height", mapObject.transform);
        map.surfaceLayer = Layer("Surface", mapObject.transform);
        map.terrain = terrain;
        map.waterMaterial = LoadMaterial("Water");
        return map;
    }

    // A painted layer. It has no TilemapRenderer: the tiles are only data, and the terrain is what you see.
    static Tilemap Layer(string name, Transform map)
    {
        var layer = new GameObject(name);
        layer.transform.SetParent(map, false);
        return layer.AddComponent<Tilemap>();
    }

    // A small example to start from (or erase): a two-level hill with ramps, a path, a stone square and a pond.
    static void PaintExample(PaintedMap map)
    {
        void Fill(string brush, int x0, int y0, int x1, int y1)
        {
            MapTile tile = LoadTile(brush);
            Tilemap layer = tile.IsSurface ? map.surfaceLayer : map.heightLayer;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    layer.SetTile(new Vector3Int(x, y, 0), tile);
        }

        Fill("Level 1", 2, 3, 9, 9);
        Fill("Level 2", 4, 6, 8, 9);
        Fill("Ramp North", 5, 3, 5, 3);   // ground up to level 1
        Fill("Ramp North", 5, 5, 5, 5);   // level 1 up to level 2
        Fill("Dirt", 5, 0, 5, 6);         // a path up the ramps
        Fill("Stone Floor", 5, 7, 7, 8);  // a little paved square on top
        Fill("Water", -6, 2, -3, 5);      // a pond
        map.Rebuild();
    }

    // ---------- The Map Palette ----------

    [MenuItem("Tools/2D-HD/Rebuild Map Palette")]
    static void RebuildPalette()
    {
        MakePalette();
        Debug.Log($"Made {PalettePath}. Open it in Window > 2D > Tile Palette.");
    }

    // Makes (or updates) a tile asset and an icon for every brush, and lays them out in the palette.
    static GameObject MakePalette()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Map");
        if (!AssetDatabase.IsValidFolder(TileFolder)) AssetDatabase.CreateFolder(Folder, "Tiles");

        if (!AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath))
            GridPaletteUtility.CreateNewPalette(Folder, "Map Palette", GridLayout.CellLayout.Rectangle,
                GridPalette.CellSizing.Automatic, Vector3.one, GridLayout.CellSwizzle.XYZ);

        GameObject contents = PrefabUtility.LoadPrefabContents(PalettePath);
        Tilemap paletteTiles = contents.GetComponentInChildren<Tilemap>();
        paletteTiles.ClearAllTiles();
        foreach (var brush in Brushes)
        {
            MapTile tile = LoadTile(brush.name);
            if (!tile)
            {
                tile = ScriptableObject.CreateInstance<MapTile>();
                AssetDatabase.CreateAsset(tile, $"{TileFolder}/{brush.name}.asset");
            }
            tile.symbol = brush.symbol;
            tile.icon = MakeIcon(brush.name, brush.symbol);
            EditorUtility.SetDirty(tile);
            paletteTiles.SetTile(new Vector3Int(brush.column, -brush.row, 0), tile); // rows go down the palette
        }
        PrefabUtility.SaveAsPrefabAsset(contents, PalettePath);
        PrefabUtility.UnloadPrefabContents(contents);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
    }

    static MapTile LoadTile(string name) => AssetDatabase.LoadAssetAtPath<MapTile>($"{TileFolder}/{name}.asset");
    static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");

    // ---------- Icons ----------

    // A 16x16 pixel-art icon: surfaces show a patch of their texture; levels are shades of gray with
    // their number (lighter = higher); ramps are dirt with an arrow. Saved as a PNG sprite.
    static Sprite MakeIcon(string name, string symbol)
    {
        var icon = new PixelImage(16, 16);
        char s = symbol[0];
        if (s == 'g' || s == 'd' || s == 's') CopyPatch(icon, s == 'g' ? PixelArt.Grass(0, new Color(0.35f, 0.6f, 0.3f))
                                                          : s == 'd' ? PixelArt.Dirt(0, new Color(0.5f, 0.38f, 0.25f))
                                                          : PixelArt.Stone(3, new Color(0.62f, 0.6f, 0.58f)));
        else if (s == 'w') Water(icon);
        else if (char.IsDigit(s)) Fill(icon, Color.Lerp(new Color(0.2f, 0.22f, 0.28f), new Color(0.8f, 0.82f, 0.88f), (s - '0') / 5f));
        else Fill(icon, new Color(0.5f, 0.38f, 0.25f));

        if (s != 'g' && s != 'd' && s != 's' && s != 'w')
        {
            Color ink = char.IsDigit(s) && s >= '3' ? Color.black : Color.white; // readable on dark and light grays
            DrawGlyph(icon, Glyph(s), ink);
        }
        Border(icon);

        string path = $"{TileFolder}/{name}.png";
        var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        texture.SetPixels32(icon.Pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16f; // one icon = one palette cell
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void Fill(PixelImage image, Color color)
    {
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = color;
    }

    static void CopyPatch(PixelImage icon, PixelImage texture)
    {
        for (int y = 0; y < icon.Height; y++)
            for (int x = 0; x < icon.Width; x++)
                icon[x, y] = texture[x, y];
    }

    static void Water(PixelImage icon)
    {
        Fill(icon, new Color(0.15f, 0.35f, 0.6f));
        foreach (var (x, y) in new[] { (3, 11), (4, 11), (5, 11), (9, 6), (10, 6), (11, 6), (6, 3), (7, 3) })
            icon[x, y] = new Color(0.8f, 0.92f, 1f); // a few glints
    }

    static void Border(PixelImage icon)
    {
        Color32 edge = new Color(0f, 0f, 0f, 1f);
        for (int i = 0; i < 16; i++)
        {
            icon[i, 0] = icon[i, 15] = edge;
            icon[0, i] = icon[15, i] = edge;
        }
    }

    // A tiny font: digits are 3x5 pixels, arrows 5x5, drawn twice as big in the middle of the icon.
    static string[] Glyph(char c) => c switch
    {
        '0' => new[] { "###", "#.#", "#.#", "#.#", "###" },
        '1' => new[] { ".#.", "##.", ".#.", ".#.", "###" },
        '2' => new[] { "###", "..#", "###", "#..", "###" },
        '3' => new[] { "###", "..#", "###", "..#", "###" },
        '4' => new[] { "#.#", "#.#", "###", "..#", "..#" },
        '5' => new[] { "###", "#..", "###", "..#", "###" },
        '^' => new[] { "..#..", ".###.", "#.#.#", "..#..", "..#.." },
        'v' => new[] { "..#..", "..#..", "#.#.#", ".###.", "..#.." },
        '<' => new[] { "..#..", ".#...", "#####", ".#...", "..#.." },
        '>' => new[] { "..#..", "...#.", "#####", "...#.", "..#.." },
        _ => new[] { "#" },
    };

    static void DrawGlyph(PixelImage icon, string[] rows, Color ink)
    {
        int width = rows[0].Length * 2, height = rows.Length * 2;
        int left = (16 - width) / 2, bottom = (16 - height) / 2;
        for (int row = 0; row < rows.Length; row++)
            for (int col = 0; col < rows[row].Length; col++)
            {
                if (rows[row][col] != '#') continue;
                int y = bottom + (rows.Length - 1 - row) * 2; // the top row of text is the top of the icon
                int x = left + col * 2;
                icon[x, y] = icon[x + 1, y] = icon[x, y + 1] = icon[x + 1, y + 1] = ink;
            }
    }
}
