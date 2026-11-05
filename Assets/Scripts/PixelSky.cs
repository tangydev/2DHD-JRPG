using UnityEngine;

// A generated pixel-art sky, used as the scene's skybox.
//
// Why this is cheap: the night sky (gradient + stars) is drawn ONCE into a texture (a panorama: x = compass
// direction, y = up/down). After that it's the Skybox/PixelSky shader sampling that texture, which is
// one extra draw per frame. The shader adds the day sky, sunsets, the sun, the moon and the clouds on
// top, following the time set by DayNightCycle. This script does nothing in Update during play.
// Point filtering and no mipmaps keep every texel a crisp, chunky "art pixel".
//
// The camera's Clear Flags must be set to Skybox for it to show.
[ExecuteAlways]
public class PixelSky : MonoBehaviour
{
    [Tooltip("Panorama width in texels (height is half). Smaller = chunkier pixels and less memory. 2048 = 8 MB, 1024 = 2 MB.")]
    public int width = 2048;
    public int seed = 0;

    [Header("Night Sky")]
    public Color horizonColor = new(0.05f, 0.05f, 0.08f);
    public Color zenithColor = new(0f, 0f, 0f);
    [Tooltip("Number of visible color steps from horizon to top. Fewer = more retro.")]
    [Range(3, 16)] public int bands = 8;

    [Header("Stars")]
    [Tooltip("Stars over the whole sphere. Only a small slice is on screen at once.")]
    public int starCount = 12000;
    [Range(0f, 0.2f), Tooltip("Fraction of stars that are bright with a little cross shape.")]
    public float brightStars = 0.04f;
    [Range(0f, 1f), Tooltip("Fraction of stars that twinkle.")]
    public float twinklingStars = 0.2f;
    public float twinkleSpeed = 1.5f;
    [Range(0f, 1f), Tooltip("How much a twinkling star dims. Keep it low for a subtle effect.")]
    public float twinkleAmount = 0.35f;

    [Header("Day Sky (needs a DayNightCycle)")]
    public Color dayHorizon = new(0.7f, 0.85f, 0.95f);
    public Color dayZenith = new(0.25f, 0.5f, 0.9f);
    public Color sunsetColor = new(1f, 0.5f, 0.25f);
    public Color cloudsByDay = Color.white;
    public Color cloudsByNight = new(0.16f, 0.17f, 0.25f);

    [Header("Painted Moon")]
    [Tooltip("A moon painted into the night sky. Turn it off when a DayNightCycle moves its own moon.")]
    public bool moon = true;
    [Tooltip("Compass direction, in degrees (0-360).")]
    public float moonAngle = 40f;
    [Tooltip("Degrees above the horizon.")]
    public float moonElevation = 14f;
    [Tooltip("Radius in texels.")]
    public int moonRadius = 18;

    [Tooltip("Filled in automatically. Only needed if you make a build (it keeps the shader from being stripped).")]
    public Shader shader;

    static readonly Color32[] StarColors =
    {
        new(255, 255, 255, 255), new(255, 240, 200, 255), new(190, 210, 255, 255),
    };

    Texture2D texture;
    Material material, previousSkybox;
    bool dirty;

    void Reset() => shader = Shader.Find("Skybox/PixelSky");
    // Call this after changing settings from code, so the sky gets redrawn.
    public void Refresh() => dirty = true;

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
        // Also replaces a stale shader saved on an older version of this component.
        if (!shader || shader.name != "Skybox/PixelSky") shader = Shader.Find("Skybox/PixelSky");
        if (!shader)
        {
            Debug.LogWarning("PixelSky: shader Skybox/PixelSky not found (check Assets/Shaders).");
            return;
        }

