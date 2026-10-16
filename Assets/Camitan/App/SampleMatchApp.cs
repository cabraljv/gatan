#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Bots;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Session;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Camitan.App
{
    /// <summary>
    /// Composition root: owns the app flow (main menu → match → game over), builds sessions and bot seats from
    /// menu options, and bridges the board, HUD, menus, and animation queue. It never evaluates rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SampleMatchApp : MonoBehaviour
    {
        public const string SaveKey = "Camitan.LocalMatch.Save.v1";
        public const string RivalsKey = "Camitan.LocalMatch.Rivals.v1";
        private const float HexRadius = 1f;
        private const float VertexHitRadius = 0.5f;
        private const float EdgeHitRadius = 0.42f;
        private const float MenuOrbitDegreesPerSecond = 4f;
        private const ulong DemoBoardSeed = 20261015UL;

        [SerializeField] private BoardView? boardView;
        [SerializeField] private BoardLegalTargetHighlighter? highlighter;
        [SerializeField] private BoardEventAnimationQueue? animationQueue;
        [SerializeField] private GameHudController? hud;
        [SerializeField] private UIDocument? uiDocument;
        [SerializeField] private MenuController? menus;
        [SerializeField] private UIDocument? menuDocument;
        [SerializeField] private Camera? boardCamera;
        [SerializeField, Tooltip("Skip the main menu and start a match immediately (used by automated tests).")]
        private bool startMatchImmediately;

        private static readonly PlayerId HumanPlayer = new PlayerId(0);
        private static readonly PlayerId[] Players = { new PlayerId(0), new PlayerId(1), new PlayerId(2), new PlayerId(3) };

        private readonly ISettingsStore settingsStore = new PlayerPrefsSettingsStore();
        private GameSettings settings = new GameSettings();
        private BoardCameraRig? cameraRig;
        private BoardCameraInput? cameraInput;
        private InputActionMap? inputActions;
        private InputAction? selectBoardTarget;
        private InputAction? backAction;
        private IGameSession? session;
        private BotTurnScheduler? botScheduler;
        private BoardDefinition? board;
        private MatchOptions? currentOptions;
        private IReadOnlyList<GameCommand> highlightedCommands = Array.Empty<GameCommand>();
        private bool hudEventsBound;
        private float botWaitSeconds = 10f;
        private float turnElapsedSeconds;
        private PlayerId? timedPlayer;

        public IGameSession? Session => session;
        public bool InMatch => session != null;

        private void Start()
        {
            ResolveReferences();
            ConfigureInput();
            settings = GameSettings.Load(settingsStore);
            settings.Apply();
            animationQueue!.SetSpeed(settings.AnimationSpeed);

            FillScreen(uiDocument!.rootVisualElement);
            FillScreen(menuDocument!.rootVisualElement);
            menus!.Initialize(menuDocument!, settings, HasSavedMatch());
            menus.StartMatchRequested += StartNewMatch;
            menus.ContinueRequested += ContinueSavedMatch;
            menus.QuitRequested += Quit;
            menus.SettingsApplied += ApplySettings;
            BindHudEvents();

            if (startMatchImmediately) StartNewMatch(new MatchOptions());
            else ShowMainMenu();
        }

        private void ResolveReferences()
        {
            boardView ??= FindAnyObjectByType<BoardView>();
            highlighter ??= FindAnyObjectByType<BoardLegalTargetHighlighter>();
            animationQueue ??= FindAnyObjectByType<BoardEventAnimationQueue>();
            hud ??= FindAnyObjectByType<GameHudController>();
            if (uiDocument == null && hud != null) uiDocument = hud.GetComponent<UIDocument>();
            menus ??= FindAnyObjectByType<MenuController>();
            if (menuDocument == null && menus != null) menuDocument = menus.GetComponent<UIDocument>();
            boardCamera ??= FindAnyObjectByType<Camera>();
            cameraRig = FindAnyObjectByType<BoardCameraRig>();
            cameraInput = FindAnyObjectByType<BoardCameraInput>();
            var missing = new List<string>();
            if (boardView == null) missing.Add(nameof(boardView));
            if (highlighter == null) missing.Add(nameof(highlighter));
            if (animationQueue == null) missing.Add(nameof(animationQueue));
            if (hud == null) missing.Add(nameof(hud));
            if (uiDocument == null) missing.Add(nameof(uiDocument));
            if (menus == null) missing.Add(nameof(menus));
            if (menuDocument == null) missing.Add(nameof(menuDocument));
            if (boardCamera == null) missing.Add(nameof(boardCamera));
            if (missing.Count > 0)
                throw new InvalidOperationException("The match scene is missing required references: " + string.Join(", ", missing) + ".");
        }

        // ---- flow -----------------------------------------------------------------------------------------

        private void ShowMainMenu()
        {
            EndMatchState();
            var demo = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), DemoBoardSeed);
            board = null;
            boardView!.Render(demo);
            highlighter!.SetTargets(demo, Array.Empty<AxialCoord>(), Array.Empty<BoardVertexId>(), Array.Empty<BoardEdgeId>());
            cameraRig?.ResetView(Vector3.zero);
            SetHudVisible(false);
            if (cameraInput != null) cameraInput.enabled = false;
            menus!.ShowMainMenu(HasSavedMatch());
        }

        /// <summary>Starts a new match from menu options (also used by automated tests).</summary>
        public void StartNewMatch(MatchOptions options)
        {
            var rules = new RulesConfig(victoryPointTarget: options.VictoryPointTarget);
            IBoardGenerator generator = options.Board == BoardKind.BalancedRandom
                ? new BalancedRandomBoardGenerator()
                : new StarterBoardGenerator();
            var created = new LocalGameSession(new MatchSetup(options.Seed, rules, BoardLayout.CreateStandard(), generator, Players));
            PlayerPrefs.SetString(RivalsKey, string.Join(",", options.Rivals));
            BeginMatch(created, options);
            PersistSave();
        }

        private void ContinueSavedMatch()
        {
            if (!HasSavedMatch()) return;
            var loaded = LocalGameSession.LoadFromJson(PlayerPrefs.GetString(SaveKey));
            if (!loaded.IsSuccess)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                menus!.ShowMainMenu(false);
                return;
            }
            var options = new MatchOptions { Rivals = LoadRivalStyles() };
            BeginMatch(loaded.Value, options);
        }

        private void BeginMatch(IGameSession created, MatchOptions options)
        {
            EndMatchState();
            session = created;
            currentOptions = options;
            var rivals = options.Rivals;
            var seats = new List<BotSeat>();
            var seatInfo = new List<SeatInfo> { new SeatInfo(HumanPlayer, true, null) };
            for (var index = 1; index < Players.Length; index++)
            {
                var style = rivals.Count >= index ? rivals[index - 1] : RivalStyle.Balanced;
                seats.Add(new BotSeat(Players[index], new HeuristicBotStrategy(), 1103UL * (ulong)index + options.Seed, ToPersonality(style)));
                seatInfo.Add(new SeatInfo(Players[index], false, style));
            }
            botScheduler = new BotTurnScheduler(session, seats);

            var view = session.GetPlayerView(HumanPlayer);
            board = view.Board;
            boardView!.Render(view);
            cameraRig?.ResetView(Vector3.zero);
            if (cameraInput != null) cameraInput.enabled = true;
            menus!.HideAll();
            SetHudVisible(true);
            hud!.Initialize(session, HumanPlayer, uiDocument);
            hud.ConfigureSeats(seatInfo);
            hud.ConfigureTileProjection(hex => {
                var screen = boardCamera!.WorldToScreenPoint(HexCenter(hex) + Vector3.up * 0.6f);
                return new Vector2(screen.x, Screen.height - screen.y);
            });
            hud.Refresh();
            botWaitSeconds = 10f;
        }

        private void EndMatchState()
        {
            animationQueue?.Clear();
            if (animationQueue != null)
            {
                animationQueue.IsPaused = false;
                animationQueue.IsSuspended = false;
            }
            session = null;
            botScheduler = null;
            highlightedCommands = Array.Empty<GameCommand>();
            timedPlayer = null;
            turnElapsedSeconds = 0f;
            botWaitSeconds = 10f;
        }

        private void ReturnToMainMenu()
        {
            PersistSave();
            ShowMainMenu();
        }

        private void Rematch()
        {
            var options = currentOptions ?? new MatchOptions();
            options.Seed = MatchOptions.NewRandomSeed();
            StartNewMatch(options);
        }

        private void Quit()
        {
            PersistSave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ApplySettings(GameSettings applied)
        {
            settings = applied;
            animationQueue!.SetSpeed(applied.AnimationSpeed);
        }

        // ---- HUD bridge -----------------------------------------------------------------------------------

        private void BindHudEvents()
        {
            if (hudEventsBound) return;
            animationQueue!.AnimationStarted += hud!.PresentEvent;
            animationQueue.AnimationStarted += boardView!.PresentProduction;
            animationQueue.AnimationCompleted += hud.CompletePresentedEvent;
            hud.LegalCommandsUpdated += UpdateHighlights;
            hud.EventsSubmitted += OnHumanEventsSubmitted;
            hud.SaveRequested += json => StoreSave(json);
            hud.AnimationPauseRequested += paused => animationQueue!.IsPaused = paused;
            hud.AnimationSpeedRequested += speed => animationQueue!.SetSpeed(speed);
            hud.AnimationSkipRequested += () => animationQueue!.SkipAll();
            hud.OptionsRequested += () => menus!.ShowOptions();
            hud.MainMenuRequested += ReturnToMainMenu;
            hud.QuitRequested += Quit;
            hud.RematchRequested += Rematch;
            hudEventsBound = true;
        }

        private void UpdateHighlights(IReadOnlyList<GameCommand> commands)
        {
            highlightedCommands = commands;
            if (board == null) return;
            var vertices = commands.Select(command =>
            {
                if (command is PlaceSetupSettlementCommand setup) return (BoardVertexId?)setup.Vertex;
                if (command is BuildSettlementCommand settlement) return settlement.Vertex;
                if (command is UpgradeSettlementToCityCommand city) return city.Vertex;
                return null;
            }).Where(vertex => vertex.HasValue).Select(vertex => vertex!.Value);
            var edges = commands.Select(command =>
            {
                if (command is PlaceSetupRoadCommand setup) return (BoardEdgeId?)setup.Edge;
                if (command is BuildRoadCommand road) return road.Edge;
                return null;
            }).Where(edge => edge.HasValue).Select(edge => edge!.Value);
            var hexes = commands.OfType<MoveBanditCommand>().Select(command => command.Target).Distinct();
            highlighter!.SetTargets(board, hexes, vertices, edges);
        }

        private void OnHumanEventsSubmitted(IReadOnlyList<GameEvent> events)
        {
            animationQueue!.EnqueueEvents(events);
            hud!.SetPresentationBusy(true);
            var view = session!.GetPlayerView(HumanPlayer);
            boardView!.Render(view);
            if (view.Winner.HasValue) PlayerPrefs.DeleteKey(SaveKey);
            botWaitSeconds = 10f;
        }

        private void AdvanceBotsToHumanTurn()
        {
            if (session == null || botScheduler == null) return;
            var result = botScheduler.ExecuteNextCommand();
            botWaitSeconds = 10f;
            if (result.IsFailure) Debug.LogError(result.Error);
            if (result.IsSuccess && result.Value.Executed)
            {
                animationQueue!.EnqueueEvents(result.Value.Events);
                hud!.SetPresentationBusy(true);
                hud!.AppendEvents(result.Value.Events);
                botWaitSeconds = 10f;
            }
            var view = session.GetPlayerView(HumanPlayer);
            boardView!.Render(view);
            hud!.Refresh();
            if (view.Winner.HasValue) PlayerPrefs.DeleteKey(SaveKey);
        }

        // ---- input ----------------------------------------------------------------------------------------

        private void ConfigureInput()
        {
            inputActions = new InputActionMap("BoardSelection");
            selectBoardTarget = inputActions.AddAction("SelectBoardTarget", InputActionType.Button);
            selectBoardTarget.AddBinding("<Mouse>/leftButton");
            selectBoardTarget.AddBinding("<Touchscreen>/primaryTouch/press");
            backAction = inputActions.AddAction("Back", InputActionType.Button);
            backAction.AddBinding("<Keyboard>/escape");
            inputActions.Enable();
        }

        private void Update()
        {
            if (!InMatch)
            {
                cameraRig?.Orbit(new Vector2(MenuOrbitDegreesPerSecond * Time.unscaledDeltaTime / 0.18f, 0f));
                return;
            }
            var busy = AdvanceMatchTime(Time.unscaledDeltaTime);
            if (backAction != null && backAction.WasPressedThisFrame() && !menus!.IsVisible)
            {
                if (highlightedCommands.Count > 0 && !IsForcedTargetPhase()) hud!.CancelBuildMode();
                else hud!.ShowPauseMenu(true);
            }
            if (selectBoardTarget == null || !selectBoardTarget.WasPressedThisFrame() || menus!.IsVisible || hud!.IsPauseMenuVisible || busy) return;
            if (!TryGetPointerPosition(out var screenPosition) || IsOverUi(screenPosition)) return;
            if (boardCamera == null || board == null || !TryGetBoardPoint(screenPosition, out var point)) return;

            if (highlightedCommands.OfType<MoveBanditCommand>().Any() && TryFindNearestHex(point, out var hex)) hud!.TrySubmitHexTarget(hex);
            else if (TryFindNearestVertex(point, out var vertex)) hud!.TrySubmitVertexTarget(vertex);
            else if (TryFindNearestEdge(point, out var edge)) hud!.TrySubmitEdgeTarget(edge);
        }

        // Kept separate from input so pacing can be verified with explicit elapsed time.
        private bool AdvanceMatchTime(float deltaSeconds)
        {
            var view = session!.GetPlayerView(HumanPlayer);
            if (timedPlayer != view.CurrentPlayerId)
            {
                timedPlayer = view.CurrentPlayerId;
                turnElapsedSeconds = 0f;
            }
            var paused = menus!.IsVisible || hud!.IsPauseMenuVisible || animationQueue!.IsPaused;
            animationQueue!.IsSuspended = menus!.IsVisible || hud!.IsPauseMenuVisible;
            var busy = animationQueue!.IsAnimating || animationQueue.PendingCount > 0;
            hud!.SetPresentationBusy(busy);
            if (!paused && view.Phase != GamePhase.GameOver)
            {
                turnElapsedSeconds += deltaSeconds;
                // Query legality to support bot trade responses/discards during a human turn.
                if (!busy && session.GetLegalCommands(HumanPlayer).Count == 0)
                {
                    botWaitSeconds = Mathf.Max(0f, botWaitSeconds - deltaSeconds);
                    if (botWaitSeconds <= 0f) AdvanceBotsToHumanTurn();
                }
            }
            hud.SetTurnTiming(turnElapsedSeconds, botWaitSeconds);
            return animationQueue.IsAnimating || animationQueue.PendingCount > 0;
        }

        private bool IsForcedTargetPhase() =>
            highlightedCommands.Any(command => command is PlaceSetupSettlementCommand || command is PlaceSetupRoadCommand
                || command is MoveBanditCommand);

        private bool TryFindNearestVertex(Vector3 point, out BoardVertexId best)
        {
            best = default;
            var nearest = VertexHitRadius * VertexHitRadius;
            var found = false;
            foreach (var command in highlightedCommands)
            {
                BoardVertexId candidate;
                if (command is PlaceSetupSettlementCommand setup) candidate = setup.Vertex;
                else if (command is BuildSettlementCommand settlement) candidate = settlement.Vertex;
                else if (command is UpgradeSettlementToCityCommand city) candidate = city.Vertex;
                else continue;
                var position = (HexCenter(candidate.A) + HexCenter(candidate.B) + HexCenter(candidate.C)) / 3f;
                var distance = HorizontalDistanceSquared(point, position);
                if (distance >= nearest) continue;
                nearest = distance;
                best = candidate;
                found = true;
            }
            return found;
        }

        private bool TryFindNearestHex(Vector3 point, out AxialCoord best)
        {
            best = default;
            var nearest = HexRadius * HexRadius * 0.32f;
            var found = false;
            foreach (var candidate in highlightedCommands.OfType<MoveBanditCommand>().Select(command => command.Target).Distinct())
            {
                var distance = HorizontalDistanceSquared(point, HexCenter(candidate));
                if (distance >= nearest) continue;
                nearest = distance;
                best = candidate;
                found = true;
            }
            return found;
        }

        private bool TryFindNearestEdge(Vector3 point, out BoardEdgeId best)
        {
            best = default;
            var nearest = EdgeHitRadius * EdgeHitRadius;
            var found = false;
            foreach (var command in highlightedCommands)
            {
                BoardEdgeId candidate;
                if (command is PlaceSetupRoadCommand setup) candidate = setup.Edge;
                else if (command is BuildRoadCommand road) candidate = road.Edge;
                else continue;
                var position = (HexCenter(candidate.A) + HexCenter(candidate.B)) * 0.5f;
                var distance = HorizontalDistanceSquared(point, position);
                if (distance >= nearest) continue;
                nearest = distance;
                best = candidate;
                found = true;
            }
            return found;
        }

        private bool TryGetBoardPoint(Vector2 screenPosition, out Vector3 point)
        {
            var ray = boardCamera!.ScreenPointToRay(screenPosition);
            var plane = new Plane(Vector3.up, new Vector3(0f, 0.13f, 0f));
            if (plane.Raycast(ray, out var distance))
            {
                point = ray.GetPoint(distance);
                return true;
            }
            point = default;
            return false;
        }

        /// <summary>True when the pointer is over an interactive or opaque UI element of either document.</summary>
        private bool IsOverUi(Vector2 screenPosition) =>
            IsOverDocument(uiDocument, screenPosition) || IsOverDocument(menuDocument, screenPosition);

        private static bool IsOverDocument(UIDocument? document, Vector2 screenPosition)
        {
            var root = document?.rootVisualElement;
            if (root?.panel == null || root.resolvedStyle.display == DisplayStyle.None) return false;
            var panelPosition = RuntimePanelUtils.ScreenToPanel(root.panel, screenPosition);
            var picked = root.panel.Pick(panelPosition);
            for (var current = picked; current != null && current != root; current = current.parent)
            {
                if (current is Button || current is Toggle || current is TextField || current is ScrollView) return true;
                foreach (var blocking in BlockingClasses)
                    if (current.ClassListContains(blocking)) return true;
            }
            return false;
        }

        private static readonly string[] BlockingClasses =
            { "cm-panel", "cm-parchment", "cm-modal", "cm-backdrop", "cm-toast", "cm-button", "cm-icon-button", "panel", "overlay" };

        private static bool TryGetPointerPosition(out Vector2 position)
        {
            if (Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true)
            {
                position = Touchscreen.current.primaryTouch.position.ReadValue();
                return true;
            }
            if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                position = Mouse.current.position.ReadValue();
                return true;
            }
            position = default;
            return false;
        }

        private static float HorizontalDistanceSquared(Vector3 first, Vector3 second)
        {
            var x = first.x - second.x;
            var z = first.z - second.z;
            return x * x + z * z;
        }

        private static Vector3 HexCenter(AxialCoord position) =>
            new Vector3(Mathf.Sqrt(3f) * HexRadius * (position.Q + position.R * 0.5f), 0f,
                1.5f * HexRadius * position.R);

        // ---- persistence ----------------------------------------------------------------------------------

        private static bool HasSavedMatch() => PlayerPrefs.HasKey(SaveKey);

        private void PersistSave()
        {
            if (session is LocalGameSession local && !session.GetPlayerView(HumanPlayer).Winner.HasValue)
            {
                var saved = local.SaveToJson();
                if (saved.IsSuccess) StoreSave(saved.Value);
            }
        }

        private static void StoreSave(string json)
        {
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
        }

        private static IReadOnlyList<RivalStyle> LoadRivalStyles()
        {
            var stored = PlayerPrefs.GetString(RivalsKey, string.Empty);
            var styles = stored.Split(',')
                .Select(value => Enum.TryParse<RivalStyle>(value, out var style) ? style : RivalStyle.Balanced)
                .Take(3).ToList();
            while (styles.Count < 3) styles.Add(RivalStyle.Balanced);
            return styles;
        }

        /// <summary>Both documents share one panel; each root must cover the screen instead of stacking in flow.</summary>
        private static void FillScreen(VisualElement root)
        {
            root.style.position = Position.Absolute;
            root.style.left = 0f;
            root.style.top = 0f;
            root.style.right = 0f;
            root.style.bottom = 0f;
            root.pickingMode = PickingMode.Ignore;
        }

        private void SetHudVisible(bool visible)
        {
            var root = uiDocument?.rootVisualElement;
            if (root != null) root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static BotPersonality ToPersonality(RivalStyle style)
        {
            switch (style)
            {
                case RivalStyle.Builder: return BotPersonality.Builder;
                case RivalStyle.Merchant: return BotPersonality.Merchant;
                case RivalStyle.Warlord: return BotPersonality.Warlord;
                default: return BotPersonality.Balanced;
            }
        }

        private void OnApplicationQuit() => PersistSave();

        private void OnDestroy()
        {
            inputActions?.Disable();
            inputActions?.Dispose();
        }
    }
}
