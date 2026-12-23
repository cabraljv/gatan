using UnityEditor;
using UnityEngine;

namespace Camitan.Content.Editor
{
    /// <summary>Import contract for UI textures: alpha sprites with mipmaps, so large source art stays smooth at icon sizes.</summary>
    internal sealed class UiTexturePostprocessor : AssetPostprocessor
    {
        private const string Directory = "Packages/com.camitan.content/Textures/UI/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Directory)) return;
            var importer = (TextureImporter)assetImporter;
            var tile = assetPath.EndsWith("_Tile.png");
            importer.textureType = tile ? TextureImporterType.Default : TextureImporterType.Sprite;
            if (!tile) importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
        }

        public override uint GetVersion() => 1;
    }
}
