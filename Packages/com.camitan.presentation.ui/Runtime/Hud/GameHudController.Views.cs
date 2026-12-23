#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Static regions of the HUD: seats, prompt, hand, paw, controls, dice, and log.</summary>
    public sealed partial class GameHudController
    {
        private const string Hidden = "cm-hidden";
        private const string Selected = "hud-control--selected";

        private readonly List<HudSeatView> _seatViews = new List<HudSeatView>();
        private readonly Dictionary<ResourceType, (VisualElement Card, Label Count)> _handCards =
            new Dictionary<ResourceType, (VisualElement, Label)>();
        private readonly Dictionary<ResourceType, int> _shownResources = new Dictionary<ResourceType, int>();
        private IVisualElementScheduledItem? _messageHide;
        private readonly HashSet<string> _availableBuilds = new HashSet<string>();

        private void BindVisualTree(VisualElement root)
        {
            _root = root;
            if (_boundRoot == root) return;
            _boundRoot = root;
            _logChanged = true;
            DisableGroupTransform(root.Q<ScrollView>("logList"));
            BuildHand();
            Click("cancelBuildButton", CancelBuildMode);
            Click("animationPauseButton", RequestAnimationPauseToggle);
            // One button is visible at a time: it shows the current speed and switches to the other one.
            Click("animationSpeedOneButton", () => RequestAnimationSpeed(2));
            Click("animationSpeedTwoButton", () => RequestAnimationSpeed(1));
            Click("animationSkipButton", RequestAnimationSkip);
            Click("cameraButton", RequestNextActionCamera);
            Click("skipShotButton", () => ActionSkipRequested?.Invoke());
            Click("menuButton", () => ShowPauseMenu(true));
            Click("fullscreenButton", () => FullscreenRequested?.Invoke());
            root.Q<Button>("fullscreenButton")?.EnableInClassList(Hidden, !FullscreenControl.IsAvailable);
            Click("zoomInButton", () => ZoomRequested?.Invoke(1));
            Click("zoomOutButton", () => ZoomRequested?.Invoke(-1));
            Click("logToggle", () =>
            {
                _logCollapsed = !_logCollapsed;
                RenderLog();
            });
            Click("buildRoadButton", () => EnterBuildMode(HudBuildMode.Road));
            Click("buildVillageButton", () => EnterBuildMode(HudBuildMode.Village));
            Click("buildTownButton", () => EnterBuildMode(HudBuildMode.Town));
            Click("buyCardButton", () => SubmitFirst<BuyDevelopmentCardCommand>());
            Click("cardPileButton", () => OpenUserModal(HudModalKind.Cards));
            Click("tradeButton", () => OpenUserModal(HudModalKind.Trade));
            Click("rollButton", () => SubmitFirst<RollDiceCommand>());
            Click("endTurnButton", () => SubmitFirst<EndTurnCommand>());
            Click("resumeButton", () => ShowPauseMenu(false));
            Click("saveButton", RequestSave);
            Click("optionsButton", () => OptionsRequested?.Invoke());
            Click("mainMenuButton", () => MainMenuRequested?.Invoke());
            Click("quitButton", () => QuitRequested?.Invoke());
        }

        private void Click(string name, Action action)
        {
            var button = _root?.Q<Button>(name);
            if (button != null) button.clicked += action;
        }

        private void SubmitFirst<TCommand>() where TCommand : GameCommand
        {
            var command = _session?.GetLegalCommands(_player).OfType<TCommand>().FirstOrDefault();
            if (command != null) Submit(command);
        }

        private void RenderStaticText()
        {
            Bind(_root?.Q<Button>("cancelBuildButton"), CommonTextKeys.Cancel);
            Bind(_root?.Q<Button>("animationSpeedOneButton"), MenuTextKeys.OptionsSpeedOne);
            Bind(_root?.Q<Button>("animationSpeedTwoButton"), MenuTextKeys.OptionsSpeedTwo);
            Bind(_root?.Q<Label>("skipShotLabel"), GameHudTextKeys.ActionSkipShot);
            Bind(_root?.Q<Label>("logTitle"), GameHudTextKeys.LogTitle);
            Bind(_root?.Q<Label>("logEmpty"), GameHudTextKeys.LogEmpty);
            Bind(_root?.Q<Label>("buildRoadLabel"), CommonTextKeys.PieceRoad);
            Bind(_root?.Q<Label>("buildVillageLabel"), CommonTextKeys.PieceVillage);
            Bind(_root?.Q<Label>("buildTownLabel"), CommonTextKeys.PieceTown);
            Bind(_root?.Q<Label>("buyCardLabel"), GameHudTextKeys.ActionBuyCard);
            Bind(_root?.Q<Label>("cardPileLabel"), GameHudTextKeys.ActionCards);
            Bind(_root?.Q<Label>("tradeLabel"), GameHudTextKeys.ActionTrade);
            Bind(_root?.Q<Label>("endTurnLabel"), GameHudTextKeys.ActionEndTurn);
            Bind(_root?.Q<Label>("pauseTitle"), _online ? GameHudTextKeys.PauseTitleOnline : GameHudTextKeys.PauseTitle);
            Bind(_root?.Q<Button>("resumeButton"), GameHudTextKeys.PauseResume);
            Bind(_root?.Q<Button>("saveButton"), GameHudTextKeys.PauseSave);
            Bind(_root?.Q<Button>("optionsButton"), GameHudTextKeys.PauseOptions);
            Bind(_root?.Q<Button>("mainMenuButton"), _online ? GameHudTextKeys.LeaveMatch : GameHudTextKeys.MainMenu);
            // The server keeps an online match and its clock; there is nothing to save or to hold.
            _root?.Q<Button>("saveButton")?.EnableInClassList(Hidden, _online);
            _root?.Q<Button>("animationPauseButton")?.EnableInClassList(Hidden, _online);
            _root?.Q<Button>("quitButton")?.EnableInClassList(Hidden, !PlatformFeatures.CanQuit);
            Bind(_root?.Q<Label>("connectionNotice"), GameHudTextKeys.OnlineReconnecting);
            Bind(_root?.Q<Button>("quitButton"), GameHudTextKeys.PauseQuit);
            Tooltip("buildRoadButton", GameHudTextKeys.TooltipBuildRoad);
            Tooltip("buildVillageButton", GameHudTextKeys.TooltipBuildVillage);
            Tooltip("buildTownButton", GameHudTextKeys.TooltipUpgradeTown);
            Tooltip("buyCardButton", GameHudTextKeys.TooltipBuyCard);
            Tooltip("cardPileButton", GameHudTextKeys.DevelopmentCardsTitle);
            Tooltip("logToggle", GameHudTextKeys.LogTitle);
            Tooltip("cameraButton", GameHudTextKeys.TooltipCamera);
            Tooltip("fullscreenButton", GameHudTextKeys.TooltipFullscreen);
            Tooltip("zoomInButton", GameHudTextKeys.TooltipZoomIn);
            Tooltip("zoomOutButton", GameHudTextKeys.TooltipZoomOut);
            Tooltip("menuButton", GameHudTextKeys.ActionMenu);
            Tooltip("animationSpeedOneButton", GameHudTextKeys.TooltipSpeedOne);
            Tooltip("animationSpeedTwoButton", GameHudTextKeys.TooltipSpeedTwo);
            Tooltip("animationSkipButton", GameHudTextKeys.TooltipSkip);
        }

        private void Tooltip(string name, string key)
        {
            var element = _root?.Q<VisualElement>(name);
            if (element != null) element.tooltip = Localize(key);
        }

        private void RenderPrompt(GameHudModel model, HudSeats seats)
        {
            // Online, the own decision is on its way to the server: keep the last instruction instead of "waiting for you".
            var sending = model.LegalCommands.Count == 0 && model.CurrentPlayer == model.Viewer && !model.IsGameOver;
            if (!sending) Bind(_root?.Q<Label>("promptLabel"), HudPrompt.For(model, _mode, seats, _victimHex.HasValue));
            _root?.Q<Button>("cancelBuildButton")?.EnableInClassList(Hidden, _mode == HudBuildMode.None);
        }

        private void ShowMessage(string key) => ShowMessage(new HudText(key));

        private void ShowMessage(HudText text)
        {
            var label = _root?.Q<Label>("messageLabel");
            if (label == null) return;
            label.text = Resolve(text);
            label.RemoveFromClassList(Hidden);
            HudMotion.Pop(label);
            // A newer message restarts the wait instead of being cut short by the previous one.
            _messageHide?.Pause();
            _messageHide = label.schedule.Execute(() => label.AddToClassList(Hidden));
            _messageHide.ExecuteLater(2600);
        }

        // ---- seats ----

        private void EnsureSeatViews(GameHudModel model)
        {
            var panel = _root?.Q<VisualElement>("playersPanel");
            if (panel == null) return;
            if (panel.childCount == model.Players.Count && _seatViews.Select(view => view.Player).SequenceEqual(model.Players.Select(player => player.Id))) return;
            panel.Clear();
            _seatViews.Clear();
            var row = 0;
            foreach (var player in model.Players)
            {
                var human = player.Id == model.Viewer;
                var view = new HudSeatView(player.Id, human, human ? 0 : row++);
                _seatViews.Add(view);
                panel.Add(view.Root);
            }
        }

        private HudSeatView? SeatView(PlayerId player) => _seatViews.FirstOrDefault(view => view.Player == player);

        private void RenderPlayers(GameHudModel model, HudSeats seats)
        {
            EnsureSeatViews(model);
            var active = model.IsGameOver ? (PlayerId?)null : model.CurrentPlayer;
            foreach (var player in model.Players)
            {
                var view = SeatView(player.Id);
                if (view == null) continue;
                Bind(view.Name, seats.NameOf(player.Id));
                Bind(view.PointsUnit, CommonTextKeys.VictoryPointsUnit);
                view.SetPoints(player.Id == model.Viewer ? Math.Max(model.VictoryPoints, player.PublicVictoryPoints) : player.PublicVictoryPoints);
                view.Cards.Set(player.HandSize);
                view.Development.Set(player.DevelopmentCardCount);
                view.Guards.Set(player.PlayedKnightCount, model.LargestGuardHolder == player.Id);
                view.Road.Set(player.LongestRoadLength, model.LongestRoadHolder == player.Id);
                view.Cards.Root.tooltip = Localize(GameHudTextKeys.TooltipHandSize);
                view.Development.Root.tooltip = Localize(GameHudTextKeys.TooltipDevelopmentCards);
                view.Guards.Root.tooltip = Localize(GameHudTextKeys.TooltipGuardsPlayed);
                view.Road.Root.tooltip = Localize(GameHudTextKeys.TooltipRoadLength);
                view.SetActive(active == player.Id);
                view.Root.EnableInClassList("hud-seat--away", _awaySeats.Contains(player.Id));
            }
        }

        // ---- hand ----

        private void BuildHand()
        {
            var fan = _root?.Q<VisualElement>("resourceCards");
            if (fan == null) return;
            fan.Clear();
            _handCards.Clear();
            for (var index = 0; index < HudResources.All.Length; index++)
            {
                var resource = HudResources.All[index];
                var card = Element("hud-card");
                card.AddToClassList("hud-card--" + index);
                var face = Element("hud-card__face");
                face.AddToClassList(ResourceClass(resource));
                face.Add(IconElement(CommonTextKeys.IconClass(resource), "hud-card__icon"));
                var count = new Label();
                count.AddToClassList("cm-display");
                count.AddToClassList("hud-card__count");
                face.Add(count);
                card.Add(face);
                fan.Add(card);
                _handCards[resource] = (card, count);
            }
        }

        private void RenderHand(GameHudModel model)
        {
            foreach (var resource in HudResources.All)
            {
                if (!_handCards.TryGetValue(resource, out var view)) continue;
                // Produced cards count only once their icon has landed on the hand.
                var pending = _pendingGains.TryGetValue(resource, out var flying) ? flying : 0;
                var count = Math.Max(0, model.ResourceCount(resource) - pending);
                view.Card.tooltip = Localize(CommonTextKeys.ForResource(resource));
                view.Card.EnableInClassList("hud-card--empty", count == 0);
                view.Count.text = count.ToString();
                if (_shownResources.TryGetValue(resource, out var before) && before != count)
                    HudMotion.Punch(view.Count, count > before ? 0.7f : -0.3f, 380);
                _shownResources[resource] = count;
            }

            var pile = _root?.Q<Button>("cardPileButton");
            if (pile == null) return;
            var held = model.DevelopmentCards.Sum(card => card.Count);
            pile.EnableInClassList(Hidden, held == 0);
            var label = _root!.Q<Label>("cardPileCount");
            if (label == null || label.text == held.ToString()) return;
            label.text = held.ToString();
            if (held > 0) HudMotion.Punch(pile);
        }

        private void PlayCard(DevelopmentCardType type)
        {
            _userModal = HudModalKind.None;
            switch (type)
            {
                case DevelopmentCardType.Knight: SubmitFirst<PlayKnightCommand>(); break;
                case DevelopmentCardType.RoadBuilding: SubmitFirst<PlayRoadBuildingCommand>(); break;
                case DevelopmentCardType.YearOfPlenty: OpenUserModal(HudModalKind.BountifulYear); break;
                case DevelopmentCardType.Monopoly: OpenUserModal(HudModalKind.Monopoly); break;
            }
        }

        public static string CardIconClass(DevelopmentCardType type)
        {
            switch (type)
            {
                case DevelopmentCardType.Knight: return "icon--card-guard";
                case DevelopmentCardType.RoadBuilding: return "icon--card-road-crew";
                case DevelopmentCardType.YearOfPlenty: return "icon--card-bountiful-year";
                case DevelopmentCardType.Monopoly: return "icon--card-monopoly";
                default: return "icon--card-landmark";
            }
        }

        // ---- the paw ----

        private void RenderActions(GameHudModel model)
        {
            var active = !model.IsGameOver && !_presentationBusy;
            RenderBuild(model.BuildOption(HudBuildKind.Road), "buildRoad", HudBuildMode.Road, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.Village), "buildVillage", HudBuildMode.Village, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.Town), "buildTown", HudBuildMode.Town, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.DevelopmentCard), "buyCard", HudBuildMode.None, active, model);
            _root?.Q<Button>("tradeButton")?.SetEnabled(active && model.CanTrade);

            // The pad has one job at a time: roll first, then end the turn.
            var mine = model.CurrentPlayer == model.Viewer && !model.IsGameOver;
            var ending = mine && model.Phase == GamePhase.Main;
            var roll = _root?.Q<Button>("rollButton");
            var end = _root?.Q<Button>("endTurnButton");
            roll?.SetEnabled(active && model.CanRoll);
            end?.SetEnabled(active && model.CanEndTurn);
            Bind(_root?.Q<Label>("rollLabel"), mine && model.Phase == GamePhase.AwaitingRoll ? GameHudTextKeys.ActionRoll
                : model.HighlightsFor(_mode).Count > 0 ? GameHudTextKeys.ActionChoose : GameHudTextKeys.ActionWait);
            if (roll == null || end == null || end.ClassListContains(Hidden) == !ending) return;
            roll.EnableInClassList(Hidden, ending);
            end.EnableInClassList(Hidden, !ending);
            HudMotion.Pop(ending ? end : roll);
        }

        private void RenderBuild(HudBuildOption option, string prefix, HudBuildMode mode, bool active, GameHudModel model)
        {
            var button = _root?.Q<Button>(prefix + "Button");
            if (button != null)
            {
                var available = option.IsLegal && model.Phase == GamePhase.Main;
                button.SetEnabled(active && available);
                button.EnableInClassList(Selected, mode != HudBuildMode.None && _mode == mode);
                if (!available) _availableBuilds.Remove(prefix);
                else if (active && _availableBuilds.Add(prefix)) HudMotion.Punch(button, 0.18f);
            }
            var cost = _root?.Q<VisualElement>(prefix + "Cost");
            if (cost == null) return;
            cost.Clear();
            foreach (var pair in option.Cost)
            {
                var item = Element("hud-cost__item");
                item.EnableInClassList("hud-cost__item--missing", model.ResourceCount(pair.Key) < pair.Value);
                item.Add(IconElement(CommonTextKeys.IconClass(pair.Key), "hud-cost__icon"));
                if (pair.Value > 1)
                {
                    var amount = new Label(pair.Value.ToString());
                    amount.AddToClassList("hud-cost__amount");
                    item.Add(amount);
                }
                cost.Add(item);
            }
        }

        private void RenderControls()
        {
            var glyph = _root?.Q<VisualElement>("pauseGlyph");
            if (glyph != null)
            {
                glyph.EnableInClassList("glyph--pause", !_animationsPaused);
                glyph.EnableInClassList("glyph--resume", _animationsPaused);
                glyph.parent.EnableInClassList("hud-control--on", _animationsPaused);
                glyph.parent.tooltip = Localize(_animationsPaused ? GameHudTextKeys.TooltipAnimationResume : GameHudTextKeys.TooltipAnimationPause);
            }
            var camera = _root?.Q<VisualElement>("cameraGlyph");
            if (camera != null)
            {
                camera.EnableInClassList("glyph--camera", _actionCamera == ActionCameraMode.Everyone);
                camera.EnableInClassList("glyph--camera-own", _actionCamera == ActionCameraMode.OwnActions);
                camera.EnableInClassList("glyph--camera-off", _actionCamera == ActionCameraMode.Off);
                camera.parent.EnableInClassList("hud-control--on", _actionCamera != ActionCameraMode.Everyone);
            }
            _root?.Q<Button>("animationSpeedOneButton")?.EnableInClassList(Selected, _animationSpeed == 1);
            _root?.Q<Button>("animationSpeedTwoButton")?.EnableInClassList(Selected, _animationSpeed == 2);
        }

        // ---- dice and log ----

        /// <summary>The result sticker; it stays away while the dice still tumble in the tray.</summary>
        private void RenderDice()
        {
            var panel = _root?.Q<VisualElement>("dicePanel");
            if (panel == null) return;
            var hidden = _lastRoll == null || _rollHeld || _animatedRoll != null;
            var appeared = !hidden && panel.ClassListContains(Hidden);
            panel.EnableInClassList(Hidden, hidden);
            if (hidden) return;
            var one = _root!.Q<Label>("dieOne");
            var two = _root.Q<Label>("dieTwo");
            var total = _root.Q<Label>("diceTotal");
            if (one != null) one.text = _lastRoll!.FirstDie.ToString();
            if (two != null) two.text = _lastRoll!.SecondDie.ToString();
            if (total != null) total.text = _lastRoll!.Total.ToString();
            var swatch = _root.Q<VisualElement>("diceSwatch");
            if (swatch != null)
            {
                for (var index = 0; index < 4; index++) swatch.RemoveFromClassList("player-" + index);
                swatch.AddToClassList(HudSeats.ColorClass(_lastRoll!.PlayerId));
            }
            if (appeared) HudMotion.Pop(panel);
        }

        /// <summary>
        /// ScrollView moves its content as one GPU group. Rows added while the list is on screen, or shown together with a
        /// scaling parent, then keep a stale transform and are never drawn. The hint can only change outside a panel.
        /// </summary>
        private static void DisableGroupTransform(ScrollView? list)
        {
            var parent = list?.parent;
            if (list == null || parent == null) return;
            var index = parent.IndexOf(list);
            list.RemoveFromHierarchy();
            list.contentContainer.usageHints = UsageHints.None;
            parent.Insert(index, list);
        }

        private void RenderLog()
        {
            var panel = _root?.Q<VisualElement>("logPanel");
            var list = _root?.Q<ScrollView>("logList");
            if (panel == null || list == null) return;
            if (!_logCollapsed && panel.ClassListContains(Hidden)) HudMotion.Pop(panel);
            panel.EnableInClassList(Hidden, _logCollapsed);
            _root!.Q<Button>("logToggle")?.EnableInClassList("hud-control--on", !_logCollapsed);
            _root.Q<Label>("logEmpty")?.EnableInClassList(Hidden, _log.Count > 0);
            // Refreshes are frequent; rebuilding only on new lines keeps the place of a player who scrolled back.
            if (!_logChanged) return;
            _logChanged = false;
            list.Clear();
            // Newest first, so the latest move is on top without scrolling.
            foreach (var entry in Enumerable.Reverse(_log))
            {
                var row = Element("hud-log__entry");
                if (entry.Player.HasValue) row.Add(Dot(entry.Player.Value));
                var text = new Label(Resolve(entry.Text));
                text.AddToClassList("hud-log__text");
                row.Add(text);
                list.Add(row);
            }
        }

        // ---- element helpers ----

        private static VisualElement Element(string className)
        {
            var element = new VisualElement();
            element.AddToClassList(className);
            return element;
        }

        private static VisualElement IconElement(string iconClass, string sizeClass)
        {
            var icon = Element("cm-icon");
            icon.AddToClassList(sizeClass);
            icon.AddToClassList(iconClass);
            icon.pickingMode = PickingMode.Ignore;
            return icon;
        }

        private static VisualElement Glyph(string glyphClass)
        {
            var glyph = Element("cm-glyph");
            glyph.AddToClassList(glyphClass);
            glyph.pickingMode = PickingMode.Ignore;
            return glyph;
        }

        private static VisualElement Cat(PlayerId player, string? sizeClass = null)
        {
            var cat = Element("cm-cat");
            cat.AddToClassList("cat--" + (((player.Value % 4) + 4) % 4));
            if (sizeClass != null) cat.AddToClassList(sizeClass);
            cat.pickingMode = PickingMode.Ignore;
            return cat;
        }

        private static VisualElement Dot(PlayerId player)
        {
            var dot = Element("cm-dot");
            dot.AddToClassList(HudSeats.ColorClass(player));
            return dot;
        }

        private static string ResourceClass(ResourceType resource) => "res--" + resource.ToString().ToLowerInvariant();
    }
}
