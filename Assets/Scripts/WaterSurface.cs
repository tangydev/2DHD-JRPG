using UnityEngine;

// A pixel-art pond or waterfall on a Quad, drawn by the PixelWater shader.
//  - Pond: lay the Quad flat (90 degrees on X) and scale it in whole tiles, like 6 x 4. A lumpy pond
//    with a muddy bank is generated to fit, flat along the back edge so it can sit against a cliff.
//    In Play mode it blocks the tiles it covers, so you can't walk on water.
//  - Waterfall: stand the Quad upright. The shader animates the falling water; nothing is generated.
//  - Painted water (see PaintedMap) hands over its own shape with UseShape instead.
[ExecuteAlways, RequireComponent(typeof(MeshRenderer))]
public class WaterSurface : MonoBehaviour
{
    public enum Kind { Pond, Waterfall }

    public Kind kind = Kind.Pond;
    [Tooltip("Pond only: each seed gives a different shoreline.")]
    public int seed = 0;

    Texture2D shape;
    GameObject blockers;
    PixelImage givenShape; // from UseShape; otherwise a pond is generated from the seed
    bool dirty;

    // Call this after changing settings from code, so it gets regenerated.
    public void Refresh() => dirty = true;

    // Use this shape (made with PixelArt.WaterShape) instead of generating a pond. Applies right away.
    public void UseShape(PixelImage image)
    {
        givenShape = image;
        Apply();
    }

    void OnEnable() => Apply();
    void OnValidate() => dirty = true; // applied in Update, see PixelSprite.OnValidate
    void OnDisable() => Cleanup();

    void Update()
    {
        if (dirty) Apply();
    }

    void Apply()
    {
        dirty = false;
        Cleanup();

        // The shader works in art pixels, so tell it how many fit across the Quad.
        Vector3 scale = transform.lossyScale;
        int width = Mathf.RoundToInt(scale.x * PixelSprite.PixelsPerUnit);
        int height = Mathf.RoundToInt(scale.y * PixelSprite.PixelsPerUnit);
        var block = new MaterialPropertyBlock();
        block.SetVector("_ArtSize", new Vector4(width, height));

        if (kind == Kind.Pond)
        {
            PixelImage image = givenShape ?? PixelArt.PondShape(width, height, seed);
            shape = PixelArt.ToTexture(image);
            block.SetTexture("_BaseMap", shape);
            if (Application.isPlaying) BlockWaterTiles(image);
        }
        GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }

    // Puts an invisible box on every tile whose center is water. The player's pathfinding treats
    // any collider as blocked, so that's all it takes.
    void BlockWaterTiles(PixelImage image)
    {
        blockers = new GameObject("Water Blockers") { hideFlags = HideFlags.HideAndDontSave };
        int ppu = (int)PixelSprite.PixelsPerUnit;
        for (int ty = 0; ty < image.Height / ppu; ty++)
            for (int tx = 0; tx < image.Width / ppu; tx++)
            {
                Color32 c = image[tx * ppu + ppu / 2, ty * ppu + ppu / 2];
                if (c.a == 0 || c.g > 0) continue; // dry land, or the muddy bank (which you can walk on)

                // A Quad's local position runs from -0.5 to 0.5, so this is the tile's center in the world.
                var local = new Vector3((tx + 0.5f) * ppu / image.Width - 0.5f, (ty + 0.5f) * ppu / image.Height - 0.5f, 0f);
                Vector3 center = transform.TransformPoint(local);
                blockers.AddComponent<BoxCollider>().center = center + Vector3.up * 0.5f; // standing on the water
            }
    }

    void Cleanup()
    {
        if (shape)
        {
            if (Application.isPlaying) Destroy(shape);
            else DestroyImmediate(shape);
        }
        if (blockers) Destroy(blockers); // only ever made in Play mode
    }
}
