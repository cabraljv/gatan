using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Camitan.Presentation.UI.Tests
{
    public sealed class MenuDataTests
    {
        [Test]
        public void MatchOptions_Defaults_StarterBoardTenPointsAndThreeDefaultRivals()
        {
            var options = new MatchOptions();

            Assert.That(options.Board, Is.EqualTo(BoardKind.Starter));
            Assert.That(options.VictoryPointTarget, Is.EqualTo(10));
            Assert.That(options.Rivals, Is.EqualTo(new[] { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Merchant }));
            Assert.That(options.IsValid, Is.True);
        }

        [Test]
        public void MatchOptions_Defaults_UseFreshRandomSeeds()
        {
            var seeds = Enumerable.Range(0, 8).Select(_ => new MatchOptions().Seed).Distinct().Count();

            Assert.That(seeds, Is.GreaterThan(1));
        }

        [TestCase(7, false)]
        [TestCase(8, true)]
        [TestCase(12, true)]
        [TestCase(13, false)]
        public void MatchOptions_Validate_VictoryPointTargetRange(int target, bool valid)
        {
            var options = new MatchOptions { VictoryPointTarget = target };

            Assert.That(options.IsValid, Is.EqualTo(valid));
        }

        [Test]
        public void MatchOptions_Validate_RequiresExactlyThreeRivals()
        {
            Assert.That(new MatchOptions { Rivals = new[] { RivalStyle.Warlord } }.IsValid, Is.False);
            Assert.That(new MatchOptions { Rivals = null }.IsValid, Is.False);
            Assert.That(new MatchOptions { Rivals = new[] { RivalStyle.Warlord, RivalStyle.Warlord, (RivalStyle)42 } }.IsValid, Is.False);
        }

        [Test]
        public void MatchOptions_Clone_CopiesRivalsIndependently()
        {
            var rivals = new[] { RivalStyle.Warlord, RivalStyle.Builder, RivalStyle.Merchant };
            var options = new MatchOptions { Board = BoardKind.BalancedRandom, Seed = 9UL, VictoryPointTarget = 12, Rivals = rivals };

            var clone = options.Clone();
            rivals[0] = RivalStyle.Balanced;

            Assert.That(clone.Board, Is.EqualTo(BoardKind.BalancedRandom));
            Assert.That(clone.Seed, Is.EqualTo(9UL));
            Assert.That(clone.VictoryPointTarget, Is.EqualTo(12));
            Assert.That(clone.Rivals[0], Is.EqualTo(RivalStyle.Warlord));
        }

        [Test]
        public void MatchOptions_ParseSeed_NumbersTextAndBlank()
        {
            Assert.That(MatchOptions.ParseSeed(" 12345 "), Is.EqualTo(12345UL));
            Assert.That(MatchOptions.ParseSeed(""), Is.Null);
            Assert.That(MatchOptions.ParseSeed("   "), Is.Null);
            Assert.That(MatchOptions.ParseSeed("island"), Is.EqualTo(MatchOptions.ParseSeed("island")));
            Assert.That(MatchOptions.ParseSeed("island"), Is.Not.EqualTo(MatchOptions.ParseSeed("islands")));
        }

        [Test]
        public void MatchOptions_ClampVictoryPointTarget_StaysInRange()
        {
            Assert.That(MatchOptions.ClampVictoryPointTarget(3), Is.EqualTo(8));
            Assert.That(MatchOptions.ClampVictoryPointTarget(10), Is.EqualTo(10));
            Assert.That(MatchOptions.ClampVictoryPointTarget(20), Is.EqualTo(12));
        }

        [Test]
        public void GameSettings_LoadFromEmptyStore_ReturnsDefaults()
        {
            var settings = GameSettings.Load(new MemorySettingsStore());

            Assert.That(settings.LocaleCode, Is.EqualTo("pt-BR"));
            Assert.That(settings.AnimationSpeed, Is.EqualTo(1));
            Assert.That(settings.QualityLevel, Is.EqualTo(GameSettings.UnsetQualityLevel));
            Assert.That(settings.Fullscreen, Is.True);
        }

        [Test]
        public void GameSettings_SaveThenLoad_RoundTrips()
        {
            var store = new MemorySettingsStore();
            new GameSettings { LocaleCode = GameSettings.EnglishLocale, AnimationSpeed = 2, QualityLevel = 1, Fullscreen = false, ActionCamera = ActionCameraMode.OwnActions, Sound = false }.Save(store);

            var loaded = GameSettings.Load(store);

            Assert.That(loaded.LocaleCode, Is.EqualTo(GameSettings.EnglishLocale));
            Assert.That(loaded.ActionCamera, Is.EqualTo(ActionCameraMode.OwnActions));
            Assert.That(loaded.Sound, Is.False);
            Assert.That(loaded.Clone().Sound, Is.False);
            Assert.That(loaded.AnimationSpeed, Is.EqualTo(2));
            Assert.That(loaded.QualityLevel, Is.EqualTo(1));
            Assert.That(loaded.Fullscreen, Is.False);
            Assert.That(store.Flushes, Is.EqualTo(1));
        }

        [Test]
        public void GameSettings_Load_IgnoresInvalidValues()
        {
            var store = new MemorySettingsStore();
            store.SetString(GameSettings.LocaleKey, "xx");
            store.SetInt(GameSettings.AnimationSpeedKey, 7);
            store.SetInt(GameSettings.QualityLevelKey, -5);
            store.SetInt(GameSettings.ActionCameraKey, 9);

            var loaded = GameSettings.Load(store);

            Assert.That(loaded.LocaleCode, Is.EqualTo("pt-BR"));
            Assert.That(loaded.ActionCamera, Is.EqualTo(ActionCameraMode.Everyone));
            Assert.That(loaded.AnimationSpeed, Is.EqualTo(2));
            Assert.That(loaded.QualityLevel, Is.EqualTo(GameSettings.UnsetQualityLevel));
        }

        [Test]
        public void GameSettings_ResolveQualityLevel_MatchesNamesThenFallsBackToIndex()
        {
            Assert.That(GameSettings.ResolveQualityLevel(QualityTier.PC, new[] { "Mobile", "PC" }), Is.EqualTo(1));
            Assert.That(GameSettings.ResolveQualityLevel(QualityTier.Mobile, new[] { "Mobile", "PC" }), Is.EqualTo(0));
            Assert.That(GameSettings.ResolveQualityLevel(QualityTier.PC, new[] { "Low", "Medium", "High" }), Is.EqualTo(2));
            Assert.That(GameSettings.ResolveQualityLevel(QualityTier.Mobile, new[] { "Low", "Medium", "High" }), Is.EqualTo(0));
            Assert.That(GameSettings.TierForLevel(0, new[] { "Mobile", "PC" }), Is.EqualTo(QualityTier.Mobile));
            Assert.That(GameSettings.TierForLevel(1, new[] { "Mobile", "PC" }), Is.EqualTo(QualityTier.PC));
        }

        [Test]
        public void MenuStrings_EveryMenuKeyHasEnglishAndPortuguese()
        {
            var keys = typeof(MenuTextKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue())
                .ToArray();

            Assert.That(keys, Is.Not.Empty);
            Assert.That(keys.Except(MenuStrings.Set.English.Keys), Is.Empty);
            Assert.That(keys.Except(MenuStrings.Set.Portuguese.Keys), Is.Empty);
            Assert.That(UiStringCatalog.MissingTranslations(), Is.Empty);
        }

        [Test]
        public void MenuTextKeys_BoardAndRivalHelpersResolveToDefinedKeys()
        {
            var english = UiStringCatalog.MergedEnglish();
            foreach (var board in new[] { BoardKind.Starter, BoardKind.BalancedRandom })
            {
                Assert.That(english.ContainsKey(MenuTextKeys.ForBoard(board)), board.ToString());
                Assert.That(english.ContainsKey(MenuTextKeys.HintForBoard(board)), board.ToString());
            }
            foreach (var style in new[] { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Merchant, RivalStyle.Warlord })
            {
                Assert.That(english.ContainsKey(MenuTextKeys.ForRival(style)), style.ToString());
                Assert.That(english.ContainsKey(MenuTextKeys.HintForRival(style)), style.ToString());
            }
        }
    }

    internal sealed class MemorySettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, string> _strings = new Dictionary<string, string>();
        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();

        public int Flushes { get; private set; }

        public bool TryGetString(string key, out string value) => _strings.TryGetValue(key, out value);

        public bool TryGetInt(string key, out int value) => _ints.TryGetValue(key, out value);

        public void SetString(string key, string value) => _strings[key] = value;

        public void SetInt(string key, int value) => _ints[key] = value;

        public void Flush() => Flushes++;
    }
}
