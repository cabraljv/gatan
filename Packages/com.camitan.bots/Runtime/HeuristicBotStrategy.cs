using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Bots
{
    /// <summary>A fast deterministic heuristic that ranks only commands supplied by the engine.</summary>
    public sealed class HeuristicBotStrategy : IBotStrategy
    {
        public GameCommand Decide(PlayerView view, IReadOnlyList<GameCommand> legalCommands, BotContext context)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (legalCommands == null) throw new ArgumentNullException(nameof(legalCommands));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (legalCommands.Count == 0) throw new ArgumentException("At least one legal command is required.", nameof(legalCommands));

            var candidates = legalCommands
                .Select(command => new Candidate(command, Score(view, command, context.Personality), GetStableKey(command)))
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.StableKey, StringComparer.Ordinal)
                .ToArray();
            var bestScore = candidates[0].Score;
            var tieCount = 1;
            while (tieCount < candidates.Length && candidates[tieCount].Score == bestScore) tieCount++;
            return candidates[context.NextInt(tieCount)].Command;
        }

        private static int Score(PlayerView view, GameCommand command, BotPersonality personality)
        {
            if (command is PlaceSetupSettlementCommand setupSettlement)
                return 1000 + ScoreVertex(view, setupSettlement.Vertex);
            if (command is BuildSettlementCommand settlement)
                return 700 + ScoreVertex(view, settlement.Vertex);
            if (command is UpgradeSettlementToCityCommand city)
                return 800 + ScoreVertex(view, city.Vertex) * 2;
            if (command is BuildRoadCommand) return 350 + (personality == BotPersonality.Builder ? 100 : 0);
            if (command is PlaceSetupRoadCommand) return 100;
            if (command is RollDiceCommand) return 600;
            if (command is BuyDevelopmentCardCommand) return 320;
            if (command is MaritimeTradeCommand trade)
                return ScoreTrade(view, trade, personality);
            if (command is DiscardResourcesCommand discard)
                return ScoreDiscard(view, discard);
            if (command is MoveBanditCommand moveBandit)
                return ScoreBanditMove(view, moveBandit, personality);
            if (command is PlayKnightCommand) return 760 + (personality == BotPersonality.Warlord ? 100 : 0);
            if (command is PlayRoadBuildingCommand)
                return 500 + (personality == BotPersonality.Builder ? 100 : 0);
            if (command is PlayYearOfPlentyCommand yearOfPlenty)
                return 650 + ResourceValue(view, yearOfPlenty.First) + ResourceValue(view, yearOfPlenty.Second);
            if (command is PlayMonopolyCommand monopoly)
                return 500 + ResourceValue(view, monopoly.Resource);
            if (command is ProposeDomesticTradeCommand proposal)
                return ScoreProposal(view, proposal, personality);
            if (command is RespondDomesticTradeCommand response)
                return ScoreTradeResponse(view, response);
            if (command is EndTurnCommand) return 0;
            return -100;
        }

        private static int ScoreVertex(PlayerView view, BoardVertexId vertex)
        {
            var pipsByResource = new Dictionary<ResourceType, int>();
            AddAdjacentHex(view, vertex.A, pipsByResource);
            AddAdjacentHex(view, vertex.B, pipsByResource);
            AddAdjacentHex(view, vertex.C, pipsByResource);
            var diversity = pipsByResource.Count;
            var pips = pipsByResource.Values.Sum();
            var harborBonus = HasHarborAccess(view, vertex) ? 20 : 0;
            return pips * 10 + diversity * 15 + harborBonus;
        }

        private static void AddAdjacentHex(PlayerView view, AxialCoord position, IDictionary<ResourceType, int> pipsByResource)
        {
            if (!view.Board.Layout.Contains(position) || position == view.Board.BanditPosition) return;
            var hex = view.Board[position];
            if (!hex.NumberToken.HasValue) return;
            var resource = ResourceFor(hex.Terrain);
            pipsByResource.TryGetValue(resource, out var current);
            pipsByResource[resource] = current + PipValue(hex.NumberToken.Value);
        }

        private static bool HasHarborAccess(PlayerView view, BoardVertexId vertex)
        {
            var harborSlots = new HashSet<BoardEdgeId>(view.Board.Harbors.Select(harbor => harbor.Slot));
            return BoardTopology.Derive(view.Board.Layout).Edges.Any(edge =>
                harborSlots.Contains(edge.Id) && (edge.FirstVertex == vertex || edge.SecondVertex == vertex));
        }

        private static int ScoreTrade(PlayerView view, MaritimeTradeCommand trade, BotPersonality personality)
        {
            var score = 100 + ResourceValue(view, trade.Receive) - ResourceValue(view, trade.Give);
            return score + (personality == BotPersonality.Merchant ? 80 : 0);
        }

        private static int ScoreDiscard(PlayerView view, DiscardResourcesCommand discard)
        {
            var loss = discard.Resources.Sum(pair => ResourceValue(view, pair.Key) * pair.Value);
            return 1000 - loss;
        }

        private static int ScoreProposal(PlayerView view, ProposeDomesticTradeCommand proposal, BotPersonality personality)
        {
            var value = ResourceValue(view, proposal.RequestedResource) * proposal.RequestedAmount -
                        ResourceValue(view, proposal.OfferedResource) * proposal.OfferedAmount;
            return 250 + value + (personality == BotPersonality.Merchant ? 80 : 0);
        }

        private static int ScoreTradeResponse(PlayerView view, RespondDomesticTradeCommand response)
        {
            var offer = view.PendingDomesticTrade;
            if (offer == null || offer.Target != view.Viewer) return response.Accept ? -100 : 100;
            var value = ResourceValue(view, offer.OfferedResource) * offer.OfferedAmount -
                        ResourceValue(view, offer.RequestedResource) * offer.RequestedAmount;
            if (response.Accept) return value > 0 ? 700 + value : -500 + value;
            return value <= 0 ? 700 : 100;
        }

        private static int ScoreBanditMove(PlayerView view, MoveBanditCommand move, BotPersonality personality)
        {
            var target = view.Board[move.Target];
            var score = target.NumberToken.HasValue ? PipValue(target.NumberToken.Value) * 25 : 0;
            var own = view.Players.FirstOrDefault(player => player.Id == view.Viewer);
            foreach (var player in view.Players)
            {
                var adjacent = player.Settlements.Count(vertex => vertex.A == move.Target || vertex.B == move.Target || vertex.C == move.Target);
                if (player.Id == view.Viewer) score -= adjacent * 50;
                else score += adjacent * (20 + player.HandSize * 5);
            }
            if (move.Victim.HasValue && move.Victim.Value != view.Viewer) score += 15;
            if (own == null) score -= 100;
            if (personality == BotPersonality.Warlord) score += 50;
            return 500 + score;
        }

        private static int ResourceValue(PlayerView view, ResourceType resource)
        {
            var count = view.OwnResources.TryGetValue(resource, out var amount) ? amount : 0;
            if (count == 0) return 120;
            if (count == 1) return 80;
            if (count == 2) return 45;
            if (count == 3) return 20;
            return 5;
        }

        private static ResourceType ResourceFor(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Forest: return ResourceType.Wood;
                case Terrain.Pasture: return ResourceType.Wool;
                case Terrain.Fields: return ResourceType.Grain;
                case Terrain.Hills: return ResourceType.Brick;
                case Terrain.Mountains: return ResourceType.Ore;
                default: throw new ArgumentOutOfRangeException(nameof(terrain));
            }
        }

        private static int PipValue(int number)
        {
            switch (number)
            {
                case 6:
                case 8: return 5;
                case 5:
                case 9: return 4;
                case 4:
                case 10: return 3;
                case 3:
                case 11: return 2;
                case 2:
                case 12: return 1;
                default: return 0;
            }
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
            if (command is RespondDomesticTradeCommand response)
                return prefix + ":" + (response.Accept ? "accept" : "reject");
            return prefix;
        }

        private static string VertexKey(BoardVertexId vertex) => ":" + Coord(vertex.A) + Coord(vertex.B) + Coord(vertex.C);
        private static string EdgeKey(BoardEdgeId edge) => ":" + Coord(edge.A) + Coord(edge.B);
        private static string Coord(AxialCoord coordinate) =>
            ":" + coordinate.Q.ToString(CultureInfo.InvariantCulture) + "," + coordinate.R.ToString(CultureInfo.InvariantCulture);

        private sealed class Candidate
        {
            public Candidate(GameCommand command, int score, string stableKey)
            { Command = command; Score = score; StableKey = stableKey; }

            public GameCommand Command { get; }
            public int Score { get; }
            public string StableKey { get; }
        }
    }
}
