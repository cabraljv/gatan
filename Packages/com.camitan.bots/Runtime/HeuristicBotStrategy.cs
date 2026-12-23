using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Bots
{
    /// <summary>
    /// A fast deterministic heuristic. Each decision first picks the purchase to save for (<see cref="BotSituation"/>), then
    /// ranks only commands supplied by the engine by how they serve or spoil that plan. Negative scores lose to ending the turn.
    /// </summary>
    public sealed class HeuristicBotStrategy : IBotStrategy
    {
        private const int Never = -1000;
        private BotMap? _map;

        public GameCommand Decide(PlayerView view, IReadOnlyList<GameCommand> legalCommands, BotContext context)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (legalCommands == null) throw new ArgumentNullException(nameof(legalCommands));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (legalCommands.Count == 0) throw new ArgumentException("At least one legal command is required.", nameof(legalCommands));

            if (_map == null || !ReferenceEquals(_map.Layout, view.Board.Layout)) _map = new BotMap(view.Board.Layout);
            var situation = new BotSituation(view, _map, context.Personality);
            var scored = legalCommands.Select(command => (Command: command, Score: Score(view, situation, command, context.Personality))).ToArray();
            var bestScore = scored.Max(candidate => candidate.Score);
            var best = scored.Where(candidate => candidate.Score == bestScore).Select(candidate => candidate.Command)
                .OrderBy(GetStableKey, StringComparer.Ordinal).ToArray();
            return best[context.NextInt(best.Length)];
        }

        private static int Score(PlayerView view, BotSituation situation, GameCommand command, BotPersonality personality)
        {
            switch (command)
            {
                case PlaceSetupSettlementCommand setup: return 1000 + situation.VertexValue(setup.Vertex);
                case PlaceSetupRoadCommand setupRoad: return 100 + situation.RoadProspect(setupRoad.Edge);
                case BuildSettlementCommand settlement: return 900 + situation.VertexValue(settlement.Vertex);
                case UpgradeSettlementToCityCommand city: return 800 + situation.PipsAt(city.Vertex);
                case PlayKnightCommand _: return 760;
                case RollDiceCommand _: return 600;
                case PlayRoadBuildingCommand _: return 500;
                case BuildRoadCommand road: return ScoreRoad(view, situation, road, personality);
                case BuyDevelopmentCardCommand _: return ScoreDevelopmentCard(view, situation);
                case MaritimeTradeCommand trade: return ScoreBankTrade(situation, trade);
                case DiscardResourcesCommand discard: return ScoreDiscard(situation, discard);
                case MoveBanditCommand moveBandit: return ScoreBanditMove(view, situation, moveBandit, personality);
                case PlayYearOfPlentyCommand yearOfPlenty: return ScoreYearOfPlenty(situation, yearOfPlenty);
                case PlayMonopolyCommand monopoly: return ScoreMonopoly(situation, monopoly);
                case ProposeDomesticTradeCommand proposal: return ScoreProposal(situation, proposal, personality);
                case RespondDomesticTradeCommand response: return ScoreTradeResponse(view, situation, response, personality);
                // Only reached when a bot takes over for someone in the middle of their offer: settle with the weakest partner.
                case CloseOpenTradeCommand closing: return closing.Partner.HasValue ? 100 - situation.VictoryPointsOf(closing.Partner.Value) : 0;
                case EndTurnCommand _: return 0;
                default: return Never;
            }
        }

        private static int ScoreRoad(PlayerView view, BotSituation situation, BuildRoadCommand road, BotPersonality personality)
        {
            var prospect = situation.RoadProspect(road.Edge);
            var length = situation.LongestRoadWith(road.Edge);
            var extends = length > situation.Own.LongestRoadLength;
            if (extends && situation.TakesLongestRoad(length)) return 860;
            if (view.Phase == GamePhase.PlayingRoadBuilding) return 100 + prospect + (extends ? 30 : 0);

            var builder = personality == BotPersonality.Builder ? 60 : 0;
            if (situation.Goal == BotGoal.Road && prospect > 0) return 350 + prospect + builder;
            if (situation.RisksDiscard && (prospect > 0 || extends)) return 110 + prospect / 2 + builder;
            if (situation.Delays(view.Rules.RoadCost)) return Never;
            // Spare wood and brick: keep expanding, or keep pace in the race for the longest road.
            if (prospect > 0) return 120 + prospect / 2 + builder;
            return extends && length >= view.Rules.LongestRoadMinimum - 1 ? 90 + builder : Never;
        }

        private static int ScoreDevelopmentCard(PlayerView view, BotSituation situation)
        {
            if (situation.Goal == BotGoal.DevelopmentCard || !situation.Delays(view.Rules.DevelopmentCardCost)) return 320;
            return situation.RisksDiscard ? 100 : Never;
        }

        private static int ScoreBankTrade(BotSituation situation, MaritimeTradeCommand trade)
        {
            var ratio = situation.BankRatio(trade.Give);
            var preference = ResourceValue(situation, trade.Receive) - ResourceValue(situation, trade.Give);
            if (!situation.IsSurplus(trade.Give, ratio)) return Never + preference;
            if (!situation.IsSurplus(trade.Receive, 0)) return 640 + situation.Count(trade.Give) - ratio * 5;
            return situation.RisksDiscard ? 60 + preference / 4 : Never + preference;
        }

        private static int ScoreDiscard(BotSituation situation, DiscardResourcesCommand discard)
        {
            var loss = 0;
            foreach (var pair in discard.Resources)
                for (var given = 1; given <= pair.Value; given++)
                    loss += situation.IsSurplus(pair.Key, given) ? ResourceValue(situation.Count(pair.Key) - given) : 200;
            return -loss;
        }

        private static int ScoreYearOfPlenty(BotSituation situation, PlayYearOfPlentyCommand card)
        {
            var before = situation.Missing();
            var after = situation.Missing(resource => (resource == card.First ? 1 : 0) + (resource == card.Second ? 1 : 0));
            return before > 0 && after == 0 ? 740 : Never + (before - after) * 10;
        }

        private static int ScoreMonopoly(BotSituation situation, PlayMonopolyCommand card)
        {
            var expected = situation.Rivals.Sum(rival => situation.ExpectedCards(rival, card.Resource));
            var needed = situation.GoalCost[card.Resource] - situation.Count(card.Resource);
            if (expected >= 4 || needed > 0 && expected >= needed + 1) return 700 + expected * 5 + Math.Max(0, needed) * 5;
            return Never + ResourceValue(situation, card.Resource);
        }

        private static int ScoreProposal(BotSituation situation, ProposeDomesticTradeCommand proposal, BotPersonality personality)
        {
            // Rival hands are secret: ask one useful card of someone who produces it, paying only with spare cards.
            if (proposal.RequestedAmount != 1 || proposal.OfferedAmount != 1 || situation.IsAboutToWin(proposal.Target)) return Never;
            var rival = situation.Rivals.FirstOrDefault(player => player.Id == proposal.Target);
            var likelihood = rival == null ? 1 : situation.ExpectedCards(rival, proposal.RequestedResource);
            if (likelihood == 0 || !situation.IsSurplus(proposal.OfferedResource, 1)) return Never;
            var spare = situation.Count(proposal.OfferedResource) - situation.GoalCost[proposal.OfferedResource];
            var points = situation.VictoryPointsOf(proposal.Target);
            if (!situation.IsSurplus(proposal.RequestedResource, 0)) return 680 + Math.Min(3, likelihood) * 10 + spare * 3 - points * 2;
            var diversifies = situation.Count(proposal.RequestedResource) == 0 && spare >= 2;
            return personality == BotPersonality.Merchant && diversifies ? 200 + likelihood * 10 + spare * 3 - points * 2 : Never;
        }

        private static int ScoreTradeResponse(PlayerView view, BotSituation situation, RespondDomesticTradeCommand response, BotPersonality personality)
        {
            var offer = view.PendingDomesticTrade;
            var accept = offer != null && offer.Target == view.Viewer && AcceptsOffer(situation, offer, personality);
            return response.Accept == accept ? 100 : -100;
        }

        private static bool AcceptsOffer(BotSituation situation, DomesticTradeOffer offer, BotPersonality personality)
        {
            if (offer.RequestedAmount > offer.OfferedAmount || situation.IsAboutToWin(offer.Proposer)) return false;
            if (situation.Count(offer.RequestedResource) < offer.RequestedAmount) return false;
            var before = situation.Missing();
            var after = situation.Missing(resource =>
                (resource == offer.OfferedResource ? offer.OfferedAmount : 0) - (resource == offer.RequestedResource ? offer.RequestedAmount : 0));
            if (after != before) return after < before;
            if (offer.OfferedAmount > offer.RequestedAmount) return true;
            // Neither card serves the plan right now: swap a plentiful card for a scarce one.
            var gain = ResourceValue(situation, offer.OfferedResource) - ResourceValue(situation.Count(offer.RequestedResource) - offer.RequestedAmount);
            return gain >= (personality == BotPersonality.Merchant ? 25 : 35);
        }

        private static int ScoreBanditMove(PlayerView view, BotSituation situation, MoveBanditCommand move, BotPersonality personality)
        {
            var pips = situation.PipsAt(move.Target);
            int Presence(PublicPlayerView player) => player.Settlements.Count(vertex => BotSituation.Touches(vertex, move.Target)) +
                2 * player.Cities.Count(vertex => BotSituation.Touches(vertex, move.Target));
            var score = -Presence(situation.Own) * pips * 14;
            foreach (var rival in situation.Rivals) score += Presence(rival) * pips * Threat(view, situation, rival);
            if (move.Victim.HasValue)
            {
                var victim = situation.Rivals.FirstOrDefault(player => player.Id == move.Victim.Value);
                var steal = 10 + (victim == null ? 0 : Threat(view, situation, victim) * 2 + Math.Min(7, victim.HandSize));
                score += personality == BotPersonality.Warlord ? steal * 2 : steal;
            }
            return score;
        }

        private static int Threat(PlayerView view, BotSituation situation, PublicPlayerView rival)
        {
            var points = rival.PublicVictoryPoints;
            return 2 + points + (situation.IsAboutToWin(rival.Id) ? view.Rules.VictoryPointTarget : 0);
        }

        private static int ResourceValue(BotSituation situation, ResourceType resource) => ResourceValue(situation.Count(resource));

        /// <summary>Worth of one more card of a resource when already holding <paramref name="count"/>.</summary>
        private static int ResourceValue(int count)
        {
            if (count == 0) return 120;
            if (count == 1) return 80;
            if (count == 2) return 45;
            if (count == 3) return 20;
            return 5;
        }

        private static string GetStableKey(GameCommand command)
        {
            var prefix = command.GetType().Name + ":" + command.PlayerId.Value.ToString(CultureInfo.InvariantCulture);
            if (command is PlaceSetupSettlementCommand setupSettlement)
                return prefix + VertexKey(setupSettlement.Vertex);
            if (command is BuildSettlementCommand settlement) return prefix + VertexKey(settlement.Vertex);
            if (command is UpgradeSettlementToCityCommand city) return prefix + VertexKey(city.Vertex);
            if (command is PlaceSetupRoadCommand setupRoad) return prefix + EdgeKey(setupRoad.Edge);
            if (command is BuildRoadCommand road) return prefix + EdgeKey(road.Edge);
            if (command is MaritimeTradeCommand trade)
                return prefix + ":" + ((int)trade.Give).ToString(CultureInfo.InvariantCulture) + ":" + ((int)trade.Receive).ToString(CultureInfo.InvariantCulture);
            if (command is DiscardResourcesCommand discard)
                return prefix + string.Concat(discard.Resources.OrderBy(pair => pair.Key)
                    .Select(pair => ":" + ((int)pair.Key).ToString(CultureInfo.InvariantCulture) + "=" + pair.Value.ToString(CultureInfo.InvariantCulture)));
            if (command is MoveBanditCommand moveBandit)
                return prefix + ":" + Coord(moveBandit.Target) + ":" + (moveBandit.Victim?.Value.ToString(CultureInfo.InvariantCulture) ?? "none");
            if (command is PlayYearOfPlentyCommand yearOfPlenty)
                return prefix + ":" + ((int)yearOfPlenty.First).ToString(CultureInfo.InvariantCulture) + ":" + ((int)yearOfPlenty.Second).ToString(CultureInfo.InvariantCulture);
            if (command is PlayMonopolyCommand monopoly)
                return prefix + ":" + ((int)monopoly.Resource).ToString(CultureInfo.InvariantCulture);
            if (command is ProposeDomesticTradeCommand proposal)
                return prefix + ":" + proposal.Target.Value.ToString(CultureInfo.InvariantCulture) + ":" +
                       ((int)proposal.OfferedResource).ToString(CultureInfo.InvariantCulture) + "=" + proposal.OfferedAmount.ToString(CultureInfo.InvariantCulture) + ":" +
                       ((int)proposal.RequestedResource).ToString(CultureInfo.InvariantCulture) + "=" + proposal.RequestedAmount.ToString(CultureInfo.InvariantCulture);
            if (command is CloseOpenTradeCommand closing)
                return prefix + ":" + (closing.Partner?.Value.ToString(CultureInfo.InvariantCulture) ?? "none");
            if (command is RespondDomesticTradeCommand response)
                return prefix + ":" + (response.Accept ? "accept" : "reject");
            return prefix;
        }

        private static string VertexKey(BoardVertexId vertex) => ":" + Coord(vertex.A) + Coord(vertex.B) + Coord(vertex.C);
        private static string EdgeKey(BoardEdgeId edge) => ":" + Coord(edge.A) + Coord(edge.B);
        private static string Coord(AxialCoord coordinate) =>
            ":" + coordinate.Q.ToString(CultureInfo.InvariantCulture) + "," + coordinate.R.ToString(CultureInfo.InvariantCulture);
    }
}
