#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Event-driven feedback: turn clocks, speech bubbles, gain labels, and resources flying to their owner.</summary>
    public sealed partial class GameHudController
    {
        private const float NoticeSeconds = 2.8f;
        private const float GainLabelSeconds = 1.8f;
        private const float FlightSeconds = 0.75f;
        private const float FlightDelay = 0.12f;

        private Func<AxialCoord, Vector2>? _tileScreenPosition;
        private bool _presentationBusy;
        private bool _cinematic;
        private DiceRolledEvent? _animatedRoll;
        private float _noticeRemaining;
        private readonly List<(Label Label, AxialCoord Hex, int Stack, float Age)> _resourcePopups =
            new List<(Label, AxialCoord, int, float)>();
        private readonly List<Flight> _flights = new List<Flight>();
        /// <summary>The human's produced cards that are still flying, by resource.</summary>
        private readonly Dictionary<ResourceType, int> _pendingGains = new Dictionary<ResourceType, int>();

        public void ConfigureTileProjection(Func<AxialCoord, Vector2> projection) => _tileScreenPosition = projection;

        public void SetPresentationBusy(bool busy)
        {
            if (_presentationBusy == busy) return;
            _presentationBusy = busy;
            // Nothing left to present: every gain has either taken off or been skipped.
            if (!busy && _flights.Count == 0) _pendingGains.Clear();
            Refresh();
        }

        public void SetTurnTiming(float elapsed, float botRemaining)
        {
            var remaining = CatTimerElement.FullSeconds - elapsed;
            foreach (var view in _seatViews) view.Timer.Value = remaining;
        }

        /// <summary>Clears the hand, paw, and prompt out of the way while the camera shows an action; seats and playback controls stay.</summary>
        public void SetCinematic(bool cinematic)
        {
            if (_cinematic == cinematic) return;
            _cinematic = cinematic;
            _root?.Q<VisualElement>("hudRoot")?.EnableInClassList("hud-root--cinematic", cinematic);
        }

        public void PresentEvent(GameEvent gameEvent)
        {
            if (_root == null || CurrentModel == null) return;
            if (gameEvent is DiceRolledEvent roll)
            {
                _lastRoll = roll;
                _animatedRoll = roll;
                RenderDice();
                return;
            }
            if (gameEvent is ResourceProducedEvent produced) PresentProduction(produced);
            // The next cat shaking its head already announces the turn, and flying icons announce production.
            else if (!(gameEvent is TurnEndedEvent)) Announce(gameEvent);
        }

        public void CompletePresentedEvent(GameEvent gameEvent)
        {
            if (!(gameEvent is DiceRolledEvent)) return;
            _animatedRoll = null;
            if (_rollHeld)
            {
                _rollHeld = false;
                Refresh();
            }
            RenderDice();
            Announce(gameEvent);
        }

        /// <summary>Rivals speak for themselves; the human's own actions show as a notice at the top.</summary>
        private void Announce(GameEvent gameEvent)
        {
            if (_root == null || CurrentModel == null) return;
            var lines = HudEventLog.Describe(new[] { gameEvent }, Seats(CurrentModel));
            if (lines.Count == 0) return;
            HideNotices();
            var speaker = lines[0].Player.HasValue && lines[0].Player != _player ? SeatView(lines[0].Player!.Value) : null;
            var label = speaker?.Say ?? _root.Q<Label>("actionNotice");
            if (label == null) return;
            label.text = string.Join("\n", lines.Select(line => Resolve(line.Text)));
            label.RemoveFromClassList(Hidden);
            HudMotion.Pop(label);
            _noticeRemaining = NoticeSeconds;
        }

        private void HideNotices()
        {
            _root?.Q<Label>("actionNotice")?.AddToClassList(Hidden);
            foreach (var view in _seatViews) view.Say.AddToClassList(Hidden);
        }

        private bool CanProject => _tileScreenPosition != null && _root?.panel != null;

        private Vector2 TilePoint(AxialCoord hex) =>
            RuntimePanelUtils.ScreenToPanel(_root!.panel, _tileScreenPosition!(hex)) - _root!.worldBound.position;

        /// <summary>Remembers produced cards of the human until they land, so the hand does not count them early.</summary>
        private void HoldGains(IReadOnlyList<GameEvent> events)
        {
            if (!CanProject) return;
            foreach (var produced in events.OfType<ResourceProducedEvent>().Where(produced => produced.PlayerId == _player))
                _pendingGains[produced.Resource] = (_pendingGains.TryGetValue(produced.Resource, out var amount) ? amount : 0)
                    + produced.Sources.Sum(source => source.Amount);
        }

        private void PresentProduction(ResourceProducedEvent produced)
        {
            if (!CanProject) return;
            foreach (var source in produced.Sources)
            {
                var popup = new Label("+" + source.Amount) { pickingMode = PickingMode.Ignore };
                popup.AddToClassList("cm-display");
                popup.AddToClassList("hud-tile-gain");
                popup.AddToClassList(HudSeats.ColorClass(produced.PlayerId));
                var stack = _resourcePopups.Count(item => item.Hex == source.Hex);
                InsertBelowModals(popup);
                HudMotion.Pop(popup);
                _resourcePopups.Add((popup, source.Hex, stack, 0f));
                PlaceGainLabel(popup, source.Hex, stack, 0f);

                for (var index = 0; index < source.Amount; index++)
                {
                    var icon = IconElement(CommonTextKeys.IconClass(produced.Resource), "hud-flight");
                    InsertBelowModals(icon);
                    var flight = new Flight(icon, source.Hex, produced.PlayerId, produced.Resource, 0.25f + index * FlightDelay);
                    _flights.Add(flight);
                    PlaceFlight(flight);
                }
            }
        }

        private void InsertBelowModals(VisualElement element)
        {
            var modalLayer = _root!.Q<VisualElement>("modalLayer");
            modalLayer.parent.Insert(modalLayer.parent.IndexOf(modalLayer), element);
        }

        private void PlaceGainLabel(VisualElement label, AxialCoord hex, int stack, float age)
        {
            var origin = TilePoint(hex);
            label.style.left = origin.x + stack * 76f;
            label.style.top = origin.y - 34f - age * 22f;
            label.style.opacity = Mathf.Clamp01((GainLabelSeconds - age) / 0.4f);
        }

        private void PlaceFlight(Flight flight)
        {
            var target = FlightTarget(flight);
            var from = TilePoint(flight.Hex);
            var to = target == null ? from : target.worldBound.center - _root!.worldBound.position;
            var time = Mathf.Clamp01((flight.Age - flight.Delay) / FlightSeconds);
            var eased = time * time * (3f - 2f * time);
            var lift = Mathf.Sin(time * Mathf.PI) * 120f;
            var point = Vector2.Lerp(from, to, eased);
            flight.Icon.style.left = point.x;
            flight.Icon.style.top = point.y - lift;
            var scale = 0.55f + 0.65f * Mathf.Sin(Mathf.Min(1f, time * 1.15f) * Mathf.PI * 0.62f);
            flight.Icon.style.scale = new Scale(new Vector2(scale, scale));
            flight.Icon.style.rotate = new Rotate(Angle.Degrees((1f - eased) * -160f));
        }

        private VisualElement? FlightTarget(Flight flight) => flight.Player == _player
            ? _handCards.TryGetValue(flight.Resource, out var card) ? card.Card : null
            : SeatView(flight.Player)?.Head;

        private void Land(Flight flight)
        {
            flight.Icon.RemoveFromHierarchy();
            ResourceLanded?.Invoke(flight.Player);
            if (flight.Player == _player)
            {
                if (_pendingGains.TryGetValue(flight.Resource, out var pending) && pending > 0) _pendingGains[flight.Resource] = pending - 1;
                if (CurrentModel != null) RenderHand(CurrentModel);
            }
            else if (SeatView(flight.Player) is { } seat) HudMotion.Punch(seat.Head, 0.12f, 240);
        }

        private void ClearPresentation()
        {
            foreach (var popup in _resourcePopups) popup.Label.RemoveFromHierarchy();
            foreach (var flight in _flights) flight.Icon.RemoveFromHierarchy();
            _resourcePopups.Clear();
            _flights.Clear();
            _pendingGains.Clear();
            _shownResources.Clear();
            _availableBuilds.Clear();
            _noticeRemaining = 0f;
            HideNotices();
        }

        private void Update()
        {
            if (!_initialized || _animationsPaused || IsPauseMenuVisible) return;
            var delta = Time.unscaledDeltaTime * _animationSpeed;
            if (_noticeRemaining > 0f)
            {
                _noticeRemaining -= delta;
                if (_noticeRemaining <= 0f) HideNotices();
            }
            if (!CanProject) return;
            for (var index = _resourcePopups.Count - 1; index >= 0; index--)
            {
                var item = _resourcePopups[index];
                var age = item.Age + delta;
                if (age >= GainLabelSeconds)
                {
                    item.Label.RemoveFromHierarchy();
                    _resourcePopups.RemoveAt(index);
                    continue;
                }
                PlaceGainLabel(item.Label, item.Hex, item.Stack, age);
                _resourcePopups[index] = (item.Label, item.Hex, item.Stack, age);
            }
            for (var index = _flights.Count - 1; index >= 0; index--)
            {
                var flight = _flights[index];
                flight.Age += delta;
                if (flight.Age < flight.Delay + FlightSeconds)
                {
                    PlaceFlight(flight);
                    continue;
                }
                _flights.RemoveAt(index);
                Land(flight);
            }
        }

        private sealed class Flight
        {
            public Flight(VisualElement icon, AxialCoord hex, PlayerId player, ResourceType resource, float delay)
            {
                Icon = icon;
                Hex = hex;
                Player = player;
                Resource = resource;
                Delay = delay;
            }

            public VisualElement Icon { get; }
            public AxialCoord Hex { get; }
            public PlayerId Player { get; }
            public ResourceType Resource { get; }
            public float Delay { get; }
            public float Age { get; set; }
        }
    }
}