        texture = new Texture2D(width, width / 2, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
            hideFlags = HideFlags.HideAndDontSave, // generated at runtime, never saved into the scene
        };
        texture.SetPixels32(Generate());
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true); // frees the CPU copy

        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_MainTex", texture);
        material.SetFloat("_TwinkleSpeed", twinkleSpeed);
        material.SetFloat("_TwinkleAmount", twinkleAmount);
        material.SetFloat("_Bands", bands);
        material.SetColor("_DayHorizon", dayHorizon);
        material.SetColor("_DayZenith", dayZenith);
        material.SetColor("_SunsetColor", sunsetColor);
        material.SetColor("_CloudDay", cloudsByDay);
        material.SetColor("_CloudNight", cloudsByNight);
        previousSkybox = RenderSettings.skybox;
        RenderSettings.skybox = material;
    }

    Color32[] Generate()
    {
        int w = width, h = width / 2;
        var pixels = new Color32[w * h];
        var random = new System.Random(seed);

        // 1. Gradient, brightest at the horizon (middle row) and darker toward straight up/down.
        //    It's cut into flat bands, with a checkerboard dither on the upper half of each band.
        // Alpha is the star "twinkle ID" (see the shader), so the sky itself uses 0.
        var palette = new Color32[bands + 1];
        for (int b = 0; b <= bands; b++)
        {
            Color c = Color.Lerp(horizonColor, zenithColor, b / (float)bands);
            palette[b] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), 0);
        }

        for (int y = 0; y < h; y++)
        {
            float t = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f; // 0 at the horizon, 1 at the poles
            float bandPos = Mathf.Pow(t, 0.6f) * bands;
            int band = Mathf.FloorToInt(bandPos);
            bool upperHalf = bandPos - band > 0.5f;
            for (int x = 0; x < w; x++)
            {
                int b = upperHalf && ((x + y) & 1) == 0 ? band + 1 : band;
                pixels[y * w + x] = palette[Mathf.Min(b, bands)];
            }
        }

        // 2. Stars. Picking a random point on the sphere (not a random pixel) keeps them evenly
        //    spread; a random pixel would bunch them up at the poles where the panorama is stretched.
        for (int i = 0; i < starCount; i++)
        {
            float sinLat = (float)(random.NextDouble() * 2.0 - 1.0);
            float latitude = Mathf.Asin(sinLat) * Mathf.Rad2Deg;
            int x = random.Next(w);
            int y = Mathf.Clamp((int)((latitude / 180f + 0.5f) * h), 0, h - 1);

            // Haze: fewer stars right at the horizon.
            if (random.NextDouble() > Mathf.Clamp01(Mathf.Abs(latitude) / 20f)) continue;

            Color32 color = StarColors[random.Next(StarColors.Length)];
            byte twinkleId = random.NextDouble() < twinklingStars ? (byte)random.Next(1, 256) : (byte)0;
            if (random.NextDouble() < brightStars)
            {
                // A bright star: a center plus four neighbors, like a tiny cross.
                SetPixel(pixels, w, h, x, y, Dim(color, 1f, twinkleId));
                Color32 arm = Dim(color, 0.55f, twinkleId);
                SetPixel(pixels, w, h, x - 1, y, arm);
                SetPixel(pixels, w, h, x + 1, y, arm);
                SetPixel(pixels, w, h, x, y - 1, arm);
                SetPixel(pixels, w, h, x, y + 1, arm);
            }
            else SetPixel(pixels, w, h, x, y, Dim(color, 0.4f + 0.6f * (float)random.NextDouble(), twinkleId));
        }

        if (moon) DrawMoon(pixels, w, h);
        return pixels;
    }

    // A pale disc with a second disc cut out of it, which leaves a crescent.
    void DrawMoon(Color32[] pixels, int w, int h)
    {
        int cx = Mathf.RoundToInt(moonAngle / 360f * w);
        int cy = Mathf.Clamp(Mathf.RoundToInt((moonElevation / 180f + 0.5f) * h), 0, h - 1);
        int r = moonRadius;
        int glow = r + r / 2;
        var lit = new Color32(250, 245, 220, 0);
        var halo = new Color32(70, 75, 95, 0);

        for (int dy = -glow; dy <= glow; dy++)
            for (int dx = -glow; dx <= glow; dx++)
            {
                int dist2 = dx * dx + dy * dy;
                bool inMoon = dist2 <= r * r;
                bool inShadow = (dx - r / 3) * (dx - r / 3) + (dy - r / 4) * (dy - r / 4) <= r * r * 0.8f;
                if (inMoon && !inShadow) SetPixel(pixels, w, h, cx + dx, cy + dy, lit);
                else if (!inMoon && dist2 <= glow * glow && ((dx + dy) & 1) == 0)
                    SetPixel(pixels, w, h, cx + dx, cy + dy, halo); // dithered glow
            }
    }

    static void SetPixel(Color32[] pixels, int w, int h, int x, int y, Color32 color)
    {
        if (y < 0 || y >= h) return;
        pixels[y * w + (x % w + w) % w] = color; // x wraps around, the panorama is a loop
    }

    // Scales a color's brightness. The alpha slot carries the star's twinkle ID.
    static Color32 Dim(Color32 c, float amount, byte twinkleId) =>
        new((byte)(c.r * amount), (byte)(c.g * amount), (byte)(c.b * amount), twinkleId);

    void Cleanup()
    {
        if (material && RenderSettings.skybox == material) RenderSettings.skybox = previousSkybox;
        DestroyObject(material);
        DestroyObject(texture);
    }

    static void DestroyObject(Object o)
    {
        if (!o) return;
        if (Application.isPlaying) Object.Destroy(o);
        else DestroyImmediate(o);
    }
}
