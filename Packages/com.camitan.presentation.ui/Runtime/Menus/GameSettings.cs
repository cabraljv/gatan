#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace Camitan.Presentation.UI
{
    /// <summary>Key/value persistence for <see cref="GameSettings"/>; PlayerPrefs in the game, in-memory in tests.</summary>
    public interface ISettingsStore
    {
        bool TryGetString(string key, out string value);
        bool TryGetInt(string key, out int value);
        void SetString(string key, string value);
        void SetInt(string key, int value);
        /// <summary>Persists pending writes.</summary>
        void Flush();
    }

    /// <summary><see cref="ISettingsStore"/> backed by Unity <see cref="PlayerPrefs"/>.</summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public bool TryGetString(string key, out string value)
        {
            var found = PlayerPrefs.HasKey(key);
            value = found ? PlayerPrefs.GetString(key) : string.Empty;
            return found;
        }

        public bool TryGetInt(string key, out int value)
        {
            var found = PlayerPrefs.HasKey(key);
            value = found ? PlayerPrefs.GetInt(key) : 0;
            return found;
        }

        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);

        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);

        public void Flush() => PlayerPrefs.Save();
    }

    /// <summary>Quality tier offered in options; mapped to a QualitySettings level by name.</summary>
    public enum QualityTier
    {
        PC,
        Mobile
    }

    /// <summary>Whose board actions the camera travels to. Values are saved; 0 and 1 match the former on/off switch.</summary>
    public enum ActionCameraMode
    {
        Off = 0,
        Everyone = 1,
        OwnActions = 2
    }

    /// <summary>Player preferences from the options screen. Mutable; consumers receive copies.</summary>
    public sealed class GameSettings
    {
        public const string EnglishLocale = "en";
        public const string PortugueseLocale = "pt-BR";
        /// <summary>Language of a fresh install, and of unknown saved codes.</summary>
        public const string DefaultLocale = PortugueseLocale;
        /// <summary><see cref="QualityLevel"/> value meaning "keep the current QualitySettings level".</summary>
        public const int UnsetQualityLevel = -1;

        internal const string LocaleKey = "camitan.settings.locale";
        internal const string AnimationSpeedKey = "camitan.settings.animationSpeed";
        internal const string QualityLevelKey = "camitan.settings.qualityLevel";
        internal const string FullscreenKey = "camitan.settings.fullscreen";

        internal const string ActionCameraKey = "camitan.settings.actionCamera";
        internal const string SoundKey = "camitan.settings.sound";

        private string _localeCode = DefaultLocale;
        private int _animationSpeed = 1;

        /// <summary>"en" or "pt-BR"; anything else falls back to <see cref="DefaultLocale"/>.</summary>
        public string LocaleCode
        {
            get => _localeCode;
            set => _localeCode = IsSupportedLocale(value) ? value : DefaultLocale;
        }

        /// <summary>Default animation speed multiplier: 1 or 2.</summary>
        public int AnimationSpeed
        {
            get => _animationSpeed;
            set => _animationSpeed = value >= 2 ? 2 : 1;
        }

        /// <summary>QualitySettings level index, or <see cref="UnsetQualityLevel"/>.</summary>
        public int QualityLevel { get; set; } = UnsetQualityLevel;

        public bool Fullscreen { get; set; } = PlatformFeatures.StartsFullscreen;

        /// <summary>Whose actions on the board the camera travels to.</summary>
        public ActionCameraMode ActionCamera { get; set; } = ActionCameraMode.Everyone;

        /// <summary>Sound effects and sea ambience.</summary>
        public bool Sound { get; set; } = true;

        public static bool IsSupportedLocale(string? code) => code == EnglishLocale || code == PortugueseLocale;

        public GameSettings Clone() => new GameSettings
        {
            LocaleCode = LocaleCode,
            AnimationSpeed = AnimationSpeed,
            QualityLevel = QualityLevel,
            Fullscreen = Fullscreen,
            ActionCamera = ActionCamera,
            Sound = Sound
        };

        /// <summary>Reads saved settings; missing or invalid values keep their defaults.</summary>
        public static GameSettings Load(ISettingsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var settings = new GameSettings();
            if (store.TryGetString(LocaleKey, out var locale)) settings.LocaleCode = locale;
            if (store.TryGetInt(AnimationSpeedKey, out var speed)) settings.AnimationSpeed = speed;
            if (store.TryGetInt(QualityLevelKey, out var quality) && quality >= 0) settings.QualityLevel = quality;
            if (!PlatformFeatures.IsBrowser && store.TryGetInt(FullscreenKey, out var fullscreen)) settings.Fullscreen = fullscreen != 0;
            if (store.TryGetInt(ActionCameraKey, out var actionCamera))
                settings.ActionCamera = Enum.IsDefined(typeof(ActionCameraMode), actionCamera) ? (ActionCameraMode)actionCamera : ActionCameraMode.Everyone;
            if (store.TryGetInt(SoundKey, out var sound)) settings.Sound = sound != 0;
            return settings;
        }

        public void Save(ISettingsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            store.SetString(LocaleKey, LocaleCode);
            store.SetInt(AnimationSpeedKey, AnimationSpeed);
            store.SetInt(QualityLevelKey, QualityLevel);
            store.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            store.SetInt(ActionCameraKey, (int)ActionCamera);
            store.SetInt(SoundKey, Sound ? 1 : 0);
            store.Flush();
        }

        /// <summary>
        /// Takes over the browser's fullscreen state, which the player also changes with Esc, before other settings are
        /// changed. Elsewhere the saved choice stands.
        /// </summary>
        public void FollowBrowserFullscreen()
        {
            if (PlatformFeatures.IsBrowser) Fullscreen = FullscreenControl.IsFullscreen;
        }

        /// <summary>Applies locale (Unity Localization), quality level, and fullscreen to the running player.</summary>
        public void Apply()
        {
            // A browser cannot wait for the locales to load, so the choice follows once they are there.
            var ready = LocalizationSettings.InitializationOperation;
            if (ready.IsDone) SelectLocale();
            else ready.Completed += _ => SelectLocale();
            var level = QualityLevel >= 0 || !PlatformFeatures.PrefersFullQuality ? QualityLevel : ResolveQualityLevel(QualityTier.PC, QualitySettings.names);
            if (level >= 0 && level < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != level)
                QualitySettings.SetQualityLevel(level, true);
            if (FullscreenControl.IsFullscreen != Fullscreen) FullscreenControl.Set(Fullscreen);
        }

        private void SelectLocale()
        {
            var locale = LocalizationSettings.AvailableLocales?.GetLocale(LocaleCode);
            if (locale != null && LocalizationSettings.SelectedLocale != locale) LocalizationSettings.SelectedLocale = locale;
        }

        /// <summary>
        /// Level index for a tier: the first quality name containing "PC" or "Mobile" (case-insensitive);
        /// without a match, PC is the highest level and Mobile the lowest.
        /// </summary>
        public static int ResolveQualityLevel(QualityTier tier, IReadOnlyList<string> qualityNames)
        {
            if (qualityNames == null) throw new ArgumentNullException(nameof(qualityNames));
            if (qualityNames.Count == 0) return UnsetQualityLevel;
            var token = tier == QualityTier.PC ? "PC" : "Mobile";
            for (var index = 0; index < qualityNames.Count; index++)
                if (qualityNames[index] != null && qualityNames[index].IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return index;
            return tier == QualityTier.PC ? qualityNames.Count - 1 : 0;
        }

        /// <summary>Tier shown as selected for a level index (inverse of <see cref="ResolveQualityLevel"/>).</summary>
        public static QualityTier TierForLevel(int level, IReadOnlyList<string> qualityNames)
        {
            if (qualityNames == null) throw new ArgumentNullException(nameof(qualityNames));
            return qualityNames.Count > 1 && level == ResolveQualityLevel(QualityTier.Mobile, qualityNames)
                ? QualityTier.Mobile
                : QualityTier.PC;
        }
    }
}
