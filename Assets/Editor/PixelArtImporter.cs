using UnityEditor;

// Any texture whose file name ends in "_sheet" (e.g. hero_sheet.png) is imported as pixel art
// automatically, so you never have to fix these settings by hand.
public class PixelArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (!fileName.EndsWith("_sheet")) return;

        var importer = (TextureImporter)assetImporter;
        importer.isReadable = true;                                  // our scripts copy its pixels
        importer.npotScale = TextureImporterNPOTScale.None;          // don't stretch to a power-of-two size
        importer.mipmapEnabled = false;
        importer.filterMode = UnityEngine.FilterMode.Point;          // crisp pixels in the Inspector preview
        importer.textureCompression = TextureImporterCompression.Uncompressed; // compression smears pixel art
        importer.alphaIsTransparency = true;
    }
}
