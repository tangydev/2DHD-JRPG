using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A highlight drawn on one tile: a filled square, an outline, or just the four corners (a selection box).
// It lies on the ground's real surface, so it sits on raised tiles and tilts on ramps (see TileTerrain).
public class TileMarker : MonoBehaviour
{
    public enum Style { Fill, Outline, Corners }

    const float Pixel = 1f / PixelSprite.PixelsPerUnit; // outlines are drawn in whole art pixels
    const float Lift = 0.02f;                           // just above the ground, so it doesn't flicker into it

    Style style;
    Color color;
    Mesh mesh;
    MeshRenderer meshRenderer;
    Vector2Int? shownTile;

    public static TileMarker Create(string name, Style style, Color color)
    {
        var marker = new GameObject(name).AddComponent<TileMarker>();
        marker.style = style;
        marker.color = color;
        marker.mesh = new Mesh { name = name };
        marker.gameObject.AddComponent<MeshFilter>().sharedMesh = marker.mesh;
        marker.meshRenderer = marker.gameObject.AddComponent<MeshRenderer>();
        marker.meshRenderer.sharedMaterial = MakeMaterial(color);
        marker.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        marker.gameObject.SetActive(false);
        return marker;
    }

    public void Show(Vector2Int tile)
    {
        gameObject.SetActive(true);
        if (shownTile == tile) return; // only rebuild when it moves to a different tile
        shownTile = tile;
        BuildMesh(tile);
    }

    public void Hide() => gameObject.SetActive(false);

    // 1 = its full color, 0 = invisible.
    public void SetAlpha(float alpha)
    {
        meshRenderer.sharedMaterial.SetColor("_BaseColor", new Color(color.r, color.g, color.b, color.a * alpha));
        meshRenderer.enabled = alpha > 0f;
    }

    void BuildMesh(Vector2Int tile)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        void Rect(float u0, float v0, float u1, float v1) => AddRect(vertices, triangles, tile, u0, v0, u1, v1);
        float lo = Pixel, hi = 1f - Pixel; // one pixel in from the tile's edges

        switch (style)
        {
            case Style.Fill:
                Rect(0.05f, 0.05f, 0.95f, 0.95f);
                break;

            case Style.Outline: // four 1-pixel lines
                Rect(lo, lo, hi, lo + Pixel);
                Rect(lo, hi - Pixel, hi, hi);
                Rect(lo, lo + Pixel, lo + Pixel, hi - Pixel);
                Rect(hi - Pixel, lo + Pixel, hi, hi - Pixel);
                break;

            case Style.Corners: // an L in each corner, 5 pixels long
                float arm = 5f * Pixel;
                for (int corner = 0; corner < 4; corner++)
                {
                    bool east = corner % 2 == 1, north = corner >= 2;
                    float x0 = east ? hi - arm : lo, z0 = north ? hi - Pixel : lo;
                    Rect(x0, z0, x0 + arm, z0 + Pixel); // the arm along x
                    float x1 = east ? hi - Pixel : lo;
                    float z1 = north ? hi - arm : lo + Pixel, z2 = north ? hi - Pixel : lo + arm;
                    Rect(x1, z1, x1 + Pixel, z2);       // the arm along z
                }
                break;
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    // Adds a rectangle lying on a tile's surface. u and v go from 0 to 1 across the tile (u along x,
    // v along z), and each corner's height follows the tile's slope. TileGrid uses this for its lines too.
    public static void AddRect(List<Vector3> vertices, List<int> triangles, Vector2Int tile, float u0, float v0, float u1, float v1)
    {
        TileCorners ground = TileTerrain.CornersAt(tile);
        Vector3 Point(float u, float v) => new(tile.x + u, ground.HeightAt(u, v) + Lift, tile.y + v);

        int first = vertices.Count;
        vertices.Add(Point(u0, v0));
        vertices.Add(Point(u0, v1));
        vertices.Add(Point(u1, v1));
        vertices.Add(Point(u1, v0));
        // Wound so the front face points up. A flat mesh facing down would be culled (invisible).
        triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
    }

    // An unlit material that blends with whatever is behind it, so the alpha of the color works.
    public static Material MakeMaterial(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetFloat("_Surface", 1f); // 1 = transparent
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetColor("_BaseColor", color);
        return material;
    }
}
