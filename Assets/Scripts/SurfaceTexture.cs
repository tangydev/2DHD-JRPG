using UnityEngine;

// Puts a generated, tiling pixel-art texture (grass or stone) on the ground or a 3D object.
// Its material needs "World Pixels" turned on (PixelLit shader): the shader then lays the texture out
// at PixelsPerUnit pixels per world unit on every face, so its pixels are the same size as the sprites'.
[ExecuteAlways, RequireComponent(typeof(MeshRenderer))]
public class SurfaceTexture : MonoBehaviour
{
    public enum Pattern { Grass, Stone, Dirt }

    public Pattern pattern = Pattern.Grass;
    public int seed = 0;
    public Color color = new(0.35f, 0.6f, 0.3f);

    Texture2D texture;
    bool dirty;

    // Call this after changing settings from code, so the texture gets redrawn.
    public void Refresh() => dirty = true;

    void OnEnable() => Apply();
    void OnValidate() => dirty = true; // applied in Update, see PixelSprite.OnValidate
    void OnDisable() => DestroyTexture();

    void Update()
    {
        if (dirty) Apply();
    }

    void Apply()
    {
        dirty = false;
        DestroyTexture();
        PixelImage image = pattern switch
        {
            Pattern.Grass => PixelArt.Grass(seed, color),
            Pattern.Stone => PixelArt.Stone(seed, color),
            _ => PixelArt.Dirt(seed, color),
        };
        texture = PixelArt.ToTexture(image, TextureWrapMode.Repeat);

        var block = new MaterialPropertyBlock();
        block.SetTexture("_BaseMap", texture);
        block.SetVector("_ArtSize", new Vector4(image.Width, image.Height)); // the shader uses this to size the tiles
        GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }

    void DestroyTexture()
    {
        if (!texture) return;
        if (Application.isPlaying) Destroy(texture);
        else DestroyImmediate(texture);
    }
}
