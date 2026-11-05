using UnityEngine;

// A procedurally generated tree. Each seed gives a different shape.
// Right-click the component header and choose "Randomize Seed" to reroll it.
public class TreeSprite : PixelSprite
{
    public int seed = 1;
    public Color leaves = new(0.3f, 0.6f, 0.25f);
    public Color trunk = new(0.45f, 0.3f, 0.2f);

    protected override void Generate() => Show(MakeTexture(PixelArt.Tree(seed, leaves, trunk)));

    [ContextMenu("Randomize Seed")]
    void RandomizeSeed()
    {
        RecordUndo("Randomize Seed");
        seed = Random.Range(0, 100000);
        Refresh();
    }
}
