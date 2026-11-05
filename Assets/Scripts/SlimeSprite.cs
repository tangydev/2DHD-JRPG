using UnityEngine;

// A little slime party member (a nod to Dragon Quest). It breathes slowly while it waits, and squishes
// once per step as it hops after you.
public class SlimeSprite : PixelSprite
{
    public Color color = new(0.35f, 0.65f, 1f);

    Texture2D tall, squashed;
    bool moving;
    float bounce;

    public override void SetVelocity(Vector3 velocity) => moving = velocity.sqrMagnitude > 0.01f;

    protected override void Generate()
    {
        tall = MakeTexture(PixelArt.Slime(color, squashed: false));
        squashed = MakeTexture(PixelArt.Slime(color, squashed: true));
        Show(tall);
    }

    protected override void LateUpdate()
    {
        if (Application.isPlaying && tall)
        {
            // Swap between the two frames: one squish per 0.3 s step while hopping, slow breaths while still.
            bounce += Time.deltaTime * (moving ? 6.7f : 1.5f);
            Show((int)bounce % 2 == 0 ? tall : squashed);
        }
        base.LateUpdate();
    }
}
