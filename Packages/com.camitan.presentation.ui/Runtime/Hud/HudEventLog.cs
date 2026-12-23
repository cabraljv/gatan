#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>One game-log line: localizable text plus the seat it is about (for the color swatch).</summary>
    public sealed class HudLogEntry
    {
        public HudLogEntry(HudText text, PlayerId? player)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Player = player;
        }

        public HudText Text { get; }
        public PlayerId? Player { get; }
    }

    /// <summary>
    /// Turns domain events into localized log lines. Private information (a rival's bought card, a stolen resource
    /// between rivals) is only shown when the human is involved.
    /// </summary>
    public static class HudEventLog
    {
        public static IReadOnlyList<HudLogEntry> Describe(IReadOnlyList<GameEvent> events, HudSeats seats)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (seats == null) throw new ArgumentNullException(nameof(seats));
            var lines = new List<HudLogEntry>();
            var production = new List<ResourceProducedEvent>();
            foreach (var gameEvent in events)
            {
                if (gameEvent is ResourceProducedEvent produced)
                {
                    production.Add(produced);
                    continue;
                }
                FlushProduction(production, seats, lines);
                var line = Describe(gameEvent, seats);
                if (line != null) lines.Add(line);
            }
            FlushProduction(production, seats, lines);
            return lines;
        }

        /// <summary>Lines for longest-road / largest-guard changes between two consecutive views.</summary>
        public static IReadOnlyList<HudLogEntry> DescribeAwardChanges(GameHudModel? previous, GameHudModel current, HudSeats seats)
        {
            var lines = new List<HudLogEntry>();
            if (previous == null) return lines;
            AddAward(previous.LongestRoadHolder, current.LongestRoadHolder, GameHudTextKeys.LogLongestRoadGained, GameHudTextKeys.LogLongestRoadLost, seats, lines);
            AddAward(previous.LargestGuardHolder, current.LargestGuardHolder, GameHudTextKeys.LogLargestGuardGained, GameHudTextKeys.LogLargestGuardLost, seats, lines);
            return lines;
        }

        public static HudText Resource(ResourceType resource) => new HudText(CommonTextKeys.ForResource(resource));

        public static HudText Card(DevelopmentCardType card) => new HudText(CommonTextKeys.ForCard(card));

        public static HudText Amount(int amount, ResourceType resource) => new HudText(GameHudTextKeys.LogAmount, amount, Resource(resource));

        public static HudText[] Amounts(IEnumerable<KeyValuePair<ResourceType, int>> amounts) =>
            amounts.Where(pair => pair.Value > 0).OrderBy(pair => pair.Key).Select(pair => Amount(pair.Value, pair.Key)).ToArray();

        private static HudLogEntry? Describe(GameEvent gameEvent, HudSeats seats)
        {
            HudLogEntry Line(PlayerId player, string key, params object[] rest) =>
                new HudLogEntry(new HudText(key, new object[] { seats.NameOf(player) }.Concat(rest).ToArray()), player);

            switch (gameEvent)
            {
                case SetupSettlementPlacedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogSetupVillage);
                case SetupRoadPlacedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogSetupRoad);
                case StartingResourcesGrantedEvent e:
                    return e.Grants.Any(grant => grant.Amount > 0)
                        ? Line(e.PlayerId, GameHudTextKeys.LogStartingResources, Grants(e.Grants))
                        : null;
                case SetupCompletedEvent e: return Line(e.FirstPlayer, GameHudTextKeys.LogSetupComplete);
                case DiceRolledEvent e: return Line(e.PlayerId, GameHudTextKeys.LogDiceRolled, e.Total, e.FirstDie, e.SecondDie);
                case RoadBuiltEvent e: return Line(e.PlayerId, GameHudTextKeys.LogRoadBuilt);
                case SettlementBuiltEvent e: return Line(e.PlayerId, GameHudTextKeys.LogVillageBuilt);
                case CityBuiltEvent e: return Line(e.PlayerId, GameHudTextKeys.LogTownBuilt);
                case DevelopmentCardPurchasedEvent e:
                    return seats.IsHuman(e.PlayerId) && e.Card.HasValue
                        ? Line(e.PlayerId, GameHudTextKeys.LogCardBoughtOwn, Card(e.Card.Value))
                        : Line(e.PlayerId, GameHudTextKeys.LogCardBought);
                case DevelopmentCardPlayedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogCardPlayed, Card(e.Card));
                case MaritimeTradeCompletedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogMaritimeTrade, e.Ratio, Resource(e.Give), Resource(e.Receive));
                case ResourcesDiscardedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogDiscarded, Amounts(e.Resources));
                case BanditMovedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogBanditMoved);
                case ResourceStolenEvent e:
                    return (seats.IsHuman(e.Thief) || seats.IsHuman(e.Victim)) && e.Resource.HasValue
                        ? Line(e.Thief, GameHudTextKeys.LogStoleResource, seats.NameOf(e.Victim), Resource(e.Resource.Value))
                        : Line(e.Thief, GameHudTextKeys.LogStole, seats.NameOf(e.Victim));
                case ResourcesTakenEvent e: return Line(e.PlayerId, GameHudTextKeys.LogBountifulYear, Grants(e.Grants));
                case ResourceMonopolizedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogMonopoly, e.Amount, Resource(e.Resource));
                case RoadBuildingFinishedEvent e: return Line(e.PlayerId, GameHudTextKeys.LogRoadCrewFinished, e.RoadsPlaced);
                case DomesticTradeProposedEvent e:
                    return Line(e.Offer.Proposer, GameHudTextKeys.LogTradeProposed, e.Offer.OfferedAmount, Resource(e.Offer.OfferedResource),
                        seats.NameOf(e.Offer.Target), e.Offer.RequestedAmount, Resource(e.Offer.RequestedResource));
                case DomesticTradeResolvedEvent e:
                    return Line(e.Offer.Target, e.Accepted ? GameHudTextKeys.LogTradeAccepted : GameHudTextKeys.LogTradeDeclined);
                case OpenTradeProposedEvent e:
                    return Line(e.Offer.Proposer, GameHudTextKeys.LogOpenTradeProposed, e.Offer.OfferedAmount, Resource(e.Offer.OfferedResource),
                        e.Offer.RequestedAmount, Resource(e.Offer.RequestedResource));
                case OpenTradeAnsweredEvent e:
                    return Line(e.PlayerId, e.Accepted ? GameHudTextKeys.LogTradeAccepted : GameHudTextKeys.LogTradeDeclined);
                case OpenTradeClosedEvent e:
                    return e.Partner.HasValue ? Line(e.Proposer, GameHudTextKeys.LogOpenTradeDone, seats.NameOf(e.Partner.Value))
                        : Line(e.Proposer, e.NobodyAccepted ? GameHudTextKeys.LogOpenTradeNobody : GameHudTextKeys.LogOpenTradeWithdrawn);
                case TurnEndedEvent e: return Line(e.NextPlayer, GameHudTextKeys.LogTurnStarted);
                case GameWonEvent e: return Line(e.PlayerId, GameHudTextKeys.LogWon, e.VictoryPoints);
                default: return null;
            }
        }

        private static HudText[] Grants(IEnumerable<ResourceGrant> grants) =>
            grants.Where(grant => grant.Amount > 0)
                .GroupBy(grant => grant.Resource)
                .OrderBy(group => group.Key)
                .Select(group => Amount(group.Sum(grant => grant.Amount), group.Key))
                .ToArray();

        private static void FlushProduction(List<ResourceProducedEvent> production, HudSeats seats, List<HudLogEntry> lines)
        {
            if (production.Count == 0) return;
            foreach (var player in production.Select(e => e.PlayerId).Distinct())
            {
                var grants = production.Where(e => e.PlayerId == player).Select(e => new ResourceGrant(e.Resource, e.Amount));
                lines.Add(new HudLogEntry(new HudText(GameHudTextKeys.LogProduced, seats.NameOf(player), Grants(grants)), player));
            }
            production.Clear();
        }

        private static void AddAward(PlayerId? before, PlayerId? after, string gainedKey, string lostKey, HudSeats seats, List<HudLogEntry> lines)
        {
            if (before == after) return;
            lines.Add(after.HasValue
                ? new HudLogEntry(new HudText(gainedKey, seats.NameOf(after.Value)), after)
                : new HudLogEntry(new HudText(lostKey), null));
        }
    }
}
