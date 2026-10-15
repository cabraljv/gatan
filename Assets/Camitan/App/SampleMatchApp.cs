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
    /// <summary>Composes the runtime match, board, bot seats, HUD, and presentation event queue.</summary>
    [DisallowMultipleComponent]
    public sealed class SampleMatchApp : MonoBehaviour
    {
        private const string SaveKey = "Camitan.LocalMatch.Save.v1";
        private const float HexRadius = 1f;
        private const float VertexHitRadius = 0.5f;
        private const float EdgeHitRadius = 0.42f;

        [SerializeField] private BoardView? boardView;
        [SerializeField] private BoardLegalTargetHighlighter? highlighter;
        [SerializeField] private BoardEventAnimationQueue? animationQueue;
        [SerializeField] private GameHudController? hud;
        [SerializeField] private UIDocument? uiDocument;
        [SerializeField] private Camera? boardCamera;
        [SerializeField] private bool resumeSavedMatch = true;
        [SerializeField] private ulong newMatchSeed = 20261015UL;

        private readonly PlayerId humanPlayer = new PlayerId(0);
        private readonly PlayerId[] players = { new PlayerId(0), new PlayerId(1), new PlayerId(2), new PlayerId(3) };
        private BotTurnScheduler? botScheduler;
        private readonly BotSeat[] botSeats =
        {
            new BotSeat(new PlayerId(1), new HeuristicBotStrategy(), 1103UL, BotPersonality.Balanced),
            new BotSeat(new PlayerId(2), new HeuristicBotStrategy(), 2207UL, BotPersonality.Builder),
            new BotSeat(new PlayerId(3), new HeuristicBotStrategy(), 3313UL, BotPersonality.Merchant)
        };
        private InputActionMap? inputActions;
        private InputAction? selectBoardTarget;
        private IGameSession? session;
        private BoardDefinition? board;
        private IReadOnlyList<GameCommand> humanLegalCommands = Array.Empty<GameCommand>();

        public IGameSession? Session => session;

        private void Start()
        {
            ResolveReferences();
            ConfigureSelectionInput();
            session = LoadOrCreateSession();
            botScheduler = new BotTurnScheduler(session, botSeats);
            var initialView = session.GetPlayerView(humanPlayer);
            board = initialView.Board;
            boardView!.Render(initialView);
            hud!.Initialize(session, humanPlayer, uiDocument);
            hud.LegalCommandsUpdated += UpdateLegalTargets;
            hud.EventsSubmitted += OnEventsSubmitted;
            hud.SaveRequested += PersistSave;
            hud.AnimationPauseRequested += paused => animationQueue!.IsPaused = paused;
            hud.AnimationSpeedRequested += speed => animationQueue!.SetSpeed(speed);
            hud.AnimationSkipRequested += () => animationQueue!.SkipAll();
            hud.Refresh();
            AdvanceBotsToHumanTurn();
        }

        private void ResolveReferences()
        {
            boardView ??= FindAnyObjectByType<BoardView>();
            highlighter ??= FindAnyObjectByType<BoardLegalTargetHighlighter>();
            animationQueue ??= FindAnyObjectByType<BoardEventAnimationQueue>();
            hud ??= FindAnyObjectByType<GameHudController>();
            if (uiDocument == null && hud != null) uiDocument = hud.GetComponent<UIDocument>();
            boardCamera ??= FindAnyObjectByType<Camera>();
            var missing = new List<string>();
            if (boardView == null) missing.Add(nameof(boardView));
            if (highlighter == null) missing.Add(nameof(highlighter));
            if (animationQueue == null) missing.Add(nameof(animationQueue));
            if (hud == null) missing.Add(nameof(hud));
            if (uiDocument == null) missing.Add(nameof(uiDocument));
            if (boardCamera == null) missing.Add(nameof(boardCamera));
            if (missing.Count > 0)
                throw new InvalidOperationException("The sample match scene is missing required references: " + string.Join(", ", missing) + ".");
        }

        private IGameSession LoadOrCreateSession()
        {
            if (resumeSavedMatch && PlayerPrefs.HasKey(SaveKey))
            {
                var loaded = LocalGameSession.LoadFromJson(PlayerPrefs.GetString(SaveKey));
                if (loaded.IsSuccess) return loaded.Value;
                PlayerPrefs.DeleteKey(SaveKey);
            }

            return new LocalGameSession(new MatchSetup(
                newMatchSeed, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players));
        }

        private void ConfigureSelectionInput()
        {
            inputActions = new InputActionMap("BoardSelection");
            selectBoardTarget = inputActions.AddAction("SelectBoardTarget", InputActionType.Button);
            selectBoardTarget.AddBinding("<Mouse>/leftButton");
            selectBoardTarget.AddBinding("<Touchscreen>/primaryTouch/press");
            inputActions.Enable();
        }

        private void Update()
        {
            if (session == null || selectBoardTarget == null || !selectBoardTarget.WasPressedThisFrame()) return;
            if (!TryGetPointerPosition(out var screenPosition) || IsOverHud(screenPosition)) return;
            if (boardCamera == null || board == null || !TryGetBoardPoint(screenPosition, out var point)) return;

            if (humanLegalCommands.OfType<MoveBanditCommand>().Any() && TryFindNearestHex(point, out var hex)) hud!.TrySubmitHexTarget(hex);
            else if (TryFindNearestVertex(point, out var vertex)) hud!.TrySubmitVertexTarget(vertex);
            else if (TryFindNearestEdge(point, out var edge)) hud!.TrySubmitEdgeTarget(edge);
        }

        private void UpdateLegalTargets(IReadOnlyList<GameCommand> commands)
        {
            humanLegalCommands = commands;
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

        private void OnEventsSubmitted(IReadOnlyList<GameEvent> events)
        {
            animationQueue!.EnqueueEvents(events);
            AdvanceBotsToHumanTurn();
        }

        private void AdvanceBotsToHumanTurn()
        {
            if (session == null || botScheduler == null) return;
            for (var step = 0; step < 128; step++)
            {
                var result = botScheduler.ExecuteNextCommand();
                if (result.IsFailure) break;
                if (result.Value.Executed) animationQueue!.EnqueueEvents(result.Value.Events);
                if (result.Value.GameOver || !result.Value.Executed) break;
            }
            boardView!.Render(session.GetPlayerView(humanPlayer));
            hud!.Refresh();
        }

        private bool TryFindNearestVertex(Vector3 point, out BoardVertexId best)
        {
            best = default;
            var nearest = VertexHitRadius * VertexHitRadius;
            var found = false;
            foreach (var command in humanLegalCommands)
            {
                BoardVertexId candidate;
                if (command is PlaceSetupSettlementCommand setup) candidate = setup.Vertex;
                else if (command is BuildSettlementCommand settlement) candidate = settlement.Vertex;
                else if (command is UpgradeSettlementToCityCommand city) candidate = city.Vertex;
                else continue;
                var position = HexCenter(candidate.A) + HexCenter(candidate.B) + HexCenter(candidate.C);
                position /= 3f;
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
            foreach (var candidate in humanLegalCommands.OfType<MoveBanditCommand>().Select(command => command.Target).Distinct())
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
            foreach (var command in humanLegalCommands)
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

        private bool IsOverHud(Vector2 screenPosition)
        {
            var root = hud!.GetComponent<UIDocument>()?.rootVisualElement;
            if (root?.panel == null) return false;
            var panelPosition = RuntimePanelUtils.ScreenToPanel(root.panel, screenPosition);
            var picked = root.panel.Pick(panelPosition);
            for (var current = picked; current != null; current = current.parent)
            {
                if (current is Button || current.ClassListContains("panel") || current.ClassListContains("overlay")) return true;
            }
            return false;
        }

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

        private static void PersistSave(string json)
        {
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            if (hud != null)
            {
                hud.LegalCommandsUpdated -= UpdateLegalTargets;
                hud.EventsSubmitted -= OnEventsSubmitted;
                hud.SaveRequested -= PersistSave;
            }
            inputActions?.Disable();
            inputActions?.Dispose();
        }
    }
}
