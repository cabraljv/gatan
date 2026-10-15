#nullable enable
using System;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Which decision modal is showing.</summary>
    public enum HudModalKind { None, Trade, Discard, Victim, BountifulYear, Monopoly, IncomingTrade, GameOver }

    /// <summary>Decision modals. Every choice is built from the current legal command list.</summary>
    public sealed partial class GameHudController
    {
        private readonly BindingScope _modalBindings = new BindingScope();
        private HudModalKind _userModal;
        private AxialCoord? _victimHex;
        private HudDiscardSelection? _discard;
        private HudDomesticOffer? _offer;
        private HudResourcePair? _bountiful;
        private ResourceType? _monopolyPick;
        private bool _domesticTab;

        /// <summary>The modal currently shown (None when the board is free).</summary>
        public HudModalKind ActiveModal { get; private set; }

        private void ResetModalState()
        {
            _userModal = HudModalKind.None;
            _victimHex = null;
            _discard = null;
            _offer = null;
            _bountiful = null;
            _monopolyPick = null;
            _domesticTab = false;
            ActiveModal = HudModalKind.None;
            _modalBindings.Clear();
        }

        private void OpenUserModal(HudModalKind kind)
        {
            _userModal = kind;
            _mode = HudBuildMode.None;
            if (kind == HudModalKind.BountifulYear) _bountiful = null;
            if (kind == HudModalKind.Monopoly) _monopolyPick = null;
            Refresh();
        }

        private void CloseUserModal()
        {
            _userModal = HudModalKind.None;
            Refresh();
        }

        private HudModalKind ResolveModal(GameHudModel model)
        {
            if (model.IsGameOver) return HudModalKind.GameOver;
            if (model.LegalDiscards.Count > 0) return HudModalKind.Discard;
            if (model.LegalDomesticTradeResponses.Count > 0) return HudModalKind.IncomingTrade;
            if (_victimHex.HasValue) return HudModalKind.Victim;
            switch (_userModal)
            {
                case HudModalKind.Trade when model.CanTrade:
                case HudModalKind.BountifulYear when model.LegalYearOfPlentyCards.Count > 0:
                case HudModalKind.Monopoly when model.LegalMonopolyCards.Count > 0:
                    return _userModal;
                default:
                    _userModal = HudModalKind.None;
                    return HudModalKind.None;
            }
        }

        private void RenderModal()
        {
            var layer = _root?.Q<VisualElement>("modalLayer");
            var modal = _root?.Q<VisualElement>("modal");
            var model = CurrentModel;
            if (layer == null || modal == null || model == null) return;
            _modalBindings.Clear();
            modal.Clear();
            ActiveModal = ResolveModal(model);
            layer.EnableInClassList(Hidden, ActiveModal == HudModalKind.None);
            var seats = Seats(model);
            switch (ActiveModal)
            {
                case HudModalKind.Trade: RenderTrade(modal, model, seats); break;
                case HudModalKind.Discard: RenderDiscard(modal, model); break;
                case HudModalKind.Victim: RenderVictim(modal, model, seats); break;
                case HudModalKind.BountifulYear: RenderBountifulYear(modal, model); break;
                case HudModalKind.Monopoly: RenderMonopoly(modal, model); break;
                case HudModalKind.IncomingTrade: RenderIncoming(modal, model, seats); break;
                case HudModalKind.GameOver: RenderGameOver(modal, model, seats); break;
            }
        }

        // ---- trade ----

        private void RenderTrade(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            modal.Add(Header(_domesticTab ? "icon--domestic-trade" : "icon--maritime-trade", new HudText(GameHudTextKeys.TradeTitle), CloseUserModal));
            var tabs = Element("hud-tabs");
            tabs.Add(TextButton(new HudText(GameHudTextKeys.TradeMaritimeTab), () => { _domesticTab = false; RenderModal(); }, !_domesticTab));
            tabs.Add(TextButton(new HudText(GameHudTextKeys.TradeDomesticTab), () => { _domesticTab = true; RenderModal(); }, _domesticTab));
            modal.Add(tabs);
            if (_domesticTab) RenderDomestic(modal, model, seats);
            else RenderMaritime(modal, model);
        }

        private void RenderMaritime(VisualElement modal, GameHudModel model)
        {
            if (model.LegalTrades.Count == 0)
            {
                modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeNoMaritime), "hud-modal__muted"));
                return;
            }
            foreach (var give in HudResources.All)
            {
                var trades = model.LegalTrades.Where(trade => trade.Give == give).ToArray();
                if (trades.Length == 0) continue;
                var row = Row("hud-row");
                row.Add(IconElement(CommonTextKeys.IconClass(give), "cm-icon"));
                row.Add(TextLabel(new HudText(GameHudTextKeys.TradeRatio, model.MaritimeRatio(give)), "hud-row__ratio"));
                var arrow = new Label("→");
                arrow.AddToClassList("hud-arrow");
                row.Add(arrow);
                foreach (var trade in trades)
                {
                    var command = trade;
                    var button = IconButton(CommonTextKeys.IconClass(trade.Receive), () => Submit(command), "cm-icon-button--small");
                    button.tooltip = Localize(CommonTextKeys.ForResource(trade.Receive));
                    row.Add(button);
                }
                modal.Add(row);
            }
        }

        private void RenderDomestic(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            if (model.LegalDomesticTradeProposals.Count == 0)
            {
                modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeNoDomestic), "hud-modal__muted"));
                return;
            }
            if (_offer == null) _offer = new HudDomesticOffer(model.LegalDomesticTradeProposals);
            else _offer.Update(model.LegalDomesticTradeProposals);
            var offer = _offer;

            var targets = Row("hud-row");
            targets.Add(TextLabel(new HudText(GameHudTextKeys.TradeTarget), "hud-row__label"));
            foreach (var target in offer.Targets)
            {
                var id = target;
                targets.Add(RichButton(Swatch(id), seats.NameOf(id), () => { offer.SelectTarget(id); RenderModal(); }, offer.Target == id, false));
            }
            modal.Add(targets);

            modal.Add(OfferRow(GameHudTextKeys.TradeGive, offer.CanOffer, offer.Offered, resource => offer.SelectOffered(resource),
                offer.OfferedAmount, offer.MaxOfferedAmount, delta => offer.ChangeOfferedAmount(delta)));
            modal.Add(OfferRow(GameHudTextKeys.TradeGet, offer.CanRequest, offer.Requested, resource => offer.SelectRequested(resource),
                offer.RequestedAmount, offer.MaxRequestedAmount, delta => offer.ChangeRequestedAmount(delta)));

            var match = offer.MatchingCommand;
            if (match != null)
                modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeOfferSummary, match.OfferedAmount, HudEventLog.Resource(match.OfferedResource),
                    seats.NameOf(match.Target), match.RequestedAmount, HudEventLog.Resource(match.RequestedResource)), "hud-modal__text"));
            var footer = Element("cm-modal__footer");
            var propose = TextButton(new HudText(GameHudTextKeys.TradePropose), () => { if (offer.MatchingCommand is { } command) Submit(command); }, false, primary: true);
            propose.SetEnabled(match != null);
            footer.Add(propose);
            modal.Add(footer);
        }

        private VisualElement OfferRow(string labelKey, Func<ResourceType, bool> enabled, ResourceType? selected, Action<ResourceType> select,
            int amount, int max, Action<int> change)
        {
            var row = Row("hud-row");
            row.Add(TextLabel(new HudText(labelKey), "hud-row__label"));
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var button = IconButton(CommonTextKeys.IconClass(resource), () => { select(value); RenderModal(); }, "cm-icon-button--small");
                button.tooltip = Localize(CommonTextKeys.ForResource(resource));
                button.SetEnabled(enabled(resource));
                button.EnableInClassList(Selected, selected == resource);
                row.Add(button);
            }
            row.Add(Stepper(amount, amount > 1, amount < max, change));
            return row;
        }

        private VisualElement Stepper(int value, bool canDecrement, bool canIncrement, Action<int> change)
        {
            var stepper = Element("hud-stepper");
            var minus = PlainButton("-", () => { change(-1); RenderModal(); });
            minus.SetEnabled(canDecrement);
            var label = new Label(value.ToString());
            label.AddToClassList("hud-stepper__value");
            var plus = PlainButton("+", () => { change(1); RenderModal(); });
            plus.SetEnabled(canIncrement);
            stepper.Add(minus);
            stepper.Add(label);
            stepper.Add(plus);
            return stepper;
        }

        // ---- discard ----

        private void RenderDiscard(VisualElement modal, GameHudModel model)
        {
            if (_discard == null || !_discard.IsFor(model.LegalDiscards)) _discard = new HudDiscardSelection(model.LegalDiscards);
            var selection = _discard;
            modal.Add(Header("icon--discard", new HudText(GameHudTextKeys.DiscardTitle), null));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.PromptDiscard, selection.Required), "hud-modal__text"));
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var row = Row("hud-discard-row");
                row.Add(IconElement(CommonTextKeys.IconClass(resource), "cm-icon"));
                row.Add(TextLabel(new HudText(CommonTextKeys.ForResource(resource)), "hud-discard-row__name"));
                var owned = new Label(model.ResourceCount(resource).ToString());
                owned.AddToClassList("hud-discard-row__owned");
                row.Add(owned);
                row.Add(Stepper(selection.Selected(resource), selection.CanDecrement(resource), selection.CanIncrement(resource),
                    delta => { if (delta > 0) selection.Increment(value); else selection.Decrement(value); }));
                modal.Add(row);
            }
            modal.Add(TextLabel(new HudText(GameHudTextKeys.DiscardProgress, selection.SelectedTotal, selection.Required), "hud-modal__muted"));
            var footer = Element("cm-modal__footer");
            var confirm = TextButton(new HudText(CommonTextKeys.Confirm), () => { if (selection.MatchingCommand is { } command) Submit(command); }, false, primary: true);
            confirm.SetEnabled(selection.MatchingCommand != null);
            footer.Add(confirm);
            modal.Add(footer);
        }

        // ---- bandit victim ----

        private void RenderVictim(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            var hex = _victimHex!.Value;
            modal.Add(Header("icon--steal", new HudText(GameHudTextKeys.VictimTitle), () => { _victimHex = null; Refresh(); }));
            foreach (var move in model.LegalBanditMoves.Where(command => command.Target == hex && command.Victim.HasValue))
            {
                var command = move;
                var victim = move.Victim!.Value;
                var button = new Button(() => Submit(command));
                button.AddToClassList("cm-button");
                button.AddToClassList("hud-choice");
                button.Add(Swatch(victim));
                button.Add(TextLabel(seats.NameOf(victim), "hud-choice__name"));
                button.Add(TextLabel(new HudText(GameHudTextKeys.VictimHand, model.Player(victim)?.HandSize ?? 0), "hud-choice__detail"));
                button.Add(IconElement("icon--steal", "cm-icon"));
                modal.Add(button);
            }
        }

        // ---- development card pickers ----

        private void RenderBountifulYear(VisualElement modal, GameHudModel model)
        {
            _bountiful ??= new HudResourcePair(model.LegalYearOfPlentyCards);
            var pair = _bountiful;
            modal.Add(Header("icon--card-bountiful-year", new HudText(CommonTextKeys.CardBountifulYear), CloseUserModal));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.BountifulYearChoose), "hud-modal__text"));
            var slots = Element("hud-slots");
            for (var index = 0; index < 2; index++)
            {
                var slotIndex = index;
                var slot = new Button(() => { pair.RemoveAt(slotIndex); RenderModal(); });
                slot.AddToClassList("hud-slot");
                if (index < pair.Picked.Count) slot.AddToClassList(CommonTextKeys.IconClass(pair.Picked[index]));
                slots.Add(slot);
            }
            modal.Add(slots);
            modal.Add(ResourcePicker(resource => pair.CanPick(resource), resource => pair.Pick(resource), null));
            var footer = Element("cm-modal__footer");
            footer.Add(TextButton(new HudText(CommonTextKeys.Cancel), CloseUserModal, false));
            var confirm = TextButton(new HudText(CommonTextKeys.Confirm), () => { if (pair.MatchingCommand is { } command) Submit(command); }, false, primary: true);
            confirm.SetEnabled(pair.MatchingCommand != null);
            footer.Add(confirm);
            modal.Add(footer);
        }

        private void RenderMonopoly(VisualElement modal, GameHudModel model)
        {
            modal.Add(Header("icon--card-monopoly", new HudText(CommonTextKeys.CardMonopoly), CloseUserModal));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.MonopolyChoose), "hud-modal__text"));
            modal.Add(ResourcePicker(resource => model.LegalMonopolyCards.Any(command => command.Resource == resource),
                resource => _monopolyPick = resource, _monopolyPick));
            var footer = Element("cm-modal__footer");
            footer.Add(TextButton(new HudText(CommonTextKeys.Cancel), CloseUserModal, false));
            var match = model.LegalMonopolyCards.FirstOrDefault(command => command.Resource == _monopolyPick);
            var confirm = TextButton(new HudText(CommonTextKeys.Confirm), () => { if (match != null) Submit(match); }, false, primary: true);
            confirm.SetEnabled(match != null);
            footer.Add(confirm);
            modal.Add(footer);
        }

        private VisualElement ResourcePicker(Func<ResourceType, bool> enabled, Action<ResourceType> pick, ResourceType? selected)
        {
            var picker = Element("hud-picker");
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var button = IconButton(CommonTextKeys.IconClass(resource), () => { pick(value); RenderModal(); }, null);
                button.tooltip = Localize(CommonTextKeys.ForResource(resource));
                button.SetEnabled(enabled(resource));
                button.EnableInClassList(Selected, selected == resource);
                picker.Add(button);
            }
            return picker;
        }

        // ---- incoming domestic offer ----

        private void RenderIncoming(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            modal.Add(Header("icon--domestic-trade", new HudText(GameHudTextKeys.IncomingTitle), null));
            var offer = model.PendingDomesticTrade;
            if (offer != null)
            {
                modal.Add(TextLabel(new HudText(GameHudTextKeys.IncomingSummary, seats.NameOf(offer.Proposer), offer.OfferedAmount,
                    HudEventLog.Resource(offer.OfferedResource), offer.RequestedAmount, HudEventLog.Resource(offer.RequestedResource)), "hud-modal__text"));
                var visual = Element("hud-offer");
                visual.Add(OfferSide(offer.OfferedResource, offer.OfferedAmount));
                var arrow = new Label("↔");
                arrow.AddToClassList("hud-arrow");
                visual.Add(arrow);
                visual.Add(OfferSide(offer.RequestedResource, offer.RequestedAmount));
                modal.Add(visual);
            }
            var footer = Element("cm-modal__footer");
            foreach (var response in model.LegalDomesticTradeResponses.OrderBy(command => command.Accept))
            {
                var command = response;
                var icon = IconElement(response.Accept ? "icon--accept" : "icon--reject", "cm-icon");
                icon.AddToClassList("cm-icon--small");
                footer.Add(RichButton(icon, new HudText(response.Accept ? GameHudTextKeys.IncomingAccept : GameHudTextKeys.IncomingDecline),
                    () => Submit(command), false, response.Accept));
            }
            modal.Add(footer);
        }

        private static VisualElement OfferSide(ResourceType resource, int amount)
        {
            var side = Element("hud-offer__side");
            side.Add(IconElement(CommonTextKeys.IconClass(resource), "cm-icon"));
            side.ElementAt(0).AddToClassList("cm-icon--large");
            var label = new Label("×" + amount);
            label.AddToClassList("hud-offer__amount");
            side.Add(label);
            return side;
        }

        // ---- game over ----

        private void RenderGameOver(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            var title = model.Winner.HasValue
                ? new HudText(GameHudTextKeys.GameOverWinner, seats.NameOf(model.Winner.Value))
                : new HudText(GameHudTextKeys.PromptGameOver, string.Empty);
            var titleLabel = TextLabel(title, "cm-title");
            titleLabel.AddToClassList("hud-gameover__title");
            modal.Add(titleLabel);
            modal.Add(TextLabel(new HudText(GameHudTextKeys.GameOverStandings), "cm-heading"));
            var rank = 1;
            foreach (var player in model.Standings)
            {
                var row = Row("hud-standing");
                row.EnableInClassList("hud-standing--winner", model.Winner == player.Id);
                var rankLabel = new Label(rank++ + ".");
                rankLabel.AddToClassList("hud-standing__rank");
                row.Add(rankLabel);
                row.Add(Swatch(player.Id));
                row.Add(TextLabel(seats.NameOf(player.Id), "hud-standing__name"));
                var points = _finalVictoryPoints.TryGetValue(player.Id, out var final) ? final
                    : player.Id == model.Viewer ? Math.Max(model.VictoryPoints, player.PublicVictoryPoints) : player.PublicVictoryPoints;
                row.Add(TextLabel(new HudText(CommonTextKeys.VictoryPointsShort, points), "hud-standing__vp"));
                modal.Add(row);
            }
            var footer = Element("cm-modal__footer");
            footer.Add(TextButton(new HudText(GameHudTextKeys.MainMenu), () => MainMenuRequested?.Invoke(), false));
            footer.Add(TextButton(new HudText(GameHudTextKeys.GameOverPlayAgain), () => RematchRequested?.Invoke(), false, primary: true));
            modal.Add(footer);
        }

        // ---- modal element helpers ----

        private VisualElement Header(string iconClass, HudText title, Action? close)
        {
            var header = Element("cm-modal__header");
            header.Add(IconElement(iconClass, "hud-modal__icon"));
            header.Add(TextLabel(title, "hud-modal__title"));
            if (close != null)
            {
                var button = TextButton(new HudText(CommonTextKeys.Close), close, false);
                button.AddToClassList("hud-modal__close");
                header.Add(button);
            }
            return header;
        }

        private Label TextLabel(HudText text, string className)
        {
            var label = new Label();
            label.AddToClassList(className);
            Bind(label, text, _modalBindings);
            return label;
        }

        private Button TextButton(HudText text, Action onClick, bool selected, bool primary = false)
        {
            var button = new Button(onClick);
            button.AddToClassList("cm-button");
            if (primary) button.AddToClassList("cm-button--primary");
            button.EnableInClassList("cm-button--selected", selected);
            Bind(button, text, _modalBindings);
            return button;
        }

        /// <summary>A button with a leading icon or swatch and a label child (Button text would overlap children).</summary>
        private Button RichButton(VisualElement leading, HudText text, Action onClick, bool selected, bool primary)
        {
            var button = new Button(onClick);
            button.AddToClassList("cm-button");
            button.AddToClassList("hud-rich-button");
            if (primary) button.AddToClassList("cm-button--primary");
            button.EnableInClassList("cm-button--selected", selected);
            leading.pickingMode = PickingMode.Ignore;
            button.Add(leading);
            var label = TextLabel(text, "hud-rich-button__label");
            label.pickingMode = PickingMode.Ignore;
            button.Add(label);
            return button;
        }

        private static Button PlainButton(string text, Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.AddToClassList("cm-button");
            return button;
        }

        private static Button IconButton(string iconClass, Action onClick, string? sizeClass)
        {
            var button = new Button(onClick);
            button.AddToClassList("cm-icon-button");
            if (sizeClass != null) button.AddToClassList(sizeClass);
            button.AddToClassList(iconClass);
            return button;
        }
    }
}
