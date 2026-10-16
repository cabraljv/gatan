#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Rules;
using UnityEngine;
using UnityEngine.UIElements;
namespace Camitan.Presentation.UI
{
    public sealed partial class GameHudController
    {
        private Func<AxialCoord, Vector2>? _tileScreenPosition;
        private bool _presentationBusy;
        private DiceRolledEvent? _animatedRoll;
        private float _rollElapsed;
        private float _noticeRemaining;
        private string? _lastClockText;
        private readonly List<(Label Label, AxialCoord Hex, int Stack, float Age)> _resourcePopups =
            new List<(Label, AxialCoord, int, float)>();
        public void ConfigureTileProjection(Func<AxialCoord, Vector2> projection) => _tileScreenPosition = projection;
        public void SetPresentationBusy(bool busy)
        {
            if (_presentationBusy == busy) return;
            _presentationBusy = busy;
            Refresh();
        }
        public void SetTurnTiming(float elapsed, float botRemaining)
        {
            if (CurrentModel == null) return;
            var clock = _root?.Q<Label>("turnClock");
            if (clock == null) return;
            clock.EnableInClassList(Hidden, CurrentModel.IsGameOver);
            if (CurrentModel.IsGameOver) return;
            var bot = CurrentModel.LegalCommands.Count == 0;
            var text = Resolve(new HudText(bot ? GameHudTextKeys.BotCountdown : GameHudTextKeys.TurnElapsed,
                bot ? Mathf.CeilToInt(botRemaining).ToString() : TimeSpan.FromSeconds(elapsed).ToString(@"mm\:ss")));
            if (_lastClockText == text) return;
            clock.text = text;
            _lastClockText = text;
        }
        public void PresentEvent(GameEvent gameEvent)
        {
            if (_root == null || CurrentModel == null) return;
            if (gameEvent is DiceRolledEvent roll)
            {
                _lastRoll = roll; _animatedRoll = roll; _rollElapsed = 0f;
                RenderDice();
                _root.Q<VisualElement>("dicePanel")?.AddToClassList("hud-dice--rolling");
            }
            var lines = HudEventLog.Describe(new[] { gameEvent }, Seats(CurrentModel));
            if (lines.Count > 0 && !(gameEvent is DiceRolledEvent))
            {
                var notice = _root.Q<Label>("actionNotice");
                if (notice != null)
                {
                    notice.text = string.Join("\n", lines.Select(line => Resolve(line.Text)));
                    notice.RemoveFromClassList(Hidden); _noticeRemaining = 5f;
                }
            }
            if (gameEvent is ResourceProducedEvent produced && _tileScreenPosition != null && _root.panel != null)
            foreach (var source in produced.Sources)
            {
                var origin = RuntimePanelUtils.ScreenToPanel(_root.panel, _tileScreenPosition(source.Hex)) - _root.worldBound.position;
                var popup = new Label(Resolve(new HudText(GameHudTextKeys.TileGain,
                    Seats(CurrentModel).NameOf(produced.PlayerId), source.Amount, HudEventLog.Resource(produced.Resource))));
                popup.AddToClassList("hud-tile-gain"); popup.AddToClassList(HudSeats.ColorClass(produced.PlayerId));
                popup.pickingMode = PickingMode.Ignore;
                // World projection is dynamic geometry; appearance stays in USS.
                popup.style.left = origin.x - 75f;
                var stack = _resourcePopups.Count(item => item.Hex == source.Hex);
                popup.style.top = origin.y - 25f - stack * 32f;
                _root.Add(popup);
                _resourcePopups.Add((popup, source.Hex, stack, 0f));
            }
        }
        public void CompletePresentedEvent(GameEvent gameEvent)
        {
            if (!(gameEvent is DiceRolledEvent)) return;
            _animatedRoll = null;
            _root?.Q<VisualElement>("dicePanel")?.RemoveFromClassList("hud-dice--rolling");
            _root?.Q<VisualElement>("dicePanel")?.RemoveFromClassList("hud-dice--tumble");
            RenderDice();
            if (CurrentModel != null)
            {
                var lines = HudEventLog.Describe(new[] { gameEvent }, Seats(CurrentModel));
                var notice = _root?.Q<Label>("actionNotice");
                if (notice != null && lines.Count > 0)
                {
                    notice.text = Resolve(lines[0].Text);
                    notice.RemoveFromClassList(Hidden);
                    _noticeRemaining = 5f;
                }
            }
        }
        private void Update()
        {
            if (!_initialized || _animationsPaused || IsPauseMenuVisible) return;
            var delta = Time.unscaledDeltaTime * _animationSpeed;
            if (_animatedRoll != null)
            {
                _rollElapsed += delta; var frame = (int)(_rollElapsed * 22f);
                var one = _root?.Q<Label>("dieOne"); var two = _root?.Q<Label>("dieTwo");
                if (one != null) one.text = (frame % 6 + 1).ToString();
                if (two != null) two.text = ((frame * 5 + 2) % 6 + 1).ToString();
                var total = _root?.Q<Label>("diceTotal"); if (total != null) total.text = "...";
                _root?.Q<VisualElement>("dicePanel")?.EnableInClassList("hud-dice--tumble", frame % 2 == 0);
            }
            _noticeRemaining -= delta;
            if (_noticeRemaining <= 0f) _root?.Q<Label>("actionNotice")?.AddToClassList(Hidden);
            for (var index = _resourcePopups.Count - 1; index >= 0; index--)
            {
                var item = _resourcePopups[index]; var age = item.Age + delta;
                if (age >= 3.5f) { item.Label.RemoveFromHierarchy(); _resourcePopups.RemoveAt(index); continue; }
                if (_tileScreenPosition != null && _root?.panel != null)
                {
                    var origin = RuntimePanelUtils.ScreenToPanel(_root.panel, _tileScreenPosition(item.Hex)) - _root.worldBound.position;
                    item.Label.style.left = origin.x - 75f;
                    item.Label.style.top = origin.y - 25f - item.Stack * 32f;
                }
                item.Label.style.translate = new Translate(0f, -age * 18f);
                item.Label.style.opacity = Mathf.Clamp01((3.5f - age) / 0.8f);
                _resourcePopups[index] = (item.Label, item.Hex, item.Stack, age);
            }
        }
    }
}
