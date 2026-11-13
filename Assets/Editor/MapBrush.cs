using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;

// The Tile Palette's default brush in this project. On a PaintedMap it puts each brush on the right
// layer by itself: height brushes (levels, ramps) on Height, surface brushes (grass, water...) on
// Surface. So you just pick a brush and paint, whichever layer is selected. Erasing clears both layers,
// back to plain grass. On any other Tilemap it paints like the normal brush.
[CustomGridBrush(false, false, true, "Map Brush")]
public class MapBrush : GridBrush
{
    public override void BoxFill(GridLayout grid, GameObject target, BoundsInt area) =>
        base.BoxFill(grid, LayerFor(target, "Paint Map"), area);

    public override void FloodFill(GridLayout grid, GameObject target, Vector3Int position) =>
        base.FloodFill(grid, LayerFor(target, "Fill Map"), position);

    public override void BoxErase(GridLayout grid, GameObject target, BoundsInt area)
    {
        PaintedMap map = target ? target.GetComponentInParent<PaintedMap>() : null;
        if (!map)
        {
            base.BoxErase(grid, target, area);
            return;
        }
        RecordUndo(map, "Erase Map");
        base.BoxErase(grid, map.heightLayer.gameObject, area);
        base.BoxErase(grid, map.surfaceLayer.gameObject, area);
    }

    // The layer the brush's tile belongs on. Not a PaintedMap (or not a map tile): the layer you picked.
    GameObject LayerFor(GameObject target, string action)
    {
        PaintedMap map = target ? target.GetComponentInParent<PaintedMap>() : null;
        if (!map || cellCount == 0 || cells[0].tile is not MapTile tile) return target;
        RecordUndo(map, action);
        return (tile.IsSurface ? map.surfaceLayer : map.heightLayer).gameObject;
    }

    // So Ctrl/Cmd+Z undoes the paint on whichever layer it actually went to.
    static void RecordUndo(PaintedMap map, string action) =>
        Undo.RegisterCompleteObjectUndo(new Object[] { map.heightLayer, map.surfaceLayer }, action);
}

// Unity's brush editor only registers itself for the plain GridBrush, not for brushes built on it.
// Without this, the Map Brush gets a bare editor that lists no Tilemaps to paint on.
[CustomEditor(typeof(MapBrush))]
public class MapBrushEditor : GridBrushEditor { }
