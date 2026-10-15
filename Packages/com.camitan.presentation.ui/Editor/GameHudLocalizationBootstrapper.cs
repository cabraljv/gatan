using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Camitan.Presentation.UI.Editor
{
    /// <summary>Creates or updates the project's EN and PT-BR string tables required by the match HUD.</summary>
    public static class GameHudLocalizationBootstrapper
    {
        private const string AssetDirectory = "Assets/Camitan/Localization/UI";
        private const string SettingsPath = "Assets/Camitan/Localization/LocalizationSettings.asset";

        [MenuItem("Camitan/Localization/Install UI Tables")]
        public static void InstallUiTables()
        {
            EnsureDirectory("Assets/Camitan");
            EnsureDirectory("Assets/Camitan/Localization");
            EnsureDirectory(AssetDirectory);
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)
            {
                settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                    settings.name = "Camitan Localization Settings";
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                }
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            var english = FindOrCreateLocale("en", "Assets/Camitan/Localization/en.asset");
            var portuguese = FindOrCreateLocale("pt-BR", "Assets/Camitan/Localization/pt-BR.asset");
            var collection = LocalizationEditorSettings.GetStringTableCollection("Camitan UI")
                ?? LocalizationEditorSettings.CreateStringTableCollection("Camitan UI", AssetDirectory, new List<Locale> { english, portuguese });
            EnsureTable(collection, english, UiStringCatalog.MergedEnglish());
            EnsureTable(collection, portuguese, UiStringCatalog.MergedPortuguese());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Locale FindOrCreateLocale(string code, string path)
        {
            var existing = LocalizationEditorSettings.GetLocales().FirstOrDefault(locale => locale.Identifier.Code == code);
            if (existing != null) return existing;
            var locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, path);
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        private static void EnsureTable(StringTableCollection collection, Locale locale, IReadOnlyDictionary<string, string> entries)
        {
            var table = collection.GetTable(locale.Identifier) as StringTable
                ?? collection.AddNewTable(locale.Identifier) as StringTable;
            foreach (var pair in entries)
            {
                var entry = table!.GetEntry(pair.Key);
                if (entry == null) table.AddEntry(pair.Key, pair.Value);
                else entry.Value = pair.Value;
            }
            EditorUtility.SetDirty(table!);
            EditorUtility.SetDirty(table!.SharedData);
        }

        private static void EnsureDirectory(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureDirectory(parent);
            AssetDatabase.CreateFolder(parent!, name);
        }
    }
}
