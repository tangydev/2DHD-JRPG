using UnityEngine;

// An animated pixel-art flame. Its material has "Glow" turned up, so it's brighter than white and Bloom
// makes it shine. It doesn't cast a shadow (set castShadow off), since it's made of light.
public class FlameSprite : PixelSprite
{
    public int frameCount = 4;
    public float framesPerSecond = 10f;

    Texture2D[] frames;

    protected override void Generate()
    {
        frames = new Texture2D[frameCount];
        for (int i = 0; i < frameCount; i++)
            frames[i] = MakeTexture(PixelArt.Flame(i));
        Show(frames[0]);
    }

    protected override void LateUpdate()
    {
        if (Application.isPlaying && frames != null && frames.Length > 0)
        {
            // The position offset keeps neighboring torches from flickering in sync.
            float offset = Mathf.Abs(transform.position.x * 3.7f + transform.position.z * 1.3f);
            int frame = (int)(Time.time * framesPerSecond + offset) % frames.Length;
            Show(frames[frame]);
        }
        base.LateUpdate();
    }
}
