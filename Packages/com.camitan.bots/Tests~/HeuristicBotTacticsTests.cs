using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Bots;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;

namespace Camitan.Bots.Tests
{
    /// <summary>Tactical puzzles: one clear mistake to avoid or plan to follow per test.</summary>
    public sealed class HeuristicBotTacticsTests
    {
        private static readonly PlayerId Me = new PlayerId(0);
        private static readonly PlayerId Rival = new PlayerId(1);
        private static readonly PlayerId Leader = new PlayerId(2);
        private static readonly BoardDefinition Board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 42UL);
        private static readonly BoardTopology Topology = BoardTopology.Derive(Board.Layout);
        private readonly HeuristicBotStrategy _strategy = new HeuristicBotStrategy();

        [Test]
        public void TradeResponse_NeverGivesMoreCardsThanItReceives()
        {
            var offer = new DomesticTradeOffer(Rival, Me, ResourceType.Wood, 1, ResourceType.Ore, 4);
            Assert.That(Respond(offer, Hand(ore: 9)), Is.False);
        }

        [Test]
        public void TradeResponse_AcceptsAMissingCardForASurplusOne()
        {
            var offer = new DomesticTradeOffer(Rival, Me, ResourceType.Grain, 1, ResourceType.Ore, 1);
            Assert.That(Respond(offer, Hand(ore: 5, grain: 1)), Is.True);
        }

        [Test]
        public void TradeResponse_SwapsAPlentifulCardForAScarceOneOutsideThePlan()
        {
            var offer = new DomesticTradeOffer(Rival, Me, ResourceType.Brick, 1, ResourceType.Wool, 1);
            Assert.That(Respond(offer, Hand(ore: 3, grain: 1, wool: 4)), Is.True);
            Assert.That(Respond(offer, Hand(ore: 3, grain: 1, wool: 1)), Is.False, "An even swap gains nothing.");
        }

        [Test]
        public void TradeResponse_KeepsCardsThePlanNeeds()
        {
            var offer = new DomesticTradeOffer(Rival, Me, ResourceType.Wood, 1, ResourceType.Ore, 1);
            Assert.That(Respond(offer, Hand(ore: 3, grain: 1)), Is.False, "The town needs all three ore.");
        }

        [Test]
        public void Trades_RefuseAPlayerAboutToWin()
        {
            var offer = new DomesticTradeOffer(Leader, Me, ResourceType.Grain, 2, ResourceType.Ore, 1);
            Assert.That(Respond(offer, Hand(ore: 5, grain: 1), leaderPoints: 8), Is.False);

            var view = View(GamePhase.Main, Hand(ore: 5, grain: 1), leaderPoints: 8);
            var toLeader = new ProposeDomesticTradeCommand(Me, Leader, ResourceType.Ore, 1, ResourceType.Grain, 1);
            Assert.That(Decide(view, toLeader, new EndTurnCommand(Me)), Is.TypeOf<EndTurnCommand>());
        }

        [Test]
        public void Bandit_HitsARivalTownAndSparesOwnTown()
        {
            var own = VertexAt(0);
            var rival = Topology.Vertices.First(vertex => Pips(vertex) >= 10 && !Hexes(vertex).Intersect(Hexes(own)).Any());
            var view = View(GamePhase.AwaitingBanditMove, Hand(), ownCities: new[] { own }, rivalCities: new[] { rival });
            var moves = Board.Hexes.Where(hex => hex.Position != Board.BanditPosition).Select(hex => (GameCommand)new MoveBanditCommand(Me, hex.Position,
                Hexes(rival).Contains(hex.Position) ? Rival : (PlayerId?)null)).ToArray();

            var chosen = (MoveBanditCommand)Decide(view, moves);

            Assert.That(Hexes(rival), Does.Contain(chosen.Target));
            Assert.That(chosen.Victim, Is.EqualTo(Rival));
        }

