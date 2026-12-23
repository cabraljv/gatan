#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>
    /// Main menu, new game, online, and options screens (UI Toolkit). Raises intents only; the app composition root
    /// owns the flow (starting matches, loading saves, quitting). Options persist and apply on every change.
    /// </summary>
    public sealed partial class MenuController : MonoBehaviour
    {
        public const string MainMenuAssetPath = "Packages/com.camitan.presentation.ui/Runtime/Menus/MainMenu.uxml";
        public const string NewGameAssetPath = "Packages/com.camitan.presentation.ui/Runtime/Menus/NewGame.uxml";
        public const string OptionsAssetPath = "Packages/com.camitan.presentation.ui/Runtime/Menus/Options.uxml";
        public const string OnlineAssetPath = "Packages/com.camitan.presentation.ui/Runtime/Menus/Online.uxml";

        private const string TableName = UiStringCatalog.TableName;
        private const string SelectedClass = "cm-button--selected";
        private static readonly RivalStyle[] RivalStyles = { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Merchant, RivalStyle.Warlord };

        [SerializeField] private VisualTreeAsset? _mainMenuAsset;
        [SerializeField] private VisualTreeAsset? _newGameAsset;
        [SerializeField] private VisualTreeAsset? _optionsAsset;
        [SerializeField] private VisualTreeAsset? _onlineAsset;

        private readonly Dictionary<Button, Action> _buttonActions = new Dictionary<Button, Action>();
        private readonly Dictionary<TextElement, (LocalizedString String, LocalizedString.ChangeHandler Handler)> _bindings =
            new Dictionary<TextElement, (LocalizedString, LocalizedString.ChangeHandler)>();

        private VisualElement? _root;
        private VisualElement? _mainScreen;
        private VisualElement? _newGameScreen;
        private VisualElement? _optionsScreen;
        private VisualElement? _onlineScreen;
        private GameSettings _settings = new GameSettings();
        private MatchOptions _pendingOptions = new MatchOptions();
        private bool _hasSavedMatch;
        private bool _optionsFromMainMenu;

        /// <summary>UXML package paths (main menu, new game, options, online) for editor tooling to load with AssetDatabase.</summary>
        public static IReadOnlyList<string> DefaultAssetPaths { get; } = new[] { MainMenuAssetPath, NewGameAssetPath, OptionsAssetPath, OnlineAssetPath };

        public event Action<MatchOptions>? StartMatchRequested;
        public event Action? ContinueRequested;
        public event Action? QuitRequested;
        /// <summary>The fullscreen button on the main menu; the app switches and calls <see cref="SetFullscreen"/>.</summary>
        public event Action? FullscreenRequested;
        public event Action<GameSettings>? SettingsApplied;
        /// <summary>Raised when options opened outside the main menu (pause menu) are closed.</summary>
        public event Action? OptionsClosed;

        /// <summary>True while any menu screen is shown.</summary>
        public bool IsVisible => CurrentScreen != MenuScreen.None;

        internal MenuScreen CurrentScreen { get; private set; }
        internal VisualElement? Root => _root;
        internal MatchOptions PendingOptions => _pendingOptions;
        internal GameSettings CurrentSettings => _settings;

        /// <summary>Test seam: settings persistence (defaults to PlayerPrefs).</summary>
        internal ISettingsStore? SettingsStore { get; set; }
        /// <summary>Test seam: how settings take effect (defaults to <see cref="GameSettings.Apply"/>).</summary>
        internal Action<GameSettings>? SettingsApplier { get; set; }
        /// <summary>Test seam: text binding (defaults to Unity Localization's "Camitan UI" table).</summary>
        internal Action<TextElement, string, object[]>? TextBinder { get; set; }

        /// <summary>Assigns the screen templates (the app scene generator calls this, or sets the serialized fields).</summary>
        public void SetAssets(VisualTreeAsset mainMenu, VisualTreeAsset newGame, VisualTreeAsset options, VisualTreeAsset online)
        {
            _mainMenuAsset = mainMenu;
            _newGameAsset = newGame;
            _optionsAsset = options;
            _onlineAsset = online;
        }

        /// <summary>Builds the screens inside <paramref name="document"/> and shows the main menu.</summary>
        public void Initialize(UIDocument document, GameSettings settings, bool hasSavedMatch)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));
            var parent = document.rootVisualElement
                ?? throw new InvalidOperationException("The menu UIDocument has no root visual element; assign its PanelSettings.");
            InitializeCore(parent, settings, hasSavedMatch);
        }

        internal void InitializeCore(VisualElement parent, GameSettings settings, bool hasSavedMatch)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            _settings = (settings ?? throw new ArgumentNullException(nameof(settings))).Clone();
            TearDown();
            _root = new VisualElement { name = "menuRoot", pickingMode = PickingMode.Ignore };
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.right = 0;
            _root.style.top = 0;
            _root.style.bottom = 0;
            _root.RegisterCallback<KeyDownEvent>(HandleKeyDown);
            _root.RegisterCallback<NavigationCancelEvent>(HandleNavigationCancel);
            parent.Add(_root);

            _mainScreen = AddScreen(LoadAsset(_mainMenuAsset, MainMenuAssetPath));
            _newGameScreen = AddScreen(LoadAsset(_newGameAsset, NewGameAssetPath));
            _optionsScreen = AddScreen(LoadAsset(_optionsAsset, OptionsAssetPath));
            _onlineScreen = AddScreen(LoadAsset(_onlineAsset, OnlineAssetPath));
            BindMainMenu(_mainScreen);
            BindNewGame(_newGameScreen);
            BindOptions(_optionsScreen);
            BindOnline(_onlineScreen);
            ShowMainMenu(hasSavedMatch);
        }

        /// <summary>Shows the main menu; Continue is visible only when a saved match exists.</summary>
        public void ShowMainMenu(bool hasSavedMatch)
        {
            _hasSavedMatch = hasSavedMatch;
            var continueButton = _mainScreen?.Q<Button>("continueButton");
            if (continueButton != null) continueButton.style.display = hasSavedMatch ? DisplayStyle.Flex : DisplayStyle.None;
            Show(MenuScreen.Main);
        }

        /// <summary>Shows options from outside the main menu (pause menu); Back hides it and raises <see cref="OptionsClosed"/>.</summary>
        public void ShowOptions()
        {
            _optionsFromMainMenu = false;
            Show(MenuScreen.Options);
        }

        /// <summary>Takes over settings changed outside the options screen (a HUD shortcut), so options never save stale values.</summary>
        public void UpdateSettings(GameSettings settings)
        {
            _settings = (settings ?? throw new ArgumentNullException(nameof(settings))).Clone();
            RefreshOptions();
        }

        /// <summary>Shows whether the game is fullscreen, on the main menu button and in the options.</summary>
        public void SetFullscreen(bool fullscreen)
        {
            var glyph = _mainScreen?.Q<VisualElement>("menuFullscreenGlyph");
            glyph?.EnableInClassList("glyph--fullscreen", !fullscreen);
            glyph?.EnableInClassList("glyph--fullscreen-exit", fullscreen);
            if (_settings.Fullscreen == fullscreen) return;
            _settings.Fullscreen = fullscreen;
            RefreshOptions();
        }

        /// <summary>Hides every screen; the menu root never blocks pointer input while hidden.</summary>
        public void HideAll() => Show(MenuScreen.None);

        /// <summary>Esc / cancel: steps back one screen.</summary>
        internal void Back()
        {
            switch (CurrentScreen)
            {
                case MenuScreen.NewGame:
                    ShowMainMenu(_hasSavedMatch);
                    break;
                case MenuScreen.Online:
                    BackFromOnline();
                    break;
                case MenuScreen.Options when _optionsFromMainMenu:
                    ShowMainMenu(_hasSavedMatch);
                    break;
                case MenuScreen.Options:
                    HideAll();
                    OptionsClosed?.Invoke();
                    break;
            }
        }

        /// <summary>Test seam: runs the click handler of the named button, as a pointer or submit would.</summary>
        internal void Click(string buttonName)
        {
            var button = _root?.Q<Button>(buttonName) ?? throw new ArgumentException($"No button named '{buttonName}'.", nameof(buttonName));
            if (!button.enabledSelf) return;
            if (_buttonActions.TryGetValue(button, out var action)) action();
        }

        private void OnDestroy() => TearDown();

        private void TearDown()
        {
            foreach (var binding in _bindings.Values) binding.String.StringChanged -= binding.Handler;
            _bindings.Clear();
            _buttonActions.Clear();
            _root?.RemoveFromHierarchy();
            _root = null;
            CurrentScreen = MenuScreen.None;
        }

        private VisualTreeAsset LoadAsset(VisualTreeAsset? assigned, string path)
        {
            if (assigned != null) return assigned;
#if UNITY_EDITOR
            var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            if (loaded != null) return loaded;
#endif
            throw new InvalidOperationException($"Menu template '{path}' is not assigned on {nameof(MenuController)}.");
        }

        private VisualElement AddScreen(VisualTreeAsset asset)
        {
            var container = asset.Instantiate();
            container.pickingMode = PickingMode.Ignore;
            container.style.position = Position.Absolute;
            container.style.left = 0;
            container.style.right = 0;
            container.style.top = 0;
            container.style.bottom = 0;
            container.style.display = DisplayStyle.None;
            _root!.Add(container);
            return container;
        }

        private void Show(MenuScreen screen)
        {
            CurrentScreen = screen;
            SetDisplayed(_mainScreen, screen == MenuScreen.Main);
            SetDisplayed(_newGameScreen, screen == MenuScreen.NewGame);
            SetDisplayed(_optionsScreen, screen == MenuScreen.Options);
            SetDisplayed(_onlineScreen, screen == MenuScreen.Online);
            VisualElement? focus = screen switch
            {
                MenuScreen.Main => _hasSavedMatch ? _mainScreen?.Q<Button>("continueButton") : _mainScreen?.Q<Button>("onlineButton"),
                MenuScreen.NewGame => _newGameScreen?.Q<Button>("startButton"),
                MenuScreen.Options => _optionsScreen?.Q<Button>("optionsBackButton"),
                // No default in the queue: a repeated Enter must not leave it.
                MenuScreen.Online => IsQueueShown ? null : _onlineScreen?.Q<TextField>("nicknameField"),
                _ => null
            };
            focus?.Focus();
        }

        private static void SetDisplayed(VisualElement? element, bool displayed)
        {
            if (element != null) element.style.display = displayed ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape || CurrentScreen == MenuScreen.None || CurrentScreen == MenuScreen.Main) return;
            Back();
            evt.StopPropagation();
        }

        private void HandleNavigationCancel(NavigationCancelEvent evt)
        {
            if (CurrentScreen == MenuScreen.None || CurrentScreen == MenuScreen.Main) return;
            Back();
            evt.StopPropagation();
        }

        // ---- main menu ----

        private void BindMainMenu(VisualElement screen)
        {
            WireButton(screen, "continueButton", MenuTextKeys.MainContinue, () => ContinueRequested?.Invoke());
            WireButton(screen, "onlineButton", MenuTextKeys.MainOnline, () => ShowOnlineEntry());
            WireButton(screen, "newGameButton", MenuTextKeys.MainNewGame, OpenNewGame);
            WireButton(screen, "optionsButton", MenuTextKeys.MainOptions, () =>
            {
                _optionsFromMainMenu = true;
                Show(MenuScreen.Options);
            });
            WireButton(screen, "quitButton", MenuTextKeys.MainQuit, () => QuitRequested?.Invoke());
            SetDisplayed(screen.Q<Button>("quitButton"), PlatformFeatures.CanQuit);
            WireButton(screen, "menuFullscreenButton", null, () => FullscreenRequested?.Invoke());
            SetDisplayed(screen.Q<Button>("menuFullscreenButton"), FullscreenControl.IsAvailable);
            BindText(screen.Q<Label>("footerLabel"), MenuTextKeys.MainFooter, Application.version);
        }

        // ---- new game ----

        private void OpenNewGame()
        {
            _pendingOptions.Seed = MatchOptions.NewRandomSeed();
            RefreshNewGame();
            Show(MenuScreen.NewGame);
        }

        private void BindNewGame(VisualElement screen)
        {
            BindText(screen.Q<Label>("newGameTitle"), MenuTextKeys.NewGameTitle);
            BindText(screen.Q<Label>("boardHeading"), MenuTextKeys.NewGameBoard);
            BindText(screen.Q<Label>("boardStarterName"), MenuTextKeys.BoardStarter);
            BindText(screen.Q<Label>("boardStarterHint"), MenuTextKeys.BoardStarterHint);
            BindText(screen.Q<Label>("boardBalancedName"), MenuTextKeys.BoardBalancedRandom);
            BindText(screen.Q<Label>("boardBalancedHint"), MenuTextKeys.BoardBalancedRandomHint);
            BindText(screen.Q<Label>("seedHeading"), MenuTextKeys.NewGameSeed);
            BindText(screen.Q<Label>("seedHint"), MenuTextKeys.NewGameSeedHint);
            BindText(screen.Q<Label>("victoryPointHeading"), MenuTextKeys.NewGameVictoryPointTarget);
            BindText(screen.Q<Label>("rivalsHeading"), MenuTextKeys.NewGameRivals);
            BindText(screen.Q<Label>("playerHint"), MenuTextKeys.NewGamePlayerHint);

            WireButton(screen, "boardStarterCard", null, () => SelectBoard(BoardKind.Starter));
            WireButton(screen, "boardBalancedCard", null, () => SelectBoard(BoardKind.BalancedRandom));
            WireButton(screen, "randomSeedButton", null, () =>
            {
                _pendingOptions.Seed = MatchOptions.NewRandomSeed();
                RefreshNewGame();
            });
            WireButton(screen, "victoryPointMinusButton", null, () => StepVictoryPoints(-1));
            WireButton(screen, "victoryPointPlusButton", null, () => StepVictoryPoints(1));
            WireButton(screen, "newGameBackButton", CommonTextKeys.Back, Back);
            WireButton(screen, "startButton", MenuTextKeys.NewGameStart, StartMatch);

            for (var seat = 0; seat < MatchOptions.RivalCount; seat++)
            {
                BindText(screen.Q<Label>($"rival{seat}Name"), CommonTextKeys.PlayerBot, HudSeats.FriendlyName(seat + 1));
                var row = screen.Q<VisualElement>($"rival{seat}Styles");
                if (row == null) continue;
                row.Clear();
                foreach (var style in RivalStyles)
                {
                    var button = new Button { name = $"rival{seat}Style{style}" };
                    button.AddToClassList("cm-pill");
                    button.AddToClassList("menu-choice");
                    row.Add(button);
                    var rivalSeat = seat;
                    var rivalStyle = style;
                    Wire(button, () => SelectRival(rivalSeat, rivalStyle));
                    BindText(button, MenuTextKeys.ForRival(style));
                }
            }
            RefreshNewGame();
        }

        private void SelectBoard(BoardKind board)
        {
            _pendingOptions.Board = board;
            RefreshNewGame();
        }

        private void StepVictoryPoints(int delta)
        {
            _pendingOptions.VictoryPointTarget = MatchOptions.ClampVictoryPointTarget(_pendingOptions.VictoryPointTarget + delta);
            RefreshNewGame();
        }

        private void SelectRival(int seat, RivalStyle style)
        {
            var rivals = new List<RivalStyle>(_pendingOptions.Rivals) { [seat] = style };
            _pendingOptions.Rivals = rivals.ToArray();
            RefreshNewGame();
        }

        private void StartMatch()
        {
            var seedField = _newGameScreen?.Q<TextField>("seedField");
            var options = _pendingOptions.Clone();
            options.Seed = MatchOptions.ParseSeed(seedField?.value) ?? MatchOptions.NewRandomSeed();
            StartMatchRequested?.Invoke(options);
        }

        private void RefreshNewGame()
        {
            var screen = _newGameScreen;
            if (screen == null) return;
            screen.Q<Button>("boardStarterCard")?.EnableInClassList(SelectedClass, _pendingOptions.Board == BoardKind.Starter);
            screen.Q<Button>("boardBalancedCard")?.EnableInClassList(SelectedClass, _pendingOptions.Board == BoardKind.BalancedRandom);
            var seedField = screen.Q<TextField>("seedField");
            seedField?.SetValueWithoutNotify(_pendingOptions.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var target = _pendingOptions.VictoryPointTarget;
            var value = screen.Q<Label>("victoryPointValue");
            if (value != null) value.text = target.ToString(System.Globalization.CultureInfo.InvariantCulture);
            screen.Q<Button>("victoryPointMinusButton")?.SetEnabled(target > MatchOptions.MinVictoryPointTarget);
            screen.Q<Button>("victoryPointPlusButton")?.SetEnabled(target < MatchOptions.MaxVictoryPointTarget);
            for (var seat = 0; seat < MatchOptions.RivalCount; seat++)
            {
                var selected = _pendingOptions.Rivals[seat];
                foreach (var style in RivalStyles)
                    screen.Q<Button>($"rival{seat}Style{style}")?.EnableInClassList(SelectedClass, style == selected);
                BindText(screen.Q<Label>($"rival{seat}Hint"), MenuTextKeys.HintForRival(selected));
            }
        }

        // ---- options ----

        private void BindOptions(VisualElement screen)
        {
            BindText(screen.Q<Label>("optionsTitle"), MenuTextKeys.OptionsTitle);
            BindText(screen.Q<Label>("languageHeading"), MenuTextKeys.OptionsLanguage);
            BindText(screen.Q<Label>("speedHeading"), MenuTextKeys.OptionsAnimationSpeed);
            BindText(screen.Q<Label>("speedOneLabel"), MenuTextKeys.OptionsSpeedOne);
            BindText(screen.Q<Label>("speedTwoLabel"), MenuTextKeys.OptionsSpeedTwo);
            BindText(screen.Q<Label>("qualityHeading"), MenuTextKeys.OptionsQuality);
            BindText(screen.Q<Label>("fullscreenHeading"), MenuTextKeys.OptionsFullscreen);
            BindText(screen.Q<Label>("actionCameraHeading"), MenuTextKeys.OptionsActionCamera);
            BindText(screen.Q<Label>("soundHeading"), MenuTextKeys.OptionsSound);

            WireButton(screen, "languageEnglishButton", CommonTextKeys.LanguageEnglishName,
                () => ChangeSettings(settings => settings.LocaleCode = GameSettings.EnglishLocale));
            WireButton(screen, "languagePortugueseButton", CommonTextKeys.LanguagePortugueseName,
                () => ChangeSettings(settings => settings.LocaleCode = GameSettings.PortugueseLocale));
            WireButton(screen, "speedOneButton", null, () => ChangeSettings(settings => settings.AnimationSpeed = 1));
            WireButton(screen, "speedTwoButton", null, () => ChangeSettings(settings => settings.AnimationSpeed = 2));
            WireButton(screen, "qualityPcButton", MenuTextKeys.OptionsQualityPc,
                () => ChangeSettings(settings => settings.QualityLevel = GameSettings.ResolveQualityLevel(QualityTier.PC, QualitySettings.names)));
            WireButton(screen, "qualityMobileButton", MenuTextKeys.OptionsQualityMobile,
                () => ChangeSettings(settings => settings.QualityLevel = GameSettings.ResolveQualityLevel(QualityTier.Mobile, QualitySettings.names)));
            WireButton(screen, "fullscreenOnButton", CommonTextKeys.On, () => ChangeSettings(settings => settings.Fullscreen = true));
            WireButton(screen, "fullscreenOffButton", CommonTextKeys.Off, () => ChangeSettings(settings => settings.Fullscreen = false));
            WireButton(screen, "actionCameraEveryoneButton", CommonTextKeys.CameraEveryone, () => ChangeSettings(settings => settings.ActionCamera = ActionCameraMode.Everyone));
            WireButton(screen, "actionCameraOwnButton", CommonTextKeys.CameraOwn, () => ChangeSettings(settings => settings.ActionCamera = ActionCameraMode.OwnActions));
            WireButton(screen, "actionCameraOffButton", CommonTextKeys.CameraOff, () => ChangeSettings(settings => settings.ActionCamera = ActionCameraMode.Off));
            WireButton(screen, "soundOnButton", CommonTextKeys.On, () => ChangeSettings(settings => settings.Sound = true));
            WireButton(screen, "soundOffButton", CommonTextKeys.Off, () => ChangeSettings(settings => settings.Sound = false));
            WireButton(screen, "optionsBackButton", CommonTextKeys.Back, Back);
            RefreshOptions();
        }

        private void ChangeSettings(Action<GameSettings> change)
        {
            _settings.FollowBrowserFullscreen();
            change(_settings);
            _settings.Save(SettingsStore ??= new PlayerPrefsSettingsStore());
            (SettingsApplier ?? (settings => settings.Apply()))(_settings);
            RefreshOptions();
            SettingsApplied?.Invoke(_settings.Clone());
        }

        private void RefreshOptions()
        {
            var screen = _optionsScreen;
            if (screen == null) return;
            screen.Q<Button>("languageEnglishButton")?.EnableInClassList(SelectedClass, _settings.LocaleCode == GameSettings.EnglishLocale);
            screen.Q<Button>("languagePortugueseButton")?.EnableInClassList(SelectedClass, _settings.LocaleCode == GameSettings.PortugueseLocale);
            screen.Q<Button>("speedOneButton")?.EnableInClassList(SelectedClass, _settings.AnimationSpeed == 1);
            screen.Q<Button>("speedTwoButton")?.EnableInClassList(SelectedClass, _settings.AnimationSpeed == 2);
            var level = _settings.QualityLevel >= 0 ? _settings.QualityLevel : QualitySettings.GetQualityLevel();
            var tier = GameSettings.TierForLevel(level, QualitySettings.names);
            screen.Q<Button>("qualityPcButton")?.EnableInClassList(SelectedClass, tier == QualityTier.PC);
            screen.Q<Button>("qualityMobileButton")?.EnableInClassList(SelectedClass, tier == QualityTier.Mobile);
            screen.Q<Button>("fullscreenOnButton")?.EnableInClassList(SelectedClass, _settings.Fullscreen);
            screen.Q<Button>("fullscreenOffButton")?.EnableInClassList(SelectedClass, !_settings.Fullscreen);
            screen.Q<Button>("actionCameraEveryoneButton")?.EnableInClassList(SelectedClass, _settings.ActionCamera == ActionCameraMode.Everyone);
            screen.Q<Button>("actionCameraOwnButton")?.EnableInClassList(SelectedClass, _settings.ActionCamera == ActionCameraMode.OwnActions);
            screen.Q<Button>("actionCameraOffButton")?.EnableInClassList(SelectedClass, _settings.ActionCamera == ActionCameraMode.Off);
            screen.Q<Button>("soundOnButton")?.EnableInClassList(SelectedClass, _settings.Sound);
            screen.Q<Button>("soundOffButton")?.EnableInClassList(SelectedClass, !_settings.Sound);
        }

        // ---- helpers ----

        private void WireButton(VisualElement screen, string name, string? textKey, Action action)
        {
            var button = screen.Q<Button>(name);
            if (button == null) return;
            Wire(button, action);
            if (textKey != null) BindText(button, textKey);
        }

        private void Wire(Button button, Action action)
        {
            if (_buttonActions.TryGetValue(button, out var previous)) button.clicked -= previous;
            _buttonActions[button] = action;
            button.clicked += action;
        }

        private void BindText(TextElement? element, string key, params object[] arguments)
        {
            if (element == null) return;
            if (TextBinder != null)
            {
                TextBinder(element, key, arguments);
                return;
            }
            if (_bindings.TryGetValue(element, out var previous))
            {
                if (previous.String.TableEntryReference.Key == key)
                {
                    if (arguments.Length == 0) return;
                    previous.String.Arguments = arguments;
                    previous.String.RefreshString();
                    return;
                }
                previous.String.StringChanged -= previous.Handler;
            }
            var localized = new LocalizedString(TableName, key);
            if (arguments.Length > 0) localized.Arguments = arguments;
            LocalizedString.ChangeHandler handler = value => element.text = value;
            _bindings[element] = (localized, handler);
            localized.StringChanged += handler;
        }
    }

    internal enum MenuScreen
    {
        None,
        Main,
        NewGame,
        Options,
        Online
    }
}
