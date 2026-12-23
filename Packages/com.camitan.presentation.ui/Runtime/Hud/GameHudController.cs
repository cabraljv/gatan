#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>
    /// Runtime UI Toolkit match HUD (spec: .docs/design/07-hud-and-menus.md). It projects the session's
    /// <see cref="PlayerView"/> and legal commands, submits only legal commands, and never evaluates rules.
    /// The app owns session construction, bots, and event animation.
    /// </summary>
    public sealed partial class GameHudController : MonoBehaviour
    {
        /// <summary>Package path of the HUD visual tree, for scene generators and UIDocument setup.</summary>
        public const string DefaultVisualTreePath = "Packages/com.camitan.presentation.ui/Runtime/Hud/GameHud.uxml";

        private const string TableName = UiStringCatalog.TableName;
        private const int MaxLogEntries = 80;
        private static readonly string[] TurnButtons =
            { "buildRoadButton", "buildVillageButton", "buildTownButton", "buyCardButton", "tradeButton", "rollButton", "endTurnButton" };

        [SerializeField] private UIDocument? _document;
        private IGameSession? _session;
        private PlayerId _player;
        private VisualElement? _root;
        private VisualElement? _boundRoot;
        private bool _initialized;
        private bool _animationsPaused;
        private int _animationSpeed = 1;
        private bool _rollHeld;
        private ActionCameraMode _actionCamera = ActionCameraMode.Everyone;
        private HudBuildMode _mode;
        private IReadOnlyList<SeatInfo>? _seatInfo;
        private HudSeats? _seats;
        private GameHudModel? _previousModel;
        private DiceRolledEvent? _lastRoll;
        private readonly Dictionary<PlayerId, int> _finalVictoryPoints = new Dictionary<PlayerId, int>();
        private readonly List<HudLogEntry> _log = new List<HudLogEntry>();
        private bool _logCollapsed = true;
        private bool _logChanged = true;
        private readonly BindingScope _mainBindings = new BindingScope();
        private IReadOnlyDictionary<string, string>? _fallbackStrings;

        public event Action<IReadOnlyList<GameEvent>>? EventsSubmitted;
        /// <summary>Raised with only the commands whose board targets should be highlighted right now.</summary>
        public event Action<IReadOnlyList<GameCommand>>? LegalCommandsUpdated;
        public event Action<string>? SaveRequested;
        public event Action<bool>? AnimationPauseRequested;
        public event Action<int>? AnimationSpeedRequested;
        public event Action? AnimationSkipRequested;
        public event Action? OptionsRequested;
        public event Action? MainMenuRequested;
        public event Action? QuitRequested;
        public event Action? RematchRequested;
        /// <summary>A zoom button was pressed: 1 to come closer, -1 to back away.</summary>
        public event Action<int>? ZoomRequested;
        /// <summary>The fullscreen button was pressed; the app switches and calls <see cref="SetFullscreen"/>.</summary>
        public event Action? FullscreenRequested;
        /// <summary>The player wants to leave the current close-up.</summary>
        public event Action? ActionSkipRequested;
        /// <summary>The camera button was pressed; carries the next mode. The app applies it and calls <see cref="SetActionCamera"/>.</summary>
        public event Action<ActionCameraMode>? ActionCameraRequested;
        /// <summary>A produced card reached this seat on screen.</summary>
        public event Action<PlayerId>? ResourceLanded;

        public GameHudModel? CurrentModel { get; private set; }

        /// <summary>The active main-phase build mode (<see cref="HudBuildMode.None"/> when nothing is picked).</summary>
        public HudBuildMode BuildMode => _mode;

        /// <summary>The commands last passed to <see cref="LegalCommandsUpdated"/>.</summary>
        public IReadOnlyList<GameCommand> HighlightedCommands { get; private set; } = Array.Empty<GameCommand>();

        /// <summary>
        /// Connects the HUD to the app-owned session and human seat. Safe to call again for a new session on the same
        /// document: log, dice, modals, seats, and build mode are reset and click handlers are wired once.
        /// </summary>
        public void Initialize(IGameSession session, PlayerId player, UIDocument? document = null)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _player = player;
            if (document != null) _document = document;
            if (_document == null) throw new InvalidOperationException("A UIDocument must be assigned before initializing the match HUD.");
            ResetMatchState();
            BindVisualTree(_document.rootVisualElement);
            _initialized = true;
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
            Refresh();
        }

        /// <summary>Names seats ("You" / "Rival n") and records rival styles. Call after <see cref="Initialize"/>.</summary>
        public void ConfigureSeats(IReadOnlyList<SeatInfo> seats)
        {
            _seatInfo = seats ?? throw new ArgumentNullException(nameof(seats));
            _seats = null;
            if (_initialized) Refresh();
        }

        /// <summary>Adds events the human did not submit (bot turns) to the log and dice display. Call <see cref="Refresh"/> afterwards.</summary>
        public void AppendEvents(IReadOnlyList<GameEvent> events)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            RecordEvents(events);
            if (_rollHeld) return;
            RenderLog();
            RenderDice();
        }

        /// <summary>
        /// Keeps the current log, hands, and decisions on screen while a submitted roll is still tumbling. The app calls
        /// this before presenting events with a <see cref="DiceRolledEvent"/>; <see cref="CompletePresentedEvent"/> releases it.
        /// </summary>
        public void HoldRollResults() => _rollHeld = true;

        /// <summary>Refreshes the view after external session changes such as bot turns.</summary>
        public void Refresh()
        {
            if (!_initialized || _session == null || _root == null) return;
            if (_rollHeld && CurrentModel != null)
            {
                foreach (var name in TurnButtons) _root.Q<Button>(name)?.SetEnabled(false);
                RenderControls();
                HighlightedCommands = Array.Empty<GameCommand>();
                LegalCommandsUpdated?.Invoke(HighlightedCommands);
                return;
            }
            var model = GameHudModel.Create(_session.GetPlayerView(_player), _session.GetLegalCommands(_player));
            CurrentModel = model;
            var seats = Seats(model);
            foreach (var line in HudEventLog.DescribeAwardChanges(_previousModel, model, seats)) AddLogEntry(line);
            _previousModel = model;
            if (_mode != HudBuildMode.None && (model.Phase != GamePhase.Main || !HudHighlights.IsAvailable(model.LegalCommands, _mode)))
                _mode = HudBuildMode.None;
            if (_victimHex.HasValue && model.LegalBanditMoves.Count(move => move.Target == _victimHex.Value) < 2) _victimHex = null;

            _mainBindings.Clear();
            RenderStaticText();
            RenderPrompt(model, seats);
            RenderPlayers(model, seats);
            RenderHand(model);
            RenderActions(model);
            RenderControls();
            RenderDice();
            RenderLog();
            RenderModal();

            HighlightedCommands = model.HighlightsFor(_mode);
            LegalCommandsUpdated?.Invoke(HighlightedCommands);
        }

        /// <summary>Enters a main-phase build mode; only that action's legal targets are highlighted.</summary>
        public void EnterBuildMode(HudBuildMode mode)
        {
            var model = CurrentModel;
            if (mode == HudBuildMode.None || model == null || model.Phase != GamePhase.Main || !HudHighlights.IsAvailable(model.LegalCommands, mode))
            {
                CancelBuildMode();
                return;
            }
            _mode = _mode == mode ? HudBuildMode.None : mode;
            Refresh();
        }

        /// <summary>Leaves build mode so nothing is highlighted in the main phase. Also closes a player-opened modal.</summary>
        public void CancelBuildMode()
        {
            var changed = _mode != HudBuildMode.None || _userModal != HudModalKind.None;
            _mode = HudBuildMode.None;
            _userModal = HudModalKind.None;
            if (changed) Refresh();
        }

        /// <summary>Called by the board interaction bridge when a human selects a highlighted vertex.</summary>
        public bool TrySubmitVertexTarget(BoardVertexId vertex)
        {
            var command = CurrentHighlights().FirstOrDefault(candidate =>
                candidate is PlaceSetupSettlementCommand setup && setup.Vertex.Equals(vertex) ||
                candidate is BuildSettlementCommand settlement && settlement.Vertex.Equals(vertex) ||
                candidate is UpgradeSettlementToCityCommand city && city.Vertex.Equals(vertex));
            return command != null && Submit(command);
        }

        /// <summary>Called by the board interaction bridge when a human selects a highlighted edge.</summary>
        public bool TrySubmitEdgeTarget(BoardEdgeId edge)
        {
            var command = CurrentHighlights().FirstOrDefault(candidate =>
                candidate is PlaceSetupRoadCommand setup && setup.Edge.Equals(edge) ||
                candidate is BuildRoadCommand road && road.Edge.Equals(edge));
            return command != null && Submit(command);
        }

        /// <summary>Called by the board bridge when a human selects a legal bandit hex; opens the victim picker when needed.</summary>
        public bool TrySubmitHexTarget(AxialCoord hex)
        {
            var moves = CurrentHighlights().OfType<MoveBanditCommand>().Where(command => command.Target == hex).ToArray();
            if (moves.Length == 0) return false;
            if (moves.Length == 1) return Submit(moves[0]);
            _victimHex = hex;
            Refresh();
            return true;
        }

        /// <summary>Shows or hides the pause overlay (Resume, Save, Options, Main menu, Quit).</summary>
        public void ShowPauseMenu(bool visible)
        {
            var overlay = _root?.Q<VisualElement>("pauseOverlay");
            if (overlay == null) return;
            if (visible && overlay.ClassListContains(Hidden) && _root!.Q<VisualElement>("pauseDialog") is { } dialog) HudMotion.Pop(dialog);
            overlay.EnableInClassList(Hidden, !visible);
        }

        /// <summary>True while the pause overlay is open.</summary>
        public bool IsPauseMenuVisible => _root?.Q<VisualElement>("pauseOverlay") is { } overlay && !overlay.ClassListContains("cm-hidden");

        /// <summary>Selects one of the supported project locales, provided in the Localization settings.</summary>
        public void SelectLocale(string localeCode)
        {
            if (string.IsNullOrWhiteSpace(localeCode)) throw new ArgumentException("A locale code is required.", nameof(localeCode));
            var locale = LocalizationSettings.AvailableLocales?.Locales.FirstOrDefault(candidate => candidate.Identifier.Code == localeCode);
            if (locale == null) return;
            LocalizationSettings.SelectedLocale = locale;
        }

        /// <summary>Toggles event playback pause and notifies the app-owned animation queue.</summary>
        public void RequestAnimationPauseToggle()
        {
            _animationsPaused = !_animationsPaused;
            AnimationPauseRequested?.Invoke(_animationsPaused);
            RenderControls();
        }

        /// <summary>Shows the camera mode the app uses, without raising <see cref="ActionCameraRequested"/>.</summary>
        public void SetActionCamera(ActionCameraMode mode)
        {
            _actionCamera = mode;
            RenderControls();
        }

        /// <summary>Shows whether the game is fullscreen; cheap enough to call every frame.</summary>
        public void SetFullscreen(bool fullscreen)
        {
            var glyph = _root?.Q<VisualElement>("fullscreenGlyph");
            if (glyph == null || glyph.ClassListContains("glyph--fullscreen-exit") == fullscreen) return;
            glyph.EnableInClassList("glyph--fullscreen", !fullscreen);
            glyph.EnableInClassList("glyph--fullscreen-exit", fullscreen);
        }

        /// <summary>Steps the camera through everyone, only me, and nobody.</summary>
        public void RequestNextActionCamera()
        {
            var next = _actionCamera switch
            {
                ActionCameraMode.Everyone => ActionCameraMode.OwnActions,
                ActionCameraMode.OwnActions => ActionCameraMode.Off,
                _ => ActionCameraMode.Everyone
            };
            SetActionCamera(next);
            ActionCameraRequested?.Invoke(next);
            ShowMessage(new HudText(GameHudTextKeys.MessageCamera, new HudText(CommonTextKeys.ForCamera(next))));
        }

        /// <summary>Requests one of the queue's supported playback speeds.</summary>
        public void RequestAnimationSpeed(int multiplier)
        {
            SetAnimationSpeed(multiplier);
            AnimationSpeedRequested?.Invoke(multiplier);
        }

        /// <summary>Shows the speed the app already plays at (for example the saved default) without requesting a change.</summary>
        public void SetAnimationSpeed(int multiplier)
        {
            if (multiplier != 1 && multiplier != 2) throw new ArgumentOutOfRangeException(nameof(multiplier));
            _animationSpeed = multiplier;
            RenderControls();
        }

        /// <summary>Requests that the app finish the current and pending visual events immediately.</summary>
        public void RequestAnimationSkip() => AnimationSkipRequested?.Invoke();

        private void OnEnable()
        {
            if (!_initialized) return;
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
            _mainBindings.Clear();
            _modalBindings.Clear();
        }

        private void HandleLocaleChanged(Locale _)
        {
            _logChanged = true;
            if (_initialized) Refresh();
        }

        private void ResetMatchState()
        {
            _mode = HudBuildMode.None;
            _seatInfo = null;
            _seats = null;
            _previousModel = null;
            _lastRoll = null;
            _animatedRoll = null;
            _presentationBusy = false;
            _rollHeld = false;
            _seatViews.Clear();
            _root?.Q<VisualElement>("playersPanel")?.Clear();
            ClearPresentation();
            _finalVictoryPoints.Clear();
            _log.Clear();
            _logChanged = true;
            _animationsPaused = false;
            ResetModalState();
            CurrentModel = null;
            HighlightedCommands = Array.Empty<GameCommand>();
            ShowPauseMenu(false);
            ResetOnlineState();
        }

        private HudSeats Seats(GameHudModel model) =>
            _seats ??= new HudSeats(_player, model.Players.Select(player => player.Id), _seatInfo);

        private IReadOnlyList<GameCommand> CurrentHighlights()
        {
            if (_session == null) return Array.Empty<GameCommand>();
            var model = GameHudModel.Create(_session.GetPlayerView(_player), _session.GetLegalCommands(_player));
            if (_mode != HudBuildMode.None && (model.Phase != GamePhase.Main || !HudHighlights.IsAvailable(model.LegalCommands, _mode)))
                _mode = HudBuildMode.None;
            return model.HighlightsFor(_mode);
        }

        private bool Submit(GameCommand command)
        {
            if (_presentationBusy || _session == null || !_session.GetLegalCommands(_player).Any(legal => legal.Equals(command))) return false;
            var result = _session.SubmitCommand(command);
            if (!result.IsSuccess)
            {
                ShowMessage(GameHudTextKeys.MessageActionRejected);
                Refresh();
                return false;
            }
            if (command is BuildRoadCommand || command is BuildSettlementCommand || command is UpgradeSettlementToCityCommand)
                _mode = HudBuildMode.None;
            if (command is MoveBanditCommand) _victimHex = null;
            if (command is PlayYearOfPlentyCommand || command is PlayMonopolyCommand || command is ProposeOpenTradeCommand) _userModal = HudModalKind.None;
            RecordEvents(result.Value);
            EventsSubmitted?.Invoke(result.Value);
            Refresh();
            return true;
        }

        private void RecordEvents(IReadOnlyList<GameEvent> events)
        {
            var model = CurrentModel;
            var seats = model != null ? Seats(model) : new HudSeats(_player, Array.Empty<PlayerId>(), _seatInfo);
            HoldGains(events);
            foreach (var gameEvent in events)
            {
                if (gameEvent is GameWonEvent won) _finalVictoryPoints[won.PlayerId] = won.VictoryPoints;
            }
            foreach (var line in HudEventLog.Describe(events, seats)) AddLogEntry(line);
        }

        private void AddLogEntry(HudLogEntry entry)
        {
            _log.Add(entry);
            _logChanged = true;
            if (_log.Count > MaxLogEntries) _log.RemoveRange(0, _log.Count - MaxLogEntries);
        }

        private void RequestSave()
        {
            if (_session is LocalGameSession local)
            {
                var result = local.SaveToJson();
                if (result.IsSuccess)
                {
                    SaveRequested?.Invoke(result.Value);
                    ShowMessage(GameHudTextKeys.MessageSaved);
                    return;
                }
            }
            ShowMessage(GameHudTextKeys.MessageSaveFailed);
        }

        // ---- localization helpers ----

        /// <summary>Synchronous lookup used for composed text; falls back to the PT-BR default when the table is not ready.</summary>
        private string Localize(string key)
        {
            try
            {
                var value = LocalizationSettings.StringDatabase.GetLocalizedString(TableName, key);
                if (!string.IsNullOrEmpty(value)) return value;
            }
            catch (Exception)
            {
                // Localization not initialized (e.g. edit mode); use defaults below.
            }
            // A browser loads the tables in the background, so the first lookups after a language change land here too.
            _fallbackStrings ??= UiStringCatalog.MergedPortuguese();
            return _fallbackStrings.TryGetValue(key, out var fallback) ? fallback : key;
        }

        private string Resolve(HudText text) => text.Resolve(Localize);

        /// <summary>Binds a text element through a LocalizedString (nested arguments resolved now; a locale change refreshes everything).</summary>
        private void Bind(TextElement? element, HudText text, BindingScope? scope = null)
        {
            if (element == null) return;
            (scope ?? _mainBindings).Bind(text.Key, text.ResolveArguments(Localize), value => element.text = value);
        }

        private void Bind(TextElement? element, string key, params object[] arguments) => Bind(element, new HudText(key, arguments));

        private sealed class BindingScope
        {
            private readonly List<(LocalizedString String, LocalizedString.ChangeHandler Handler)> _bindings =
                new List<(LocalizedString, LocalizedString.ChangeHandler)>();

            public void Bind(string key, object[] arguments, LocalizedString.ChangeHandler update)
            {
                var localized = new LocalizedString(TableName, key) { Arguments = arguments.Length > 0 ? arguments : null };
                localized.StringChanged += update;
                _bindings.Add((localized, update));
                localized.RefreshString();
            }

            public void Clear()
            {
                foreach (var binding in _bindings) binding.String.StringChanged -= binding.Handler;
                _bindings.Clear();
            }
        }
    }
}