        [Test]
        public void Bandit_PrefersTheLeaderOverAnEquallyPlacedRival()
        {
            var shared = Board.Hexes.First(hex => hex.NumberToken == 6).Position;
            var spots = Topology.Vertices.Where(vertex => Hexes(vertex).Contains(shared)).ToArray();
            var view = View(GamePhase.AwaitingBanditMove, Hand(), rivalSettlements: new[] { spots[0] }, leaderSettlements: new[] { spots[3] }, leaderPoints: 8);
            var onRival = new MoveBanditCommand(Me, shared, Rival);
            var onLeader = new MoveBanditCommand(Me, shared, Leader);

            Assert.That(Decide(view, onRival, onLeader), Is.EqualTo(onLeader));
        }

        [Test]
        public void Roads_AreNotBuiltWhileAVillageSpotIsOpen()
        {
            var (settlement, roads, _) = OpenSpot();
            var view = View(GamePhase.Main, Hand(wood: 1, brick: 1, wool: 1), ownSettlements: new[] { settlement }, ownRoads: roads);
            var road = new BuildRoadCommand(Me, NextRoad(roads));

            Assert.That(Decide(view, road, new EndTurnCommand(Me)), Is.TypeOf<EndTurnCommand>());
        }

        [Test]
        public void Roads_HeadForTheBestReachableVillageSpot()
        {
            var settlement = VertexAt(0);
            var options = Topology.Edges.Where(edge => edge.FirstVertex == settlement || edge.SecondVertex == settlement).ToArray();
            var view = View(GamePhase.Setup, Hand(), ownSettlements: new[] { settlement });
            var chosen = (PlaceSetupRoadCommand)Decide(view, options.Select(edge => (GameCommand)new PlaceSetupRoadCommand(Me, edge.Id)).ToArray());

            int BestBeyond(BoardEdge edge)
            {
                var end = edge.FirstVertex == settlement ? edge.SecondVertex : edge.FirstVertex;
                return Neighbours(end).Where(vertex => vertex != settlement).Max(Pips);
            }
            var best = options.Max(BestBeyond);
            Assert.That(BestBeyond(options.Single(edge => edge.Id == chosen.Edge)), Is.GreaterThanOrEqualTo(best - 1));
        }

        [Test]
        public void Roads_AttractBuildersMoreThanOtherPersonalities()
        {
            var settlement = VertexAt(0);
            var view = View(GamePhase.Main, Hand(wood: 1, brick: 1, wool: 1, grain: 1, ore: 1), ownSettlements: new[] { settlement });
            var options = Topology.Edges.Where(edge => edge.FirstVertex == settlement || edge.SecondVertex == settlement)
                .Select(edge => (GameCommand)new BuildRoadCommand(Me, edge.Id))
                .Append(new BuyDevelopmentCardCommand(Me)).Append(new EndTurnCommand(Me)).ToArray();

            Assert.That(_strategy.Decide(view, options, new BotContext(3UL, BotPersonality.Builder)), Is.TypeOf<BuildRoadCommand>());
            Assert.That(_strategy.Decide(view, options, new BotContext(3UL, BotPersonality.Warlord)), Is.TypeOf<BuyDevelopmentCardCommand>());
        }

        [Test]
        public void Roads_TakeTheLongestRoadWhenOneSegmentIsMissing()
        {
            var path = Path(5);
            var view = View(GamePhase.Main, Hand(wood: 1, brick: 1), ownSettlements: new[] { path.Start }, ownRoads: path.Edges.Take(4).ToArray());
            var extend = new BuildRoadCommand(Me, path.Edges[4]);

            Assert.That(Decide(view, extend, new BuyDevelopmentCardCommand(Me), new EndTurnCommand(Me)), Is.EqualTo(extend));
        }

