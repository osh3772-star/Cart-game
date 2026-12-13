using UnityEditor;
using UnityEngine;

// Ensures hand-painted watercolor UI artwork in Resources/UiArt/ imports cleanly:
//  - Non-sliced icons, portraits, badges, items & logos get Trilinear + Kaiser-filtered Mipmaps with
//    mild negative mip bias (-0.35) & 4x anisotropy so 256px->24px downscales NEVER shimmer ("자글자글"),
//    while alphaIsTransparency preserves clean RGB-dilated edges with zero dark halos!
//  - 9-slice / 3-slice frames (panel_parchment, btn_cta_gold, btn_pill_cream) keep mipmapEnabled = false
//    so UV slice boundaries stay razor-clean with zero mip bleed.
public class UiArtImporter : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    static bool IsSlicedFrame(string path) =>
        path.EndsWith("/panel_parchment.png", System.StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("/btn_cta_gold.png", System.StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("/btn_pill_cream.png", System.StringComparison.OrdinalIgnoreCase);

    void OnPreprocessTexture()
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/UiArt/")) return;

        bool sliced = IsSlicedFrame(p);
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = !sliced;
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.mipMapBias = sliced ? 0f : -0.35f;
        importer.filterMode = sliced ? FilterMode.Bilinear : FilterMode.Trilinear;
        importer.anisoLevel = sliced ? 1 : 4;
        importer.wrapMode = TextureWrapMode.Clamp;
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
