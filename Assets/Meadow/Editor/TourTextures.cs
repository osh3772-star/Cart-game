using UnityEditor;
using UnityEngine;

public sealed class TourTextures : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Tour/")) return;
        var texture = (TextureImporter)assetImporter;
        texture.textureType = TextureImporterType.Default;
        texture.npotScale = TextureImporterNPOTScale.None;
        texture.maxTextureSize = assetPath.Contains("/Symbols/") || assetPath.Contains("/Pickups/") ? 512 : 2048;
        texture.mipmapEnabled = true;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