        [Test]
        public void BankTrade_IsRefusedWhenItSpoilsThePlan()
        {
            var view = View(GamePhase.Main, Hand(ore: 4, grain: 1), ownSettlements: new[] { VertexAt(0) });
            var spoil = new MaritimeTradeCommand(Me, ResourceType.Ore, ResourceType.Wood);

            Assert.That(Decide(view, spoil, new EndTurnCommand(Me)), Is.TypeOf<EndTurnCommand>());
        }

        [Test]
        public void BankTrade_CompletesThePlanFromSurplus()
        {
            var view = View(GamePhase.Main, Hand(wood: 4, ore: 3, grain: 1), ownSettlements: new[] { VertexAt(0) });
            var complete = new MaritimeTradeCommand(Me, ResourceType.Wood, ResourceType.Grain);
            var other = new MaritimeTradeCommand(Me, ResourceType.Wood, ResourceType.Brick);

            Assert.That(Decide(view, other, complete, new EndTurnCommand(Me)), Is.EqualTo(complete));
        }

        [Test]
        public void DevelopmentCard_DoesNotDelayATownWhoseLastCardComesSoon()
        {
            int GrainPips(BoardVertexId vertex) => Hexes(vertex).Where(hex => Board[hex].Terrain == Terrain.Fields)
                .Sum(hex => 6 - Math.Abs(7 - Board[hex].NumberToken!.Value));
            var grainVillage = Topology.Vertices.OrderByDescending(GrainPips).ThenBy(vertex => vertex).First();
            var view = View(GamePhase.Main, Hand(ore: 3, grain: 1, wool: 1), ownSettlements: new[] { grainVillage });
            Assert.That(Decide(view, new BuyDevelopmentCardCommand(Me), new EndTurnCommand(Me)), Is.TypeOf<EndTurnCommand>());
        }

        [Test]
        public void DevelopmentCard_IsBoughtRatherThanRiskingADiscard()
        {
            var view = View(GamePhase.Main, Hand(ore: 2, grain: 1, wool: 6), ownSettlements: new[] { VertexAt(0) });
            Assert.That(Decide(view, new BuyDevelopmentCardCommand(Me), new EndTurnCommand(Me)), Is.TypeOf<BuyDevelopmentCardCommand>());
        }

        [Test]
        public void Discard_KeepsTheCardsOfTheCurrentPlan()
        {
            var view = View(GamePhase.Discarding, Hand(wood: 4, ore: 3, grain: 1), ownSettlements: new[] { VertexAt(0) });
            var wood = new DiscardResourcesCommand(Me, new Dictionary<ResourceType, int> { [ResourceType.Wood] = 4 });
            var mixed = new DiscardResourcesCommand(Me, new Dictionary<ResourceType, int> { [ResourceType.Wood] = 2, [ResourceType.Ore] = 2 });

            Assert.That(Decide(view, mixed, wood), Is.EqualTo(wood));
        }

        [Test]
        public void BountifulYear_WaitsUntilItPaysForSomething()
        {
            var settlement = new[] { VertexAt(0) };
            var oreGrain = new PlayYearOfPlentyCommand(Me, ResourceType.Grain, ResourceType.Ore);
            Assert.That(Decide(View(GamePhase.Main, Hand(ore: 2, grain: 1), ownSettlements: settlement), oreGrain, new EndTurnCommand(Me)), Is.EqualTo(oreGrain));
            Assert.That(Decide(View(GamePhase.Main, Hand(), ownSettlements: settlement), oreGrain, new EndTurnCommand(Me)), Is.TypeOf<EndTurnCommand>());
        }

        private bool Respond(DomesticTradeOffer offer, Dictionary<ResourceType, int> hand, int leaderPoints = 3)
        {
            var view = View(GamePhase.AwaitingTradeResponse, hand, ownSettlements: new[] { VertexAt(0) }, leaderPoints: leaderPoints, offer: offer);
            return ((RespondDomesticTradeCommand)Decide(view, new RespondDomesticTradeCommand(Me, false), new RespondDomesticTradeCommand(Me, true))).Accept;
        }

