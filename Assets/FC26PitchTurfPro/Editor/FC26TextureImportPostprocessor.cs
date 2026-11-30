using UnityEditor;
using UnityEngine;

namespace FC26PitchTurfPro.EditorTools
{
    /// <summary>
    /// Automatically configures FC26 turf textures with 16x Anisotropic Trilinear Mipmapping
    /// and proper sRGB / NormalMap / Linear Mask settings so distant stadium grass has ZERO shimmering.
    /// </summary>
    public class FC26TextureImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/FC26PitchTurfPro/", System.StringComparison.OrdinalIgnoreCase))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 16;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            if (assetPath.IndexOf("Normal", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.IndexOf("Mask", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     assetPath.IndexOf("Pattern", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     assetPath.IndexOf("MacroMap", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     assetPath.IndexOf("FlowGrain", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }
    }
}
