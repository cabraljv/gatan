using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Camitan.Content.Editor
{
    /// <summary>Rebuilds the sound theme: files named <c>name.wav</c> or <c>name_1.wav</c> register under <c>name</c>.</summary>
    public static class SoundThemeBuilder
    {
        public const string ThemePath = "Packages/com.camitan.content/Themes/GatanSounds.asset";
        private const string AudioDirectory = "Packages/com.camitan.content/Audio";

        [MenuItem("Camitan/Content/Rebuild Sound Theme")]
        public static SoundTheme Rebuild()
        {
            AssetDatabase.Refresh();
            var theme = AssetDatabase.LoadAssetAtPath<SoundTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<SoundTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            theme.SetEntries(AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDirectory })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .GroupBy(clip => Regex.Replace(clip.name, "_[0-9]+$", string.Empty))
                .Select(group => new SoundTheme.Entry { name = group.Key, clips = group.ToArray() }).ToArray());
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }
    }
}
