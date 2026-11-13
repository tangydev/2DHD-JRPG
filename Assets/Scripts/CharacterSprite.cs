using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// A customizable pixel-art character. Change the colors in the Inspector (even during Play mode)
// and the sprite is redrawn instantly. Right-click the component header for "Randomize Colors"
// and "Save Sprite Sheet PNG".
public class CharacterSprite : PixelSprite
{
    protected override bool FadesNearPlayer => false; // characters stay solid, so the player and party are always visible

    [Header("Colors")]
    public Color hair = new(0.45f, 0.25f, 0.12f);
    public Color skin = new(1f, 0.8f, 0.65f);
    public Color shirt = new(0.2f, 0.4f, 0.8f);
    public Color pants = new(0.3f, 0.25f, 0.2f);
    public Color shoes = new(0.25f, 0.15f, 0.1f);

    [Header("Animation")]
    public float walkFramesPerSecond = 8f;

    // The character template, drawn facing right. Legend:
    // O outline, H hair, S skin, E eyes, T shirt, B belt, P pants, F shoes, '.' transparent
    static readonly string[] Body =
    {
        "................",
        "....OOOOOO......",
        "...OHHHHHHO.....",
        "..OHHHHHHHHO....",
        "..OHHHHHHHHHO...",
        "..OHHHSSSSSSO...",
        "..OHHSSSESSEO...",
        "..OHHSSSESSEO...",
        "...OHSSSSSSO....",
        "....OOOSSOO.....",
        "....OTTTTTTO....",
        "...OTTTTTTTTO...",
        "..OTOTTTTTTOTO..",
        "..OSOTTTTTTOSO..",
        "...OOBBBBBBOO...",
    };

    // Only the legs change between frames.
    static readonly string[] IdleLegs =
    {
        "....OPPPPPPO....",
        "....OPPOOPPO....",
        "....OPPOOPPO....",
        "....OFFOOFFO....",
        "....OOOOOOOO....",
    };
    static readonly string[] StrideLegs =
    {
        "....OPPPPPPO....",
        "...OPPOOOOPPO...",
        "..OPPO....OPPO..",
        "..OFFO....OFFO..",
        "..OOOO....OOOO..",
    };
    static readonly string[] PassLegs =
    {
        "....OPPPPPPO....",
        ".....OPPPPO.....",
        ".....OPPPPO.....",
        ".....OFFFFO.....",
        ".....OOOOOO.....",
    };

    Texture2D idle, stride, pass;
    float walkTime;
    bool walking;
    Vector3 worldDirection = Vector3.right;

    public override void SetVelocity(Vector3 velocity)
    {
        walking = velocity.sqrMagnitude > 0.01f;
        // Remember the world direction; which way to flip is worked out each frame from the camera.
        if (walking) worldDirection = velocity;
    }

    protected override void Generate()
    {
        idle = MakeTexture(BuildFrame(IdleLegs));
        stride = MakeTexture(BuildFrame(StrideLegs));
        pass = MakeTexture(BuildFrame(PassLegs));
        Show(idle);
    }

    protected override void LateUpdate()
    {
        if (Application.isPlaying && idle)
        {
            // Face left or right depending on which way we point across the screen.
            if (Camera.main)
            {
                float sideways = Vector3.Dot(worldDirection, Camera.main.transform.right);
                if (Mathf.Abs(sideways) > 0.1f) flipX = sideways < 0f;
            }

            walkTime = walking ? walkTime + Time.deltaTime : 0f;
            int frame = (int)(walkTime * walkFramesPerSecond) % 2;
            Show(!walking ? idle : frame == 0 ? stride : pass);
        }
        base.LateUpdate();
    }

    PixelImage BuildFrame(string[] legs)
    {
        var palette = new Dictionary<char, Color32>
        {
            ['O'] = new Color(0.1f, 0.09f, 0.12f),
            ['E'] = new Color(0.1f, 0.1f, 0.2f),
            ['B'] = new Color(0.5f, 0.35f, 0.15f),
            ['H'] = hair,
            ['S'] = skin,
            ['T'] = shirt,
            ['P'] = pants,
            ['F'] = shoes,
        };
        return PixelArt.FromRows(Body.Concat(legs).ToArray(), palette);
    }

    [ContextMenu("Randomize Colors")]
    void RandomizeColors()
    {
        RecordUndo("Randomize Colors");
        hair = Random.ColorHSV(0f, 1f, 0.3f, 0.9f, 0.2f, 1f);
        shirt = Random.ColorHSV(0f, 1f, 0.4f, 0.9f, 0.4f, 0.9f);
        pants = Random.ColorHSV(0f, 1f, 0.2f, 0.6f, 0.2f, 0.5f);
        Refresh();
    }

    [ContextMenu("Save Sprite Sheet PNG")]
    void SaveSpriteSheet()
    {
        string path = Path.Combine(Application.dataPath, "Generated", name + "_sheet.png");
        PixelArt.SaveSpriteSheet(new[] { BuildFrame(IdleLegs), BuildFrame(StrideLegs), BuildFrame(PassLegs) }, path);
        Debug.Log("Saved sprite sheet to " + path);
#if UNITY_EDITOR
        UnityEditor.AssetDatabase.Refresh();
#endif
    }
}
