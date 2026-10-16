#nullable enable
using System;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Static regions of the HUD: players, prompt, hand, actions, controls, dice, and log.</summary>
    public sealed partial class GameHudController
    {
        private const string Hidden = "cm-hidden";
        private const string Selected = "hud-control--selected";

        private void BindVisualTree(VisualElement root)
        {
            _root = root;
            if (_boundRoot == root) return;
            _boundRoot = root;
            Click("cancelBuildButton", CancelBuildMode);
            Click("animationPauseButton", RequestAnimationPauseToggle);
            Click("animationSpeedOneButton", () => RequestAnimationSpeed(1));
            Click("animationSpeedTwoButton", () => RequestAnimationSpeed(2));
            Click("animationSkipButton", RequestAnimationSkip);
            Click("menuButton", () => ShowPauseMenu(true));
            Click("logToggle", () =>
            {
                _logCollapsed = !_logCollapsed;
                RenderLog();
            });
            Click("buildRoadButton", () => EnterBuildMode(HudBuildMode.Road));
            Click("buildVillageButton", () => EnterBuildMode(HudBuildMode.Village));
            Click("buildTownButton", () => EnterBuildMode(HudBuildMode.Town));
            Click("buyCardButton", () => SubmitFirst<BuyDevelopmentCardCommand>());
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
            Bind(_root?.Q<Button>("menuButton"), GameHudTextKeys.ActionMenu);
            Bind(_root?.Q<Label>("diceTitle"), GameHudTextKeys.DiceTitle);
            Bind(_root?.Q<Label>("logTitle"), GameHudTextKeys.LogTitle);
            Bind(_root?.Q<Label>("handTitle"), GameHudTextKeys.HandTitle);
            Bind(_root?.Q<Label>("developmentTitle"), GameHudTextKeys.DevelopmentCardsTitle);
            Bind(_root?.Q<Label>("buildRoadLabel"), CommonTextKeys.PieceRoad);
            Bind(_root?.Q<Label>("buildVillageLabel"), CommonTextKeys.PieceVillage);
            Bind(_root?.Q<Label>("buildTownLabel"), CommonTextKeys.PieceTown);
            Bind(_root?.Q<Label>("buyCardLabel"), GameHudTextKeys.ActionBuyCard);
            Bind(_root?.Q<Label>("tradeLabel"), GameHudTextKeys.ActionTrade);
            Bind(_root?.Q<Label>("rollLabel"), GameHudTextKeys.ActionRoll);
            Bind(_root?.Q<Label>("endTurnLabel"), GameHudTextKeys.ActionEndTurn);
            Bind(_root?.Q<Label>("pauseTitle"), GameHudTextKeys.PauseTitle);
            Bind(_root?.Q<Label>("resumeLabel"), GameHudTextKeys.PauseResume);
            Bind(_root?.Q<Label>("saveLabel"), GameHudTextKeys.PauseSave);
            Bind(_root?.Q<Button>("optionsButton"), GameHudTextKeys.PauseOptions);
            Bind(_root?.Q<Button>("mainMenuButton"), GameHudTextKeys.MainMenu);
            Bind(_root?.Q<Button>("quitButton"), GameHudTextKeys.PauseQuit);
            Tooltip("buildRoadButton", GameHudTextKeys.TooltipBuildRoad);
            Tooltip("buildVillageButton", GameHudTextKeys.TooltipBuildVillage);
            Tooltip("buildTownButton", GameHudTextKeys.TooltipUpgradeTown);
            Tooltip("buyCardButton", GameHudTextKeys.TooltipBuyCard);
            Tooltip("tradeButton", GameHudTextKeys.ActionTrade);
            Tooltip("rollButton", GameHudTextKeys.ActionRoll);
            Tooltip("endTurnButton", GameHudTextKeys.ActionEndTurn);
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
            Bind(_root?.Q<Label>("promptLabel"), HudPrompt.For(model, _mode, seats, _victimHex.HasValue));
            _root?.Q<Button>("cancelBuildButton")?.EnableInClassList(Hidden, _mode == HudBuildMode.None);
        }

        private void ShowMessage(string key)
        {
            var label = _root?.Q<Label>("messageLabel");
            if (label == null) return;
            label.text = Localize(key);
            label.RemoveFromClassList(Hidden);
            label.schedule.Execute(() => label.AddToClassList(Hidden)).StartingIn(2600);
        }

        // ---- players ----

        private void RenderPlayers(GameHudModel model, HudSeats seats)
        {
            var panel = _root?.Q<VisualElement>("playersPanel");
            if (panel == null) return;
            panel.Clear();
            var active = model.IsGameOver ? (PlayerId?)null : model.CurrentPlayer;
            foreach (var player in model.Players)
            {
                var card = new VisualElement();
                card.AddToClassList("cm-panel");
                card.AddToClassList("hud-player");
                card.AddToClassList(HudSeats.BorderClass(player.Id));
                card.EnableInClassList("hud-player--active", active == player.Id);

                var header = Row("hud-player__header");
                if (active == player.Id) header.Add(Element("hud-player__turn"));
                header.Add(Swatch(player.Id));
                var name = new Label();
                name.AddToClassList("hud-player__name");
                Bind(name, seats.NameOf(player.Id));
                header.Add(name);
                if (seats.StyleOf(player.Id) is { } style)
                {
                    var styleLabel = new Label();
                    styleLabel.AddToClassList("hud-player__style");
                    Bind(styleLabel, MenuTextKeys.ForRival(style));
                    header.Add(styleLabel);
                }
                var points = new Label();
                points.AddToClassList("hud-player__vp");
                var shown = player.Id == model.Viewer ? Math.Max(model.VictoryPoints, player.PublicVictoryPoints) : player.PublicVictoryPoints;
                Bind(points, CommonTextKeys.VictoryPointsShort, shown);
                header.Add(points);
                card.Add(header);

                var stats = Row("hud-player__stats");
                stats.Add(Stat(Element("hud-card-back"), player.HandSize, GameHudTextKeys.TooltipHandSize));
                stats.Add(Stat(IconElement("icon--buy-card", "hud-chip__icon"), player.DevelopmentCardCount, GameHudTextKeys.TooltipDevelopmentCards));
                stats.Add(Stat(IconElement("icon--card-guard", "hud-chip__icon"), player.PlayedKnightCount, GameHudTextKeys.TooltipGuardsPlayed));
                stats.Add(Stat(IconElement("icon--build-road", "hud-chip__icon"), player.LongestRoadLength, GameHudTextKeys.TooltipRoadLength));
                card.Add(stats);

                var hasRoad = model.LongestRoadHolder == player.Id;
                var hasGuard = model.LargestGuardHolder == player.Id;
                if (hasRoad || hasGuard)
                {
                    var badges = Row("hud-player__badges");
                    if (hasRoad) badges.Add(Badge("icon--build-road", CommonTextKeys.LongestRoad));
                    if (hasGuard) badges.Add(Badge("icon--card-guard", CommonTextKeys.LargestGuard));
                    card.Add(badges);
                }
                panel.Add(card);
            }
        }

        private VisualElement Stat(VisualElement icon, int value, string tooltipKey)
        {
            var chip = Row("hud-chip");
            chip.tooltip = Localize(tooltipKey);
            chip.Add(icon);
            var label = new Label(value.ToString());
            label.AddToClassList("hud-chip__value");
            chip.Add(label);
            return chip;
        }

        private VisualElement Badge(string iconClass, string key)
        {
            var badge = Row("hud-badge");
            badge.Add(IconElement(iconClass, "hud-badge__icon"));
            var label = new Label();
            label.AddToClassList("hud-badge__label");
            Bind(label, key);
            badge.Add(label);
            return badge;
        }

        // ---- hand ----

        private void RenderHand(GameHudModel model)
        {
            var resources = _root?.Q<VisualElement>("resourceCards");
            if (resources != null)
            {
                resources.Clear();
                foreach (var resource in HudResources.All)
                {
                    var count = model.ResourceCount(resource);
                    var card = new VisualElement();
                    card.AddToClassList("cm-parchment");
                    card.AddToClassList("hud-resource-card");
                    card.EnableInClassList("hud-resource-card--empty", count == 0);
                    card.tooltip = Localize(CommonTextKeys.ForResource(resource));
                    card.Add(IconElement(CommonTextKeys.IconClass(resource), "cm-icon"));
                    var name = new Label();
                    name.AddToClassList("hud-resource-card__name");
                    Bind(name, CommonTextKeys.ForResource(resource));
                    card.Add(name);
                    card.Add(CountBadge(count));
                    resources.Add(card);
                }
            }

            var group = _root?.Q<VisualElement>("developmentGroup");
            var cards = _root?.Q<VisualElement>("developmentCards");
            if (group == null || cards == null) return;
            cards.Clear();
            group.EnableInClassList(Hidden, model.DevelopmentCards.Count == 0);
            foreach (var held in model.DevelopmentCards)
            {
                var card = new VisualElement();
                card.AddToClassList("cm-parchment");
                card.AddToClassList("hud-dev-card");
                card.tooltip = Localize(CommonTextKeys.HintForCard(held.Type));
                card.Add(IconElement(CardIconClass(held.Type), "cm-icon"));
                var name = new Label();
                name.AddToClassList("hud-dev-card__name");
                Bind(name, CommonTextKeys.ForCard(held.Type));
                card.Add(name);
                if (held.NewCount > 0)
                {
                    var marker = new Label();
                    marker.AddToClassList("hud-dev-card__new");
                    Bind(marker, GameHudTextKeys.DevelopmentCardNew, held.NewCount);
                    card.Add(marker);
                }
                if (held.CanPlay)
                {
                    var type = held.Type;
                    var play = new Button(() => PlayCard(type));
                    play.AddToClassList("cm-button");
                    play.AddToClassList("cm-button--primary");
                    play.AddToClassList("hud-dev-card__play");
                    Bind(play, GameHudTextKeys.ActionPlay);
                    card.Add(play);
                }
                card.Add(CountBadge(held.Count));
                cards.Add(card);
            }
        }

        private void PlayCard(DevelopmentCardType type)
        {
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

        // ---- actions ----

        private void RenderActions(GameHudModel model)
        {
            var active = !model.IsGameOver && !_presentationBusy;
            RenderBuild(model.BuildOption(HudBuildKind.Road), "buildRoad", HudBuildMode.Road, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.Village), "buildVillage", HudBuildMode.Village, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.Town), "buildTown", HudBuildMode.Town, active, model);
            RenderBuild(model.BuildOption(HudBuildKind.DevelopmentCard), "buyCard", HudBuildMode.None, active, model);
            _root?.Q<Button>("tradeButton")?.SetEnabled(active && model.CanTrade);
            _root?.Q<Button>("rollButton")?.SetEnabled(active && model.CanRoll);
            _root?.Q<Button>("endTurnButton")?.SetEnabled(active && model.CanEndTurn);
        }

        private void RenderBuild(HudBuildOption option, string prefix, HudBuildMode mode, bool active, GameHudModel model)
        {
            var button = _root?.Q<Button>(prefix + "Button");
            if (button != null)
            {
                button.SetEnabled(active && option.IsLegal && model.Phase == GamePhase.Main);
                button.EnableInClassList(Selected, mode != HudBuildMode.None && _mode == mode);
            }
            var cost = _root?.Q<VisualElement>(prefix + "Cost");
            if (cost == null) return;
            cost.Clear();
            foreach (var pair in option.Cost)
            {
                var item = Row("hud-cost__item");
                item.EnableInClassList("hud-cost__item--missing", model.ResourceCount(pair.Key) < pair.Value);
                item.tooltip = Localize(CommonTextKeys.ForResource(pair.Key));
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
            var pause = _root?.Q<Button>("animationPauseButton");
            if (pause != null)
            {
                pause.EnableInClassList("icon--pause", !_animationsPaused);
                pause.EnableInClassList("icon--resume", _animationsPaused);
                pause.EnableInClassList(Selected, _animationsPaused);
                pause.tooltip = Localize(_animationsPaused ? GameHudTextKeys.TooltipAnimationResume : GameHudTextKeys.TooltipAnimationPause);
            }
            _root?.Q<Button>("animationSpeedOneButton")?.EnableInClassList(Selected, _animationSpeed == 1);
            _root?.Q<Button>("animationSpeedTwoButton")?.EnableInClassList(Selected, _animationSpeed == 2);
        }

        // ---- dice and log ----

        private void RenderDice()
        {
            var panel = _root?.Q<VisualElement>("dicePanel");
            if (panel == null) return;
            panel.EnableInClassList(Hidden, _lastRoll == null);
            if (_lastRoll == null) return;
            var one = _root!.Q<Label>("dieOne");
            var two = _root.Q<Label>("dieTwo");
            var total = _root.Q<Label>("diceTotal");
            if (one != null) one.text = _lastRoll.FirstDie.ToString();
            if (two != null) two.text = _lastRoll.SecondDie.ToString();
            if (total != null) total.text = "= " + _lastRoll.Total;
            var swatch = _root.Q<VisualElement>("diceSwatch");
            if (swatch == null) return;
            for (var index = 0; index < 4; index++) swatch.RemoveFromClassList("player-" + index);
            swatch.AddToClassList(HudSeats.ColorClass(_lastRoll.PlayerId));
        }

        private void RenderLog()
        {
            var panel = _root?.Q<VisualElement>("logPanel");
            var list = _root?.Q<ScrollView>("logList");
            if (panel == null || list == null) return;
            panel.EnableInClassList("hud-log--collapsed", _logCollapsed);
            var arrow = _root!.Q<Label>("logArrow");
            if (arrow != null) arrow.text = _logCollapsed ? "+" : "-";
            list.Clear();
            foreach (var entry in _log)
            {
                var row = Row("hud-log__entry");
                if (entry.Player.HasValue) row.Add(Swatch(entry.Player.Value));
                var text = new Label(Resolve(entry.Text));
                text.AddToClassList("hud-log__text");
                row.Add(text);
                list.Add(row);
            }
            // The list is rebuilt on every refresh, so scroll by offset after layout instead of to a row that may be gone.
            if (list.contentContainer.childCount > 0)
                list.schedule.Execute(() => list.scrollOffset = new UnityEngine.Vector2(0f, float.MaxValue)).StartingIn(30);
        }

        // ---- element helpers ----

        private static VisualElement Element(string className)
        {
            var element = new VisualElement();
            element.AddToClassList(className);
            return element;
        }

        private static VisualElement Row(string className)
        {
            var row = Element(className);
            row.AddToClassList("cm-row");
            return row;
        }

        private static VisualElement IconElement(string iconClass, string sizeClass)
        {
            var icon = Element(sizeClass);
            icon.AddToClassList(iconClass);
            icon.pickingMode = PickingMode.Ignore;
            return icon;
        }

        private static VisualElement Swatch(PlayerId player)
        {
            var swatch = Element("cm-swatch");
            swatch.AddToClassList(HudSeats.ColorClass(player));
            return swatch;
        }

        private static Label CountBadge(int count)
        {
            var badge = new Label(count.ToString());
            badge.AddToClassList("cm-badge");
            badge.pickingMode = PickingMode.Ignore;
            return badge;
        }
    }
}
