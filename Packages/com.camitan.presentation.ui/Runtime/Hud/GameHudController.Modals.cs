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
    public enum HudModalKind { None, Trade, Discard, Victim, BountifulYear, Monopoly, IncomingTrade, GameOver, Cards, OpenTrade }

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
        private bool _withBank;
        private ResourceType? _bankGive;
        private ResourceType? _bankGet;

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
            _withBank = false;
            _bankGive = null;
            _bankGet = null;
            ActiveModal = HudModalKind.None;
            _modalBindings.Clear();
        }

        private void OpenUserModal(HudModalKind kind)
        {
            _userModal = kind;
            _mode = HudBuildMode.None;
            if (kind == HudModalKind.BountifulYear) _bountiful = null;
            if (kind == HudModalKind.Monopoly) _monopolyPick = null;
            if (kind == HudModalKind.Trade) _withBank = CurrentModel?.LegalDomesticTradeProposals.Count == 0;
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
            // An offer the human cannot pay leaves nothing to decide; the app declines it.
            if (model.LegalDomesticTradeResponses.Any(response => response.Accept)) return HudModalKind.IncomingTrade;
            if (model.PendingOpenTrade?.Proposer == model.Viewer) return HudModalKind.OpenTrade;
            if (_victimHex.HasValue) return HudModalKind.Victim;
            switch (_userModal)
            {
                case HudModalKind.Trade when model.CanTrade:
                case HudModalKind.Cards when model.DevelopmentCards.Count > 0:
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
            var before = ActiveModal;
            ActiveModal = ResolveModal(model);
            layer.EnableInClassList(Hidden, ActiveModal == HudModalKind.None);
            var seats = Seats(model);
            switch (ActiveModal)
            {
                case HudModalKind.Trade: RenderTrade(modal, model, seats); break;
                case HudModalKind.Cards: RenderCards(modal, model); break;
                case HudModalKind.Discard: RenderDiscard(modal, model); break;
                case HudModalKind.Victim: RenderVictim(modal, model, seats); break;
                case HudModalKind.BountifulYear: RenderBountifulYear(modal, model); break;
                case HudModalKind.Monopoly: RenderMonopoly(modal, model); break;
                case HudModalKind.IncomingTrade: RenderIncoming(modal, model, seats); break;
                case HudModalKind.OpenTrade: RenderOpenTrade(modal, model, seats); break;
                case HudModalKind.GameOver: RenderGameOver(modal, model, seats); break;
            }
            if (ActiveModal != HudModalKind.None && ActiveModal != before) HudMotion.Pop(modal);
        }

        // ---- trade ----

        private void RenderTrade(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            if (_offer == null) _offer = new HudDomesticOffer(model.LegalDomesticTradeProposals, model.LegalOpenTradeProposals);
            else _offer.Update(model.LegalDomesticTradeProposals, model.LegalOpenTradeProposals);
            var offer = _offer;
            if (offer.Targets.Count == 0) _withBank = true;
            else if (model.LegalTrades.Count == 0) _withBank = false;

            AddCats(modal, _player, _withBank ? null : offer.Target);
            modal.Add(Title(new HudText(GameHudTextKeys.TradeWith)));
            var partners = Element("hud-pills");
            if (offer.CanAskEveryone)
                partners.Add(Pill(new HudText(GameHudTextKeys.TradeEveryone), () => { _withBank = false; offer.SelectEveryone(); RenderModal(); }, !_withBank && offer.ToEveryone));
            foreach (var rival in model.Opponents)
            {
                var id = rival.Id;
                var pill = Pill(seats.NameOf(id), () => { _withBank = false; offer.SelectTarget(id); RenderModal(); }, !_withBank && offer.Target == id);
                pill.SetEnabled(offer.Targets.Contains(id));
                partners.Add(pill);
            }
            var bank = Pill(new HudText(GameHudTextKeys.TradeBank), () => { _withBank = true; RenderModal(); }, _withBank);
            bank.SetEnabled(model.LegalTrades.Count > 0);
            partners.Add(bank);
            modal.Add(partners);
            if (_withBank) RenderBankTrade(modal, model);
            else RenderRivalTrade(modal, model, offer, seats);
        }

        private void RenderBankTrade(VisualElement modal, GameHudModel model)
        {
            bool CanGive(ResourceType give) => model.LegalTrades.Any(trade => trade.Give == give);
            bool CanGet(ResourceType get) => model.LegalTrades.Any(trade => trade.Give == _bankGive && trade.Receive == get);
            if (!_bankGive.HasValue || !CanGive(_bankGive.Value))
                _bankGive = HudResources.All.Where(CanGive).Select(resource => (ResourceType?)resource).FirstOrDefault();
            if (!_bankGet.HasValue || !CanGet(_bankGet.Value))
                _bankGet = HudResources.All.Where(CanGet).Select(resource => (ResourceType?)resource).FirstOrDefault();
            modal.Add(Sides(
                Side(GameHudTextKeys.TradeGive, Picks(CanGive, resource => _bankGive = resource, _bankGive, resource => "-" + model.MaritimeRatio(resource))),
                Side(GameHudTextKeys.TradeGet, Picks(CanGet, resource => _bankGet = resource, _bankGet, _ => "+1"))));
            var match = model.LegalTrades.FirstOrDefault(trade => trade.Give == _bankGive && trade.Receive == _bankGet);
            if (match != null)
                modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeSummary, model.MaritimeRatio(match.Give), HudEventLog.Resource(match.Give), 1,
                    HudEventLog.Resource(match.Receive)), "hud-summary"));
            modal.Add(Footer(CloseUserModal, CommonTextKeys.Close, new HudText(GameHudTextKeys.TradeBankConfirm), match));
        }

        private void RenderRivalTrade(VisualElement modal, GameHudModel model, HudDomesticOffer offer, HudSeats seats)
        {
            var give = Side(GameHudTextKeys.TradeGive, Picks(offer.CanOffer, offer.SelectOffered, offer.Offered, resource => model.ResourceCount(resource).ToString()));
            give.Add(Stepper(offer.OfferedAmount, offer.OfferedAmount > 1, offer.OfferedAmount < offer.MaxOfferedAmount, offer.ChangeOfferedAmount));
            var get = Side(GameHudTextKeys.TradeGet, Picks(offer.CanRequest, offer.SelectRequested, offer.Requested, _ => null));
            get.Add(Stepper(offer.RequestedAmount, offer.RequestedAmount > 1, offer.RequestedAmount < offer.MaxRequestedAmount, offer.ChangeRequestedAmount));
            modal.Add(Sides(give, get));
            var match = offer.MatchingCommand;
            if (match == null)
            {
                modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeNoDomestic), "hud-summary"));
                modal.Add(Footer(CloseUserModal, CommonTextKeys.Close, new HudText(CommonTextKeys.Confirm), null));
                return;
            }
            modal.Add(TextLabel(new HudText(GameHudTextKeys.TradeSummary, offer.OfferedAmount, HudEventLog.Resource(offer.Offered!.Value),
                offer.RequestedAmount, HudEventLog.Resource(offer.Requested!.Value)), "hud-summary"));
            modal.Add(Footer(CloseUserModal, CommonTextKeys.Close, offer.Target.HasValue
                ? new HudText(GameHudTextKeys.TradeProposeTo, seats.NameOf(offer.Target.Value))
                : new HudText(GameHudTextKeys.TradeProposeEveryone), match));
        }

        // ---- held development cards ----

        private void RenderCards(VisualElement modal, GameHudModel model)
        {
            modal.Add(Title(new HudText(GameHudTextKeys.DevelopmentCardsTitle)));
            var row = Element("hud-held");
            foreach (var held in model.DevelopmentCards)
            {
                var type = held.Type;
                var card = Element("cm-sticker");
                card.AddToClassList("hud-held__card");
                card.Add(IconElement(CardIconClass(type), "hud-held__icon"));
                var name = TextLabel(new HudText(CommonTextKeys.ForCard(type)), "hud-held__name");
                name.AddToClassList("cm-display");
                card.Add(name);
                var hint = TextLabel(new HudText(CommonTextKeys.HintForCard(type)), "hud-held__hint");
                hint.AddToClassList("cm-muted");
                card.Add(hint);
                if (held.CanPlay && !_presentationBusy)
                {
                    var play = Pill(new HudText(GameHudTextKeys.ActionPlay), () => PlayCard(type), true);
                    play.AddToClassList("hud-held__play");
                    card.Add(play);
                }
                else if (held.NewCount > 0) card.Add(TextLabel(new HudText(GameHudTextKeys.DevelopmentCardNew, held.NewCount), "hud-held__later"));
                else card.Add(Element("hud-held__later"));
                if (held.Count > 1)
                {
                    var count = new Label(held.Count.ToString());
                    count.AddToClassList("cm-display");
                    count.AddToClassList("hud-count");
                    card.Add(count);
                }
                row.Add(card);
            }
            modal.Add(row);
            var footer = Element("hud-footer");
            footer.Add(TextButton(new HudText(CommonTextKeys.Close), CloseUserModal, false));
            modal.Add(footer);
        }

        // ---- discard ----

        private void RenderDiscard(VisualElement modal, GameHudModel model)
        {
            if (_discard == null || !_discard.IsFor(model.LegalDiscards)) _discard = new HudDiscardSelection(model.LegalDiscards);
            var selection = _discard;
            modal.Add(Title(new HudText(GameHudTextKeys.DiscardTitle)));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.PromptDiscard, selection.Required), "hud-modal__text"));
            var row = Element("hud-discard");
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var item = Element("hud-discard__item");
                var card = Pick(resource, (model.ResourceCount(resource) - selection.Selected(resource)).ToString(),
                    () => { selection.Increment(value); RenderModal(); }, selection.Selected(resource) > 0);
                card.SetEnabled(model.ResourceCount(resource) > 0);
                item.Add(card);
                var stepper = Stepper(selection.Selected(resource), selection.CanDecrement(resource), selection.CanIncrement(resource),
                    delta => { if (delta > 0) selection.Increment(value); else selection.Decrement(value); });
                stepper.AddToClassList("hud-stepper--tight");
                item.Add(stepper);
                row.Add(item);
            }
            modal.Add(row);
            modal.Add(TextLabel(new HudText(GameHudTextKeys.DiscardProgress, selection.SelectedTotal, selection.Required), "hud-modal__text"));
            modal.Add(Footer(null, null, new HudText(CommonTextKeys.Confirm), selection.MatchingCommand));
        }

        // ---- bandit victim ----

        private void RenderVictim(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            var hex = _victimHex!.Value;
            modal.Add(Title(new HudText(GameHudTextKeys.VictimTitle)));
            var row = Element("hud-choice-row");
            foreach (var move in model.LegalBanditMoves.Where(command => command.Target == hex && command.Victim.HasValue))
            {
                var command = move;
                var victim = move.Victim!.Value;
                var button = new Button(() => Submit(command));
                button.AddToClassList("cm-button");
                button.AddToClassList("hud-victim");
                button.Add(Cat(victim));
                button.Add(Quiet(TextLabel(seats.NameOf(victim), "hud-victim__name")));
                button.Add(Quiet(TextLabel(new HudText(GameHudTextKeys.VictimHand, model.Player(victim)?.HandSize ?? 0), "hud-victim__detail", "cm-muted")));
                row.Add(button);
            }
            modal.Add(row);
            modal.Add(Footer(() => { _victimHex = null; Refresh(); }, CommonTextKeys.Cancel, null, null));
        }

        // ---- development card pickers ----

        private void RenderBountifulYear(VisualElement modal, GameHudModel model)
        {
            _bountiful ??= new HudResourcePair(model.LegalYearOfPlentyCards);
            var pair = _bountiful;
            modal.Add(Title(new HudText(CommonTextKeys.CardBountifulYear)));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.BountifulYearChoose), "hud-modal__text"));
            var picks = Element("hud-picks");
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var picked = pair.Picked.Count(entry => entry == resource);
                var button = Pick(resource, picked == 0 ? null : "+" + picked, () =>
                {
                    // A full or repeated choice toggles off, so no separate slots are needed.
                    if (!pair.Pick(value)) pair.RemoveAt(pair.Picked.ToList().IndexOf(value));
                    RenderModal();
                }, picked > 0);
                button.SetEnabled(picked > 0 || pair.CanPick(resource));
                picks.Add(button);
            }
            modal.Add(picks);
            modal.Add(Footer(CloseUserModal, CommonTextKeys.Cancel, new HudText(CommonTextKeys.Confirm), pair.MatchingCommand));
        }

        private void RenderMonopoly(VisualElement modal, GameHudModel model)
        {
            modal.Add(Title(new HudText(CommonTextKeys.CardMonopoly)));
            modal.Add(TextLabel(new HudText(GameHudTextKeys.MonopolyChoose), "hud-modal__text"));
            modal.Add(Picks(resource => model.LegalMonopolyCards.Any(command => command.Resource == resource),
                resource => _monopolyPick = resource, _monopolyPick, _ => null));
            modal.Add(Footer(CloseUserModal, CommonTextKeys.Cancel, new HudText(CommonTextKeys.Confirm),
                model.LegalMonopolyCards.FirstOrDefault(command => command.Resource == _monopolyPick)));
        }

        // ---- incoming domestic offer ----

        private void RenderIncoming(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            var offer = model.PendingDomesticTrade;
            if (offer == null) return;
            AddCats(modal, _player, offer.Proposer);
            modal.Add(Title(new HudText(GameHudTextKeys.PromptTradeOffer, seats.NameOf(offer.Proposer))));
            modal.Add(Sides(OfferSide(offer.RequestedResource, offer.RequestedAmount, GameHudTextKeys.IncomingGive),
                OfferSide(offer.OfferedResource, offer.OfferedAmount, GameHudTextKeys.IncomingReceive)));
            var footer = Element("hud-footer");
            foreach (var response in model.LegalDomesticTradeResponses.OrderBy(command => command.Accept))
            {
                var command = response;
                footer.Add(TextButton(new HudText(response.Accept ? GameHudTextKeys.IncomingAccept : GameHudTextKeys.IncomingDecline),
                    () => Submit(command), response.Accept));
            }
            modal.Add(footer);
        }

        // ---- own offer to everyone ----

        /// <summary>One row per rival, filling in as they answer; whoever accepted gets a button to trade with them.</summary>
        private void RenderOpenTrade(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            var offer = model.PendingOpenTrade!;
            var title = Title(new HudText(model.Phase == GamePhase.ChoosingTradePartner ? GameHudTextKeys.PromptOpenTradeChoose : GameHudTextKeys.PromptOpenTradeWait));
            // No cats in the corners here; without their margins the dialog keeps its width when the title changes.
            title.AddToClassList("hud-answers__title");
            modal.Add(title);
            var summary = TextLabel(new HudText(GameHudTextKeys.TradeSummary, offer.OfferedAmount, HudEventLog.Resource(offer.OfferedResource),
                offer.RequestedAmount, HudEventLog.Resource(offer.RequestedResource)), "hud-summary");
            summary.AddToClassList("hud-answers__summary");
            modal.Add(summary);
            foreach (var answer in offer.Answers)
            {
                var row = Element("hud-answer");
                row.EnableInClassList("hud-answer--accepted", answer.Accepted == true);
                row.EnableInClassList("hud-answer--declined", answer.Accepted == false);
                row.Add(Cat(answer.Player));
                row.Add(TextLabel(seats.NameOf(answer.Player), "hud-answer__name", "cm-display"));
                if (answer.Accepted == true)
                {
                    var command = model.LegalOpenTradeClosings.FirstOrDefault(closing => closing.Partner == answer.Player);
                    var choose = TextButton(new HudText(GameHudTextKeys.OpenTradeChoose), () => { if (command != null) Submit(command); }, true);
                    choose.AddToClassList("hud-answer__choose");
                    choose.SetEnabled(command != null);
                    row.Add(choose);
                }
                else row.Add(TextLabel(new HudText(answer.Accepted.HasValue ? GameHudTextKeys.OpenTradeDeclined : GameHudTextKeys.OpenTradeThinking), "hud-answer__state"));
                modal.Add(row);
            }
            var withdraw = model.LegalOpenTradeClosings.FirstOrDefault(closing => !closing.Partner.HasValue);
            var footer = Element("hud-footer");
            var button = TextButton(new HudText(GameHudTextKeys.OpenTradeWithdraw), () => { if (withdraw != null) Submit(withdraw); }, false);
            button.SetEnabled(withdraw != null);
            footer.Add(button);
            modal.Add(footer);
        }

        private VisualElement OfferSide(ResourceType resource, int amount, string titleKey)
        {
            var card = Element("hud-offer__card");
            card.AddToClassList(ResourceClass(resource));
            card.Add(IconElement(CommonTextKeys.IconClass(resource), "hud-offer__icon"));
            var count = new Label(amount.ToString());
            count.AddToClassList("cm-display");
            count.AddToClassList("hud-offer__amount");
            card.Add(count);
            var side = Side(titleKey, card);
            side.Add(TextLabel(new HudText(CommonTextKeys.ForResource(resource)), "hud-offer__name", "cm-display"));
            return side;
        }

        // ---- game over ----

        private void RenderGameOver(VisualElement modal, GameHudModel model, HudSeats seats)
        {
            if (model.Winner.HasValue) modal.Add(Cat(model.Winner.Value, "hud-winner"));
            modal.Add(Title(model.Winner.HasValue
                ? new HudText(GameHudTextKeys.GameOverWinner, seats.NameOf(model.Winner.Value))
                : new HudText(GameHudTextKeys.GameOverStandings)));
            var rank = 1;
            foreach (var player in model.Standings)
            {
                var row = Element("hud-standing");
                row.EnableInClassList("hud-standing--winner", model.Winner == player.Id);
                var rankLabel = new Label((rank++).ToString());
                rankLabel.AddToClassList("cm-display");
                rankLabel.AddToClassList("hud-standing__rank");
                row.Add(rankLabel);
                row.Add(Cat(player.Id));
                row.Add(TextLabel(seats.NameOf(player.Id), "hud-standing__name", "cm-display"));
                var points = _finalVictoryPoints.TryGetValue(player.Id, out var final) ? final
                    : player.Id == model.Viewer ? Math.Max(model.VictoryPoints, player.PublicVictoryPoints) : player.PublicVictoryPoints;
                row.Add(TextLabel(new HudText(CommonTextKeys.VictoryPointsShort, points), "hud-standing__points", "cm-display"));
                modal.Add(row);
            }
            var footer = Element("hud-footer");
            footer.Add(TextButton(new HudText(GameHudTextKeys.MainMenu), () => MainMenuRequested?.Invoke(), false));
            footer.Add(TextButton(new HudText(_online ? GameHudTextKeys.GameOverFindAnother : GameHudTextKeys.GameOverPlayAgain), () => RematchRequested?.Invoke(), true));
            modal.Add(footer);
        }

        // ---- modal element helpers ----

        private static void AddCats(VisualElement modal, PlayerId left, PlayerId? right)
        {
            var own = Cat(left, "hud-modal__cat");
            own.AddToClassList("hud-modal__cat--left");
            modal.Add(own);
            if (!right.HasValue) return;
            var other = Cat(right.Value, "hud-modal__cat");
            other.AddToClassList("hud-modal__cat--right");
            modal.Add(other);
        }

        private Label Title(HudText text) => TextLabel(text, "cm-title", "hud-modal__title");

        private VisualElement Side(string titleKey, VisualElement content)
        {
            var side = Element("hud-side-column");
            side.Add(TextLabel(new HudText(titleKey), "hud-side-column__title", "cm-display"));
            side.Add(content);
            return side;
        }

        private static VisualElement Sides(VisualElement left, VisualElement right)
        {
            var sides = Element("hud-sides");
            sides.Add(left);
            var swap = Glyph("glyph--swap");
            swap.AddToClassList("hud-sides__swap");
            sides.Add(swap);
            sides.Add(right);
            return sides;
        }

        private VisualElement Picks(Func<ResourceType, bool> enabled, Action<ResourceType> pick, ResourceType? selected, Func<ResourceType, string?> text)
        {
            var picks = Element("hud-picks");
            foreach (var resource in HudResources.All)
            {
                var value = resource;
                var button = Pick(resource, text(resource), () => { pick(value); RenderModal(); }, selected == resource);
                button.SetEnabled(enabled(resource));
                picks.Add(button);
            }
            return picks;
        }

        private Button Pick(ResourceType resource, string? text, Action onClick, bool selected)
        {
            var button = new Button(onClick) { tooltip = Localize(CommonTextKeys.ForResource(resource)) };
            button.AddToClassList("hud-pick");
            button.EnableInClassList(Selected, selected);
            button.Add(IconElement(CommonTextKeys.IconClass(resource), "hud-pick__icon"));
            if (text == null) return button;
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("cm-display");
            label.AddToClassList("hud-pick__text");
            button.Add(label);
            return button;
        }

        private VisualElement Stepper(int value, bool canDecrement, bool canIncrement, Action<int> change)
        {
            Button Step(string glyph, int delta, bool enabled)
            {
                var button = new Button(() => { change(delta); RenderModal(); });
                button.AddToClassList("cm-round");
                button.AddToClassList("cm-round--small");
                button.Add(Glyph(glyph));
                button.SetEnabled(enabled);
                return button;
            }
            var stepper = Element("hud-stepper");
            stepper.Add(Step("glyph--minus", -1, canDecrement));
            var label = new Label(value.ToString());
            label.AddToClassList("cm-display");
            label.AddToClassList("hud-stepper__value");
            stepper.Add(label);
            stepper.Add(Step("glyph--plus", 1, canIncrement));
            return stepper;
        }

        /// <summary>Back plus one confirming button that submits <paramref name="command"/> (disabled while it is null).</summary>
        private VisualElement Footer(Action? back, string? backKey, HudText? confirmText, GameCommand? command)
        {
            var footer = Element("hud-footer");
            if (back != null && backKey != null) footer.Add(TextButton(new HudText(backKey), back, false));
            if (confirmText == null) return footer;
            var confirm = TextButton(confirmText, () => { if (command != null) Submit(command); }, true);
            confirm.SetEnabled(command != null);
            footer.Add(confirm);
            return footer;
        }

        private Label TextLabel(HudText text, params string[] classNames)
        {
            var label = new Label();
            foreach (var className in classNames) label.AddToClassList(className);
            Bind(label, text, _modalBindings);
            return label;
        }

        private static Label Quiet(Label label)
        {
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        private Button TextButton(HudText text, Action onClick, bool primary)
        {
            var button = new Button(onClick);
            button.AddToClassList("cm-button");
            button.EnableInClassList("cm-button--primary", primary);
            Bind(button, text, _modalBindings);
            return button;
        }

        private Button Pill(HudText text, Action onClick, bool selected)
        {
            var button = new Button(onClick);
            button.AddToClassList("cm-pill");
            button.EnableInClassList("cm-button--selected", selected);
            Bind(button, text, _modalBindings);
            return button;
        }
    }
}