        private GameCommand Decide(PlayerView view, params GameCommand[] legal) => _strategy.Decide(view, legal, new BotContext(3UL));

        private static PlayerView View(GamePhase phase, IReadOnlyDictionary<ResourceType, int> hand,
            BoardVertexId[]? ownSettlements = null, BoardVertexId[]? ownCities = null, BoardEdgeId[]? ownRoads = null,
            BoardVertexId[]? rivalSettlements = null, BoardVertexId[]? rivalCities = null, BoardVertexId[]? leaderSettlements = null,
            int leaderPoints = 3, DomesticTradeOffer? offer = null)
        {
            var none = Array.Empty<BoardVertexId>();
            var noRoads = Array.Empty<BoardEdgeId>();
            var players = new[]
            {
                new PublicPlayerView(Me, ownSettlements ?? none, ownRoads ?? noRoads, hand.Values.Sum(), ownCities, 2, (ownRoads ?? noRoads).Length),
                new PublicPlayerView(Rival, rivalSettlements ?? none, noRoads, 4, rivalCities, 3),
                new PublicPlayerView(Leader, leaderSettlements ?? none, noRoads, 4, none, leaderPoints)
            };
            var bank = ((ResourceType[])Enum.GetValues(typeof(ResourceType))).ToDictionary(resource => resource, _ => 10);
            return new PlayerView(Me, Board, phase, Me, offer?.Proposer ?? Me, 1, 0, players, hand, bank, offer, Board.BanditPosition, victoryPoints: 2);
        }

        private static Dictionary<ResourceType, int> Hand(int wood = 0, int brick = 0, int wool = 0, int grain = 0, int ore = 0) =>
            new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = wood, [ResourceType.Brick] = brick, [ResourceType.Wool] = wool,
                [ResourceType.Grain] = grain, [ResourceType.Ore] = ore
            };

        private static IEnumerable<AxialCoord> Hexes(BoardVertexId vertex) =>
            new[] { vertex.A, vertex.B, vertex.C }.Where(Board.Layout.Contains);

        private static int Pips(BoardVertexId vertex) => Hexes(vertex).Sum(hex =>
            Board[hex].NumberToken.HasValue ? 6 - Math.Abs(7 - Board[hex].NumberToken!.Value) : 0);

        private static BoardVertexId VertexAt(int rank) => Topology.Vertices.OrderByDescending(Pips).ThenBy(vertex => vertex).ElementAt(rank);

        private static IEnumerable<BoardVertexId> Neighbours(BoardVertexId vertex) => Topology.Edges
            .Where(edge => edge.FirstVertex == vertex || edge.SecondVertex == vertex)
            .Select(edge => edge.FirstVertex == vertex ? edge.SecondVertex : edge.FirstVertex);

        private static (BoardVertexId Start, BoardEdgeId[] Edges) Path(int length)
        {
            var start = VertexAt(0);
            var visited = new List<BoardVertexId> { start };
            var edges = new List<BoardEdgeId>();
            while (edges.Count < length)
            {
                var from = visited[visited.Count - 1];
                var edge = Topology.Edges.First(candidate =>
                    candidate.FirstVertex == from && !visited.Contains(candidate.SecondVertex) ||
                    candidate.SecondVertex == from && !visited.Contains(candidate.FirstVertex));
                edges.Add(edge.Id);
                visited.Add(edge.FirstVertex == from ? edge.SecondVertex : edge.FirstVertex);
            }
            return (start, edges.ToArray());
        }

        private static (BoardVertexId Settlement, BoardEdgeId[] Roads, int Length) OpenSpot()
        {
            var (start, edges) = Path(2);
            return (start, edges, edges.Length);
        }

        private static BoardEdgeId NextRoad(BoardEdgeId[] roads) => Path(roads.Length + 1).Edges[roads.Length];
    }
}
