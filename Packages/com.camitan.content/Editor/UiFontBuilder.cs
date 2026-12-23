using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace Camitan.Content.Editor
{
    public static class UiFontBuilder
    {
        private const string Directory = "Packages/com.camitan.content/Fonts/";

        [MenuItem("Camitan/Content/Install UI Fonts")]
        public static void Install()
        {
            InstallFont("TitanOne-Regular", "GatanDisplay");
            InstallFont("Nunito-SemiBold", "CamitanBody");
            AssetDatabase.SaveAssets();
        }

        private static void InstallFont(string source, string name)
        {
            var path = Directory + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<FontAsset>(path) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(Directory + source + ".ttf");
            if (font == null) throw new System.InvalidOperationException("UI font source is missing: " + source);
            var asset = FontAsset.CreateFontAsset(font);
            asset.name = name;
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            EditorUtility.SetDirty(asset);
        }
    }
}
