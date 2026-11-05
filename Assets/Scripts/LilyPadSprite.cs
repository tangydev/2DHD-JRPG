using UnityEngine;

// A lily pad floating on water. To lay it flat, turn off Face Camera and rotate the object 90 degrees on X.
public class LilyPadSprite : PixelSprite
{
    public int seed = 1;

    protected override void Generate() => Show(MakeTexture(PixelArt.LilyPad(seed)));
}
