using UnityEditor;
using UnityEngine;

namespace TTA.EditorTools
{
    /// <summary>
    /// Import settings for pixel art (person's style switch 2026-12-19): anything under Assets/Resources/Alpha/Art/sprites,
    /// portraits or pixel is imported point-filtered, uncompressed, without mipmaps and at its real size (strips like 512x64
    /// are not stretched to a power of two). Drop Kaede's files in and they come in crisp.
    /// </summary>
    public sealed class PixelArtImporter : AssetPostprocessor
    {
        static bool IsPixel(string path)
        {
            path = path.Replace('\\', '/');
            const string root = "Assets/Resources/Alpha/Art/";
            return path.StartsWith(root + "sprites/") || path.StartsWith(root + "portraits/") || path.StartsWith(root + "pixel/");
        }

        void OnPreprocessTexture()
        {
            if (!IsPixel(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 8192;
        }
    }
}
