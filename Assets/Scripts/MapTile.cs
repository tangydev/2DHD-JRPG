using UnityEngine;
using UnityEngine.Tilemaps;

// One brush in the Map Palette, like "Level 2", "Ramp North" or "Water". It doesn't draw anything in
// the world itself: it's a symbol that PaintedMap reads and turns into terrain. The icon is only for
// showing it in the Tile Palette window.
//   Height brushes:  0-9 = a level, ^ v < > = a ramp climbing north, south, west or east (see TileTerrain)
//   Surface brushes: g = grass, d = dirt, s = stone floor, w = water
[CreateAssetMenu(menuName = "2D-HD/Map Tile")]
public class MapTile : TileBase
{
    [Tooltip("What this brush means. Height: 0-9 or ^ v < >. Surface: g, d, s or w.")]
    public string symbol = "0";
    [Tooltip("How it looks in the Tile Palette.")]
    public Sprite icon;

    public char Symbol => string.IsNullOrEmpty(symbol) ? '.' : symbol[0];

    // Surface brushes go on the Surface layer, everything else on the Height layer (see MapBrush).
    public bool IsSurface => "gdsw".IndexOf(Symbol) >= 0;

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        tileData.sprite = icon;
        tileData.color = Color.white;
        tileData.flags = TileFlags.LockColor;
        tileData.colliderType = Tile.ColliderType.None;
    }
}
