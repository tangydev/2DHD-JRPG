using UnityEngine;

// The wooden post of a torch. The flame on top is a separate FlameSprite.
public class TorchSprite : PixelSprite
{
    public Color wood = new(0.45f, 0.3f, 0.18f);

    protected override void Generate() => Show(MakeTexture(PixelArt.TorchPost(wood)));
}
