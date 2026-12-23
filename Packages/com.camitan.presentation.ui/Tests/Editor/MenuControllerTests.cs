using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI.Tests
{
    public sealed class MenuControllerTests
    {
        private GameObject _host;
        private MenuController _menu;
        private VisualElement _parent;
        private MemorySettingsStore _store;
        private List<GameSettings> _applied;
        private Dictionary<TextElement, string> _boundKeys;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("MenuControllerTests");
            _menu = _host.AddComponent<MenuController>();
            _parent = new VisualElement();
            _store = new MemorySettingsStore();
            _applied = new List<GameSettings>();
            _boundKeys = new Dictionary<TextElement, string>();
            _menu.SettingsStore = _store;
            _menu.SettingsApplier = settings => _applied.Add(settings.Clone());
            _menu.TextBinder = (element, key, _) => { _boundKeys[element] = key; element.text = key; };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_host);

        [Test]
        public void DefaultAssetPaths_LoadAsVisualTreeAssets()
        {
            Assert.That(MenuController.DefaultAssetPaths.Count, Is.EqualTo(4));
            foreach (var path in MenuController.DefaultAssetPaths)
                Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path), Is.Not.Null, path);
        }

        [Test]
        public void Initialize_WithoutSave_ShowsMainMenuAndHidesContinue()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);

            Assert.That(_menu.IsVisible, Is.True);
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Main));
            Assert.That(ButtonNamed("continueButton").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(ButtonNamed("newGameButton").style.display.value, Is.Not.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void ShowMainMenu_WithSave_ShowsContinueAndRaisesContinueRequested()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            var continued = 0;
            _menu.ContinueRequested += () => continued++;

            _menu.ShowMainMenu(true);
            _menu.Click("continueButton");

            Assert.That(ButtonNamed("continueButton").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(continued, Is.EqualTo(1));
        }

        [Test]
        public void NewGameThenStart_RaisesStartMatchRequestedWithChosenOptions()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            MatchOptions started = null;
            _menu.StartMatchRequested += options => started = options;

            _menu.Click("newGameButton");
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.NewGame));
            _menu.Click("boardBalancedCard");
            _menu.Click("victoryPointPlusButton");
            _menu.Click("victoryPointPlusButton");
            _menu.Click("victoryPointPlusButton");
            _menu.Click("rival2StyleWarlord");
            _parent.Q<TextField>("seedField").value = "4242";
            _menu.Click("startButton");

            Assert.That(started, Is.Not.Null);
            Assert.That(started.Board, Is.EqualTo(BoardKind.BalancedRandom));
            Assert.That(started.VictoryPointTarget, Is.EqualTo(MatchOptions.MaxVictoryPointTarget));
            Assert.That(started.Rivals, Is.EqualTo(new[] { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Warlord }));
            Assert.That(started.Seed, Is.EqualTo(4242UL));
            Assert.That(started.IsValid, Is.True);
            Assert.That(ButtonNamed("victoryPointPlusButton").enabledSelf, Is.False);
            Assert.That(ButtonNamed("rival2StyleWarlord").ClassListContains("cm-button--selected"), Is.True);
            Assert.That(_boundKeys[_parent.Q<Label>("rival2Hint")], Is.EqualTo(MenuTextKeys.RivalWarlordHint));
        }

        [Test]
        public void NewGame_DefaultsMatchMatchOptionsDefaults()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            MatchOptions started = null;
            _menu.StartMatchRequested += options => started = options;

            _menu.Click("newGameButton");
            var seedText = _parent.Q<TextField>("seedField").value;
            _menu.Click("startButton");

            Assert.That(started.Board, Is.EqualTo(BoardKind.Starter));
            Assert.That(started.VictoryPointTarget, Is.EqualTo(10));
            Assert.That(started.Rivals, Is.EqualTo(new[] { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Merchant }));
            Assert.That(started.Seed.ToString(), Is.EqualTo(seedText));
        }

        [Test]
        public void NewGameBack_ReturnsToMainMenu()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);

            _menu.Click("newGameButton");
            _menu.Click("newGameBackButton");

            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Main));
        }

        [Test]
        public void OptionsFromMainMenu_BackReturnsToMainMenuWithoutOptionsClosed()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            var closed = 0;
            _menu.OptionsClosed += () => closed++;

            _menu.Click("optionsButton");
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Options));
            _menu.Back();

            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Main));
            Assert.That(closed, Is.Zero);
        }

        [Test]
        public void ShowOptionsFromPause_BackHidesAndRaisesOptionsClosed()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            _menu.HideAll();
            var closed = 0;
            _menu.OptionsClosed += () => closed++;

            _menu.ShowOptions();
            _menu.Click("optionsBackButton");

            Assert.That(_menu.IsVisible, Is.False);
            Assert.That(closed, Is.EqualTo(1));
        }

        [Test]
        public void HideAll_HidesEveryScreenAndRootIgnoresPointer()
        {
            _menu.InitializeCore(_parent, new GameSettings(), true);

            _menu.HideAll();

            Assert.That(_menu.IsVisible, Is.False);
            Assert.That(_menu.Root.pickingMode, Is.EqualTo(PickingMode.Ignore));
            foreach (var screen in _menu.Root.Children())
                Assert.That(screen.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void OptionsChange_SavesAppliesAndRaisesSettingsApplied()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            var raised = new List<GameSettings>();
            _menu.SettingsApplied += settings => raised.Add(settings);

            _menu.Click("optionsButton");
            _menu.Click("languageEnglishButton");
            _menu.Click("speedTwoButton");
            _menu.Click("fullscreenOffButton");

            Assert.That(raised, Has.Count.EqualTo(3));
            Assert.That(_applied, Has.Count.EqualTo(3));
            var last = raised[2];
            Assert.That(last.LocaleCode, Is.EqualTo(GameSettings.EnglishLocale));
            Assert.That(last.AnimationSpeed, Is.EqualTo(2));
            Assert.That(last.Fullscreen, Is.False);
            var saved = GameSettings.Load(_store);
            Assert.That(saved.LocaleCode, Is.EqualTo(GameSettings.EnglishLocale));
            Assert.That(saved.AnimationSpeed, Is.EqualTo(2));
            Assert.That(saved.Fullscreen, Is.False);
            Assert.That(ButtonNamed("speedTwoButton").ClassListContains("cm-button--selected"), Is.True);
            Assert.That(ButtonNamed("speedOneButton").ClassListContains("cm-button--selected"), Is.False);
        }

        [Test]
        public void SettingsChangedInTheMatch_SurviveALaterOptionsChange()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            _menu.UpdateSettings(new GameSettings { ActionCamera = ActionCameraMode.OwnActions });

            _menu.ShowOptions();
            Assert.That(ButtonNamed("actionCameraOwnButton").ClassListContains("cm-button--selected"), Is.True);
            _menu.Click("soundOffButton");

            Assert.That(GameSettings.Load(_store).ActionCamera, Is.EqualTo(ActionCameraMode.OwnActions));
        }

        [Test]
        public void OptionsQuality_MapsTierToQualitySettingsLevel()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            GameSettings last = null;
            _menu.SettingsApplied += settings => last = settings;

            _menu.ShowOptions();
            _menu.Click("qualityMobileButton");

            Assert.That(last.QualityLevel, Is.EqualTo(GameSettings.ResolveQualityLevel(QualityTier.Mobile, QualitySettings.names)));
        }

        [Test]
        public void Initialize_BindsEveryVisibleTextToLocalizationKeys()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);

            Assert.That(_boundKeys[ButtonNamed("newGameButton")], Is.EqualTo(MenuTextKeys.MainNewGame));
            Assert.That(_boundKeys[ButtonNamed("optionsBackButton")], Is.EqualTo(CommonTextKeys.Back));
            Assert.That(_boundKeys[ButtonNamed("languagePortugueseButton")], Is.EqualTo(CommonTextKeys.LanguagePortugueseName));
            var english = UiStringCatalog.MergedEnglish();
            foreach (var key in _boundKeys.Values)
                Assert.That(english.ContainsKey(key), Is.True, key);
        }

        [Test]
        public void Online_AsksForANicknameAndReportsWhyTheLastAttemptFailed()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            string requested = null;
            _menu.QueueRequested += nickname => requested = nickname;
            _menu.Nickname = "Bia";

            _menu.Click("onlineButton");
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Online));
            Assert.That(Named("onlineError").ClassListContains("cm-hidden"), Is.True);
            _menu.Click("joinQueueButton");
            Assert.That(requested, Is.EqualTo("Bia"));

            _menu.ShowOnlineEntry(MenuTextKeys.OnlineErrorNickname);
            Assert.That(Named("onlineError").ClassListContains("cm-hidden"), Is.False);
            Assert.That(_boundKeys[(Label)Named("onlineError")], Is.EqualTo(MenuTextKeys.OnlineErrorNickname));
            _menu.Click("onlineBackButton");
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Main));
        }

        [Test]
        public void Online_QueueFillsSeatsTogglesBotsAndStepsBackToTheNickname()
        {
            _menu.InitializeCore(_parent, new GameSettings(), false);
            var votes = new List<bool>();
            var left = 0;
            _menu.StartWithBotsRequested += votes.Add;
            _menu.QueueLeft += () => left++;

            _menu.ShowOnlineQueue(new OnlineMenuState());
            Assert.That(_boundKeys[(Label)Named("queueStatus")], Is.EqualTo(MenuTextKeys.OnlineConnecting));
            Assert.That(ButtonNamed("startWithBotsButton").enabledSelf, Is.False);

            _menu.ShowOnlineQueue(new OnlineMenuState { IsQueued = true, Players = new[] { "Bia", "Leo" }, SecondsUntilBots = 12 });
            var seats = Named("queueSeats");
            Assert.That(seats.childCount, Is.EqualTo(4));
            Assert.That(seats.Query(className: "menu-online__seat--open").ToList(), Has.Count.EqualTo(2));
            Assert.That(_boundKeys[(Label)Named("queueHint")], Is.EqualTo(MenuTextKeys.OnlineBotsIn));

            _menu.Click("startWithBotsButton");
            _menu.ShowOnlineQueue(new OnlineMenuState { IsQueued = true, Players = new[] { "Bia", "Leo" }, WantsBots = true, BotVotes = 1 });
            Assert.That(_boundKeys[(Label)Named("queueHint")], Is.EqualTo(MenuTextKeys.OnlineBotVotes));
            _menu.Click("startWithBotsButton");
            Assert.That(votes, Is.EqualTo(new[] { true, false }));

            _menu.Click("leaveQueueButton");
            Assert.That(left, Is.EqualTo(1));
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Online));
            Assert.That(Named("onlineEntry").ClassListContains("cm-hidden"), Is.False);
            _menu.Back();
            Assert.That(_menu.CurrentScreen, Is.EqualTo(MenuScreen.Main));
        }

        [Test]
        public void Fullscreen_ButtonOnTheMainMenuAsksTheAppAndShowsTheState()
        {
            _menu.InitializeCore(_parent, new GameSettings { Fullscreen = false }, false);
            var requested = 0;
            _menu.FullscreenRequested += () => requested++;
            _menu.Click("menuFullscreenButton");
            Assert.That(requested, Is.EqualTo(1));

            _menu.SetFullscreen(true);
            Assert.That(Named("menuFullscreenGlyph").ClassListContains("glyph--fullscreen-exit"), Is.True);
            Assert.That(ButtonNamed("fullscreenOnButton").ClassListContains("cm-button--selected"), Is.True);
            _menu.SetFullscreen(false);
            Assert.That(Named("menuFullscreenGlyph").ClassListContains("glyph--fullscreen"), Is.True);
        }

        private VisualElement Named(string name) => _menu.Root.Q<VisualElement>(name);

        private Button ButtonNamed(string name)
        {
            var button = _parent.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            return button;
        }
    }
}
