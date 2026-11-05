using System.Collections.Generic;
using System.IO;
using UnityEngine;

// A small grid of "art pixels". Every sprite is built as a PixelImage first,
// then turned into a texture for display (or saved to disk as a PNG).
public class PixelImage
{
    public readonly int Width, Height;
    public readonly Color32[] Pixels; // row 0 is the bottom, same as Unity textures

    public PixelImage(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Color32[width * height]; // starts fully transparent
    }

    public Color32 this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }
}

// The "art generator". Everything here is plain code that produces pixel art:
// characters drawn from text templates, plus procedural trees and grass.
public static class PixelArt
{
    // Each art pixel becomes an NxN block in the final texture. With bilinear filtering this keeps
    // pixels crisp while letting them slide smoothly across the screen. Plain point filtering
    // "shimmers" when the camera moves by less than one pixel.
    public const int Upscale = 8;

    static readonly Color32 Outline = new Color(0.1f, 0.09f, 0.12f);

    public static Texture2D ToTexture(PixelImage image, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        int w = image.Width * Upscale, h = image.Height * Upscale;
        var big = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                big[y * w + x] = image[x / Upscale, y / Upscale];

        var texture = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = wrap,
            anisoLevel = 4,
            hideFlags = HideFlags.HideAndDontSave, // generated at runtime, never saved into the scene
        };
        texture.SetPixels32(big);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return texture;
    }

    // Copies an imported texture (like a sprite sheet PNG) into a PixelImage.
    // The texture needs "Read/Write" enabled in its import settings (see PixelArtImporter).
    public static PixelImage FromTexture(Texture2D texture)
    {
        var image = new PixelImage(texture.width, texture.height);
        texture.GetPixels32().CopyTo(image.Pixels, 0);
        return image;
    }

    // Builds an image from text rows (top row first). Each character is looked up in the
    // palette; anything not in the palette (like '.') stays transparent.
    public static PixelImage FromRows(string[] rows, Dictionary<char, Color32> palette)
    {
        var image = new PixelImage(rows[0].Length, rows.Length);
        for (int row = 0; row < rows.Length; row++)
            for (int x = 0; x < image.Width; x++)
                if (palette.TryGetValue(rows[row][x], out var color))
                    image[x, image.Height - 1 - row] = color;
        return image;
    }

    // A round, leafy tree: a trunk plus a few overlapping circles shaded as if lit from the top-left.
    // The same seed always gives the same tree.
    public static PixelImage Tree(int seed, Color leaves, Color trunk)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(32, 40);
        Color32 light = Color.Lerp(leaves, new Color(1f, 1f, 0.6f), 0.35f);
        Color32 dark = Shade(leaves, 0.6f);

        // Trunk: tall enough to always reach into the leaves (which are drawn over it).
        for (int y = 0; y < 22; y++)
            for (int x = 14; x < 18; x++)
                image[x, y] = x == 14 ? Shade(trunk, 0.7f) : trunk;

        int count = random.Next(3, 6);
        var centers = new Vector2[count];
        var radii = new float[count];
        for (int i = 0; i < count; i++)
        {
            centers[i] = new Vector2(16 + random.Next(-5, 6), 24 + random.Next(-3, 6));
            radii[i] = random.Next(6, 10);
        }

        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);

            // Find the highest circle covering this pixel (higher clumps sit in front).
            int best = -1;
            for (int i = 0; i < count; i++)
                if (Vector2.Distance(p, centers[i]) < radii[i] && (best < 0 || centers[i].y > centers[best].y))
                    best = i;
            if (best < 0) continue;

            // Position inside the circle, from -1 to 1. Top-left = lit, bottom = shadow, plus a bit of noise.
            Vector2 n = (p - centers[best]) / radii[best];
            float brightness = -0.5f * n.x + 0.8f * n.y + (float)random.NextDouble() * 0.4f - 0.2f;
            image[x, y] = brightness > 0.45f ? light : brightness < -0.35f ? dark : (Color32)leaves;
        }

        AddOutline(image);
        return image;
    }

    // A tileable patch of grass: noisy base colors, a few little sprouts and flowers.
    public static PixelImage Grass(int seed, Color grass)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(32, 32);
        Color32 light = Color.Lerp(grass, new Color(1f, 1f, 0.6f), 0.25f);
        Color32 dark = Shade(grass, 0.8f);

        for (int i = 0; i < image.Pixels.Length; i++)
        {
            double r = random.NextDouble();
            image.Pixels[i] = r < 0.15 ? dark : r < 0.22 ? light : (Color32)grass;
        }

        // Wrapping coordinates keeps the texture seamless when it tiles.
        void Set(int x, int y, Color32 c) => image[(x + 32) % 32, (y + 32) % 32] = c;

        for (int i = 0; i < 12; i++)
        {
            int x = random.Next(32), y = random.Next(32);
            Set(x, y, Shade(grass, 0.65f)); // shadow under the sprout
            Set(x, y + 1, light);
            Set(x - 1, y + 2, light);
            Set(x + 1, y + 2, light);
        }

        Color32[] flowers = { new Color(1f, 1f, 0.9f), new Color(1f, 0.85f, 0.3f), new Color(1f, 0.6f, 0.7f) };
        for (int i = 0; i < 3; i++)
            Set(random.Next(32), random.Next(32), flowers[random.Next(flowers.Length)]);

        return image;
    }

    // A tileable patch of rough stone: irregular blocks with dark cracks between them.
    public static PixelImage Stone(int seed, Color stone)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(32, 32);

        // Scatter some block centers, each with its own slightly different brightness.
        const int blocks = 7;
        var centers = new Vector2[blocks];
        var shades = new float[blocks];
        for (int i = 0; i < blocks; i++)
        {
            centers[i] = new Vector2(random.Next(32), random.Next(32));
            shades[i] = 0.85f + (float)random.NextDouble() * 0.3f;
        }

        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            // Find the nearest and second-nearest centers. Distances wrap around the edges,
            // so the texture tiles seamlessly.
            float nearest = float.MaxValue, second = float.MaxValue;
            int block = 0;
            for (int i = 0; i < blocks; i++)
            {
                float dx = Mathf.Abs(x - centers[i].x), dy = Mathf.Abs(y - centers[i].y);
                dx = Mathf.Min(dx, 32 - dx);
                dy = Mathf.Min(dy, 32 - dy);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < nearest) { second = nearest; nearest = d; block = i; }
                else if (d < second) second = d;
            }

            // About equally close to two centers = on the border between two blocks = a crack.
            bool crack = second - nearest < 1.2f;
            float speckle = random.NextDouble() < 0.12 ? -0.12f : 0f;
            image[x, y] = Shade(stone, crack ? 0.55f : shades[block] + speckle);
        }
        return image;
    }

    // A tileable patch of packed dirt with little pebbles, for paths and ramps.
    public static PixelImage Dirt(int seed, Color dirt)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(32, 32);
        for (int i = 0; i < image.Pixels.Length; i++)
        {
            double r = random.NextDouble();
            image.Pixels[i] = r < 0.18 ? Shade(dirt, 0.85f) : r < 0.25 ? Shade(dirt, 1.12f) : dirt;
        }

        // Pebbles: a light pixel with a dark one just below it, as if lit from above.
        Color pebble = Color.Lerp(dirt, new Color(0.8f, 0.78f, 0.7f), 0.6f);
        for (int i = 0; i < 10; i++)
        {
            int x = random.Next(32), y = random.Next(32);
            image[x, y] = pebble;
            image[x, (y + 31) % 32] = Shade(dirt, 0.6f); // wraps around, so the texture still tiles
        }
        return image;
    }

    // The shape of a pond, for the PixelWater shader. The water is a lumpy half-ellipse whose flat side runs
    // along the top (back) edge, so it can sit against a cliff. Each pixel stores:
    //   alpha = part of the pond, red = distance from the shore (pixels / 16), green = 1 for the muddy bank.
    public static PixelImage PondShape(int width, int height, int seed)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(width, height);
        float bump1 = random.Next(100), bump2 = random.Next(100);

        // 1. Which pixels are water. The 3-pixel margin leaves room for the bank.
        var water = new bool[width, height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Position relative to the middle of the back edge, where the ellipse's edge is at 1.
                float dx = (x + 0.5f - width / 2f) / (width / 2f - 3f);
                float dy = (height - (y + 0.5f)) / (height - 3f);
                // A couple of sine waves around the edge make the shoreline lumpy.
                float angle = Mathf.Atan2(dy, dx);
                float edge = 1f + 0.08f * Mathf.Sin(angle * 5f + bump1) + 0.05f * Mathf.Sin(angle * 9f + bump2);
                water[x, y] = dx * dx + dy * dy < edge * edge;
            }

        bool IsWater(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && water[x, y];

        // 2. For water: the distance to the nearest dry pixel. For dry land: is water within 2 pixels (the bank)?
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                bool wet = water[x, y];
                int reach = wet ? 15 : 2;
                float nearest = 16f;
                for (int oy = -reach; oy <= reach; oy++)
                    for (int ox = -reach; ox <= reach; ox++)
                        if (IsWater(x + ox, y + oy) != wet)
                            nearest = Mathf.Min(nearest, Mathf.Sqrt(ox * ox + oy * oy));

                if (wet) image[x, y] = new Color32((byte)(nearest / 16f * 255f), 0, 0, 255);
                else if (nearest <= 2f) image[x, y] = new Color32(0, 255, 0, 255);
            }
        return image;
    }

    // A clump of reeds and cattails, for the edge of the water.
    public static PixelImage Reeds(int seed)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(12, 20);
        Color32 stem = new Color(0.35f, 0.55f, 0.25f);
        Color32 stemDark = Shade(new Color(0.35f, 0.55f, 0.25f), 0.7f);
        Color32 cattail = new Color(0.45f, 0.27f, 0.14f);

        int count = random.Next(3, 6);
        for (int i = 0; i < count; i++)
        {
            int x = random.Next(2, 9);       // leaves room for the lean, the cattail and the outline
            int height = random.Next(8, 18);
            int lean = random.Next(-1, 2);   // the top third leans left, right, or not at all
            int top = x;
            for (int y = 0; y < height; y++)
            {
                top = x + (y > height * 2 / 3 ? lean : 0);
                image[top, y] = i % 2 == 0 ? stem : stemDark;
            }
            // Most stems end in a cattail: a brown head 2 pixels wide and 3 tall.
            if (random.NextDouble() < 0.6)
                for (int y = height - 3; y < height; y++)
                {
                    image[top, y] = cattail;
                    image[top + 1, y] = cattail;
                }
        }

        AddOutline(image);
        return image;
    }

    // A lily pad seen from above: a round leaf with a notch cut out, sometimes with a flower.
    public static PixelImage LilyPad(int seed)
    {
        var random = new System.Random(seed);
        var image = new PixelImage(14, 14);
        Color leaf = new(0.3f, 0.55f, 0.25f);
        float notch = random.Next(360); // which way the notch points, in degrees

        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                float dx = x + 0.5f - 7f, dy = y + 0.5f - 7f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 6f) continue; // leaves room for the outline
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (r > 1.5f && Mathf.Abs(Mathf.DeltaAngle(angle, notch)) < 18f) continue; // the notch
                image[x, y] = r > 4.8f ? Shade(leaf, 0.75f) : leaf; // darker rim
            }

        if (random.NextDouble() < 0.4)
        {
            // A little flower: pink petals in a plus and an x, with a yellow middle.
            Color32 petal = new Color(1f, 0.6f, 0.75f);
            for (int i = -2; i <= 2; i++)
            {
                image[7 + i, 7] = petal;
                image[7, 7 + i] = petal;
            }
            image[6, 6] = image[8, 8] = image[6, 8] = image[8, 6] = petal;
            image[7, 7] = new Color(1f, 0.85f, 0.3f);
        }

        AddOutline(image);
        return image;
    }

    // A slime (a nod to Dragon Quest): a round blob with a little point on top, a shine, eyes and a smile.
    // 'squashed' gives the flattened frame of its bounce. Row 0 is left empty for the outline under it.
    public static PixelImage Slime(Color body, bool squashed)
    {
        var image = new PixelImage(16, 16);
        float rx = squashed ? 7f : 5.5f, ry = squashed ? 4.5f : 6f; // squashed = wider and shorter
        float cx = 8f, cy = 1f + ry;                                 // the bottom sits on row 1
        Color dark = Shade(body, 0.7f);
        Color light = Color.Lerp(body, Color.white, 0.35f);

        for (int y = 1; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy >= 1f) continue;
                // Darker underneath, lighter on the upper left, as if lit from above.
                image[x, y] = dy < -0.45f ? dark : dx < -0.1f && dy > 0.2f ? light : body;
            }

        int middle = Mathf.RoundToInt(cy);
        int top = Mathf.RoundToInt(cy + ry);
        if (!squashed)
        {
            // The little point on top, curling to one side.
            image[7, top] = body;
            image[8, top] = body;
            image[8, top + 1] = body;
        }

        Color32 white = Color.white, black = new Color(0.08f, 0.08f, 0.14f);
        image[5, middle + 2] = image[6, middle + 2] = white;              // shine
        image[6, middle] = image[6, middle + 1] = black;                  // left eye
        image[9, middle] = image[9, middle + 1] = black;                  // right eye
        image[7, middle - 2] = image[8, middle - 2] = black;              // smile...
        image[6, middle - 1] = image[9, middle - 1] = black;              // ...curving up at the ends

        AddOutline(image);
        return image;
    }

    // A wooden torch post with an iron bowl on top for the flame to sit in.
    public static PixelImage TorchPost(Color wood)
    {
        var image = new PixelImage(9, 20);
        Color32 iron = new Color(0.3f, 0.3f, 0.36f);
        Color32 ironLight = new Color(0.5f, 0.5f, 0.56f);

        // Post: 3 pixels wide, darker on the left like the tree trunks.
        for (int y = 0; y < 16; y++)
            for (int x = 3; x < 6; x++)
                image[x, y] = x == 3 ? Shade(wood, 0.7f) : wood;

        // Bowl: wider at the top, with a light rim.
        for (int x = 2; x < 7; x++) image[x, 16] = iron;
        for (int x = 1; x < 8; x++) image[x, 17] = iron;
        for (int x = 1; x < 8; x++) image[x, 18] = ironLight;

        AddOutline(image);
        return image;
    }

    // One frame of a flickering flame: a teardrop that sways, white-hot in the middle and red at the edges.
    // Different frame numbers sway differently; play them in a loop to animate.
    public static PixelImage Flame(int frame)
    {
        var image = new PixelImage(7, 11);
        Color32 red = new Color(0.9f, 0.25f, 0.05f);
        Color32 orange = new Color(1f, 0.55f, 0.1f);
        Color32 yellow = new Color(1f, 0.85f, 0.3f);
        Color32 white = new Color(1f, 1f, 0.8f);

        for (int y = 0; y < image.Height; y++)
        {
            float t = (y + 0.5f) / image.Height;                          // 0 at the bottom, 1 at the tip
            float radius = 2.9f * (1f - t) * Mathf.Sqrt(t * 4f);           // round bottom, pointed tip
            float center = 3.5f + Mathf.Sin(t * 4f + frame * 1.9f) * t;   // the tip sways the most

            for (int x = 0; x < image.Width; x++)
            {
                float d = Mathf.Abs(x + 0.5f - center) / radius; // 0 in the middle, 1 at the edge
                if (d >= 1f) continue;
                float heat = (1f - d) * (1f - t * 0.7f);
                image[x, y] = heat > 0.6f ? white : heat > 0.38f ? yellow : heat > 0.18f ? orange : red;
            }
        }
        return image;
    }

    // Lays the frames out left-to-right and saves them as a PNG at their original pixel size.
    public static void SaveSpriteSheet(PixelImage[] frames, string path)
    {
        int w = frames[0].Width, h = frames[0].Height;
        var sheet = new Texture2D(w * frames.Length, h, TextureFormat.RGBA32, mipChain: false);
        for (int i = 0; i < frames.Length; i++)
            sheet.SetPixels32(i * w, 0, w, h, frames[i].Pixels);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
    }

    // Draws a dark outline around everything that isn't transparent.
    static void AddOutline(PixelImage image)
    {
        var original = (Color32[])image.Pixels.Clone();
        bool Solid(int x, int y) =>
            x >= 0 && y >= 0 && x < image.Width && y < image.Height && original[y * image.Width + x].a > 0;

        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (!Solid(x, y) && (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1)))
                    image[x, y] = Outline;
    }

    static Color Shade(Color c, float amount) => new Color(c.r * amount, c.g * amount, c.b * amount, 1f);
}
