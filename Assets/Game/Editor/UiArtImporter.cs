using UnityEditor;
using UnityEngine;

// Ensures hand-painted watercolor UI artwork in Resources/UiArt/ imports cleanly without mipmap edge darkening
// or DXT block compression artifacts, and ensures bundled Korean OFL fonts import dynamically.
public class UiArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/UiArt/")) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 2048;
    }

    void OnPreprocessAsset()
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/Fonts/") || !p.EndsWith(".ttf", System.StringComparison.OrdinalIgnoreCase)) return;

        var fontImporter = assetImporter as TrueTypeFontImporter;
        if (!fontImporter) return;
        fontImporter.fontTextureCase = FontTextureCase.Dynamic;
        fontImporter.fontSize = 32;
        fontImporter.includeFontData = true;
    }
}
