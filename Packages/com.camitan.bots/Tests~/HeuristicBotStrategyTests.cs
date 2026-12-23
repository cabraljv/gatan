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
    public sealed class HeuristicBotStrategyTests
    {
        private readonly HeuristicBotStrategy _strategy = new HeuristicBotStrategy();

        [Test]
        public void SetupPlacementChoosesTheLocationWithHigherProduction()
        {
            var view = CreateView(42UL);
            var vertices = BoardTopology.Derive(view.Board.Layout).Vertices;
            var ordered = vertices.OrderByDescending(vertex => ProductionScore(view.Board, vertex))
                .ThenBy(vertex => vertex).ToArray();
            var expected = ordered[0];
            var weak = ordered[ordered.Length - 1];
            Assert.That(ProductionScore(view.Board, expected), Is.GreaterThan(ProductionScore(view.Board, weak)));
            var commands = new GameCommand[]
            {
                new PlaceSetupSettlementCommand(view.Viewer, weak),
                new PlaceSetupSettlementCommand(view.Viewer, expected)
            };

            var chosen = _strategy.Decide(view, commands, new BotContext(7UL));

            Assert.That(chosen, Is.EqualTo(commands[1]));
        }

        [Test]
        public void MainPhaseBuildsSettlementBeforeRoadOrEndingTurn()
        {
            var view = CreateView(42UL);
            var vertex = BoardTopology.Derive(view.Board.Layout).Vertices[0];
            var commands = new GameCommand[]
            {
                new EndTurnCommand(view.Viewer),
                new BuildRoadCommand(view.Viewer, new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0))),
                new BuildSettlementCommand(view.Viewer, vertex)
            };

            var chosen = _strategy.Decide(view, commands, new BotContext(12UL));

            Assert.That(chosen, Is.TypeOf<BuildSettlementCommand>());
            Assert.That(commands, Does.Contain(chosen));
        }

        [Test]
        public void TradePrefersTheMissingResourceAndMerchantPersonalityTradesMoreOften()
        {
            var view = CreateView(42UL, new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 4,
                [ResourceType.Brick] = 2,
                [ResourceType.Wool] = 0,
                [ResourceType.Grain] = 1,
                [ResourceType.Ore] = 0
            });
            var brickTrade = new MaritimeTradeCommand(view.Viewer, ResourceType.Wood, ResourceType.Brick);
            var oreTrade = new MaritimeTradeCommand(view.Viewer, ResourceType.Wood, ResourceType.Ore);
            var commands = new GameCommand[] { brickTrade, oreTrade };

            var chosen = _strategy.Decide(view, commands, new BotContext(1UL, BotPersonality.Merchant));

            Assert.That(chosen, Is.EqualTo(oreTrade));
        }

        [Test]
        public void RoadBuildingCardIsPlayedBeforeEndingTheTurn()
        {
            var view = CreateView(42UL);
            var endTurn = new EndTurnCommand(view.Viewer);
            var card = new PlayRoadBuildingCommand(view.Viewer);
            Assert.That(_strategy.Decide(view, new GameCommand[] { endTurn, card },
                new BotContext(9UL, BotPersonality.Builder)), Is.EqualTo(card));
        }

        [Test]
        public void DomesticOfferUsesOnlyTheBotsOwnHandToCompareValues()
        {
            var view = CreateView(42UL, new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 4,
                [ResourceType.Brick] = 2,
                [ResourceType.Wool] = 0,
                [ResourceType.Grain] = 1,
                [ResourceType.Ore] = 0
            });
            var goodOffer = new ProposeDomesticTradeCommand(view.Viewer, new PlayerId(1),
                ResourceType.Wood, 1, ResourceType.Wool, 1);
            var poorOffer = new ProposeDomesticTradeCommand(view.Viewer, new PlayerId(1),
                ResourceType.Wool, 2, ResourceType.Brick, 1);

            Assert.That(_strategy.Decide(view, new GameCommand[] { poorOffer, goodOffer }, new BotContext(4UL)), Is.EqualTo(goodOffer));
        }

        [Test]
        public void DomesticOfferAsksForOneMissingCardInsteadOfTheRivalsWholeHand()
        {
            var view = CreateView(42UL, new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 4,
                [ResourceType.Ore] = 0
            });
            var fair = new ProposeDomesticTradeCommand(view.Viewer, new PlayerId(1), ResourceType.Wood, 1, ResourceType.Ore, 1);
            var greedy = new ProposeDomesticTradeCommand(view.Viewer, new PlayerId(1), ResourceType.Wood, 1, ResourceType.Ore, 7);
            var harmful = new ProposeDomesticTradeCommand(view.Viewer, new PlayerId(1), ResourceType.Ore, 1, ResourceType.Wood, 1);
            var end = new EndTurnCommand(view.Viewer);

            Assert.That(_strategy.Decide(view, new GameCommand[] { greedy, fair, end }, new BotContext(4UL)), Is.EqualTo(fair));
            Assert.That(_strategy.Decide(view, new GameCommand[] { greedy, harmful, end }, new BotContext(4UL)), Is.EqualTo(end));
        }

        [Test]
        public void DomesticResponseAcceptsAUsefulOfferAndRejectsAnUnfavorableOne()
        {
            var resources = new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 0,
                [ResourceType.Brick] = 0,
                [ResourceType.Wool] = 0,
                [ResourceType.Grain] = 0,
                [ResourceType.Ore] = 5
            };
            var player = new PlayerId(1);
            var accept = new RespondDomesticTradeCommand(player, true);
            var reject = new RespondDomesticTradeCommand(player, false);
            var beneficialView = CreateView(42UL, resources,
                new DomesticTradeOffer(new PlayerId(0), player, ResourceType.Wood, 2, ResourceType.Ore, 1), player);
            var poorView = CreateView(42UL, resources,
                new DomesticTradeOffer(new PlayerId(0), player, ResourceType.Ore, 1, ResourceType.Wool, 2), player);

            Assert.That(_strategy.Decide(beneficialView, new GameCommand[] { reject, accept }, new BotContext(8UL)), Is.EqualTo(accept));
            Assert.That(_strategy.Decide(poorView, new GameCommand[] { accept, reject }, new BotContext(8UL)), Is.EqualTo(reject));
        }

        [Test]
        public void EqualScoreDecisionsAreSeededAndIgnoreCommandOrder()
        {
            var view = CreateView(42UL);
            var first = new EndTurnCommand(view.Viewer);
            var second = new EndTurnCommand(view.Viewer);
            var third = new EndTurnCommand(view.Viewer);

            var forward = _strategy.Decide(view, new GameCommand[] { first, second, third }, new BotContext(55UL));
            var reverse = _strategy.Decide(view, new GameCommand[] { third, second, first }, new BotContext(55UL));

            Assert.That(reverse, Is.EqualTo(forward));
        }

        [Test]
        public void RollIsSelectedWhenItIsTheOnlyLegalAction()
        {
            var view = CreateView(42UL);
            var roll = new RollDiceCommand(view.Viewer);

            Assert.That(_strategy.Decide(view, new GameCommand[] { roll }, new BotContext(2UL)), Is.SameAs(roll));
        }

        [Test]
        public void DiscardChoosesToGiveUpTheLeastNeededResource()
        {
            var view = CreateView(42UL, new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 5,
                [ResourceType.Brick] = 0
            });
            var valuable = new DiscardResourcesCommand(view.Viewer,
                new Dictionary<ResourceType, int> { [ResourceType.Brick] = 1 });
            var abundant = new DiscardResourcesCommand(view.Viewer,
                new Dictionary<ResourceType, int> { [ResourceType.Wood] = 1 });

            Assert.That(_strategy.Decide(view, new[] { valuable, abundant }, new BotContext(3UL)), Is.EqualTo(abundant));
        }

        [Test]
        public void KnightAndBanditActionsUseOnlyPublicBoardAndPlayerInformation()
        {
            var player = new PlayerId(0);
            var opponent = new PlayerId(1);
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 42UL);
            var highPipHex = board.Hexes.Where(hex => hex.NumberToken.HasValue).OrderByDescending(hex => PipValue(hex.NumberToken!.Value)).First();
            var target = BoardTopology.Derive(board.Layout).Vertices.First(vertex =>
                vertex.A == highPipHex.Position || vertex.B == highPipHex.Position || vertex.C == highPipHex.Position);
            var players = new[]
            {
                new PublicPlayerView(player, Array.Empty<BoardVertexId>(), Array.Empty<BoardEdgeId>(), 2),
                new PublicPlayerView(opponent, new[] { target }, Array.Empty<BoardEdgeId>(), 5)
            };
            var view = new PlayerView(player, board, GamePhase.AwaitingBanditMove, player, player, 1, 0,
                players, new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>());
            var moveBandit = new MoveBanditCommand(player, highPipHex.Position, opponent);
            var otherHex = board.Hexes.First(hex => hex.NumberToken.HasValue && hex.Position != highPipHex.Position);
            var otherMove = new MoveBanditCommand(player, otherHex.Position, null);

            Assert.That(_strategy.Decide(view, new GameCommand[] { otherMove, moveBandit }, new BotContext(1UL, BotPersonality.Warlord)),
                Is.EqualTo(moveBandit));
            Assert.That(_strategy.Decide(view, new GameCommand[] { new EndTurnCommand(player), new PlayKnightCommand(player) },
                new BotContext(1UL, BotPersonality.Warlord)), Is.TypeOf<PlayKnightCommand>());
        }

        [Test]
        public void YearOfPlentyAndMonopolyPrioritizeScarceResources()
        {
            var view = CreateView(42UL, new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = 4,
                [ResourceType.Brick] = 2,
                [ResourceType.Wool] = 0,
                [ResourceType.Grain] = 1,
                [ResourceType.Ore] = 0
            });
            var plenty = new PlayYearOfPlentyCommand(view.Viewer, ResourceType.Wool, ResourceType.Ore);
            var monopoly = new PlayMonopolyCommand(view.Viewer, ResourceType.Ore);

            Assert.That(_strategy.Decide(view, new GameCommand[]
            {
                new PlayYearOfPlentyCommand(view.Viewer, ResourceType.Wood, ResourceType.Brick), plenty
            }, new BotContext(2UL)), Is.EqualTo(plenty));
            Assert.That(_strategy.Decide(view, new GameCommand[]
            {
                new PlayMonopolyCommand(view.Viewer, ResourceType.Wood), monopoly
            }, new BotContext(2UL)), Is.EqualTo(monopoly));
        }

        [Test]
        public void DecideRejectsMissingInputAndEmptyLegalCommandLists()
        {
            var view = CreateView(42UL);
            var context = new BotContext(1UL);
            var command = new EndTurnCommand(view.Viewer);

            Assert.Throws<ArgumentNullException>(() => _strategy.Decide(null!, new[] { command }, context));
            Assert.Throws<ArgumentNullException>(() => _strategy.Decide(view, null!, context));
            Assert.Throws<ArgumentNullException>(() => _strategy.Decide(view, new[] { command }, null!));
            Assert.Throws<ArgumentException>(() => _strategy.Decide(view, Array.Empty<GameCommand>(), context));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BotContext(1UL, (BotPersonality)999));
        }

        private static PlayerView CreateView(ulong seed, IReadOnlyDictionary<ResourceType, int>? resources = null,
            DomesticTradeOffer? pendingTrade = null, PlayerId? viewer = null)
        {
            var player = viewer ?? new PlayerId(0);
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), seed);
            var phase = pendingTrade == null ? GamePhase.Setup : GamePhase.AwaitingTradeResponse;
            return new PlayerView(player, board, phase, player, player, 0, 0,
                Array.Empty<PublicPlayerView>(), resources ?? new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>(), pendingTrade);
        }

        private static int ProductionScore(BoardDefinition board, BoardVertexId vertex)
        {
            var score = 0;
            foreach (var position in new[] { vertex.A, vertex.B, vertex.C })
            {
                if (!board.Layout.Contains(position) || position == board.BanditPosition) continue;
                var token = board[position].NumberToken;
                if (token.HasValue) score += token.Value == 6 || token.Value == 8 ? 5 : token.Value == 5 || token.Value == 9 ? 4 : 1;
            }
            return score;
        }

        private static int PipValue(int number) => number == 6 || number == 8 ? 5 : number == 5 || number == 9 ? 4 : 1;
    }
}
