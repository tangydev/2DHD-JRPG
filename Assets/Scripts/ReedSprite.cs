using UnityEngine;

// A clump of reeds and cattails for the edge of the water. Each seed gives a different clump.
public class ReedSprite : PixelSprite
{
    public int seed = 1;

    protected override void Generate() => Show(MakeTexture(PixelArt.Reeds(seed)));
}
