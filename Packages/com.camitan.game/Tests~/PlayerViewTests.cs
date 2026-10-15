using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;

namespace Camitan.Game.Tests
{
    public sealed class PlayerViewTests
    {
        [Test]
        public void PlayerViewCopiesCollectionsAndExposesPlayerScopedData()
        {
            var player = new PlayerId(0);
            var vertex = new BoardVertexId(new AxialCoord(0, 0), new AxialCoord(1, 0), new AxialCoord(0, 1));
            var edge = new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0));
            var settlements = new List<BoardVertexId> { vertex };
            var cities = new List<BoardVertexId> { vertex };
            var roads = new List<BoardEdgeId> { edge };
            var publicPlayers = new List<PublicPlayerView> { new PublicPlayerView(player, settlements, roads, 2, cities, 5, 3, 1) };
            var resources = new Dictionary<ResourceType, int> { [ResourceType.Wood] = 2 };
            var bank = new Dictionary<ResourceType, int> { [ResourceType.Brick] = 19 };
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 10UL);

            var view = new PlayerView(player, board, GamePhase.Main, player, player, 1, 2,
                publicPlayers, resources, bank, null, new AxialCoord(1, -1), player, player, player, 7);
            settlements.Clear();
            cities.Clear();
            roads.Clear();
            publicPlayers.Clear();
            resources[ResourceType.Wood] = 0;
            bank[ResourceType.Brick] = 0;

            Assert.That(view.Viewer, Is.EqualTo(player));
            Assert.That(view.Board, Is.SameAs(board));
            Assert.That(view.Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(view.CurrentPlayerId, Is.EqualTo(player));
            Assert.That(view.ActivePlayerId, Is.EqualTo(player));
            Assert.That(view.SetupRound, Is.EqualTo(1));
            Assert.That(view.SetupSeatIndex, Is.EqualTo(2));
            Assert.That(view.BanditPosition, Is.EqualTo(new AxialCoord(1, -1)));
            Assert.That(view.LongestRoadHolder, Is.EqualTo(player));
            Assert.That(view.LargestArmyHolder, Is.EqualTo(player));
            Assert.That(view.Winner, Is.EqualTo(player));
            Assert.That(view.VictoryPoints, Is.EqualTo(7));
            Assert.That(view.Players, Has.Count.EqualTo(1));
            Assert.That(view.Players[0].Settlements, Has.Count.EqualTo(1));
            Assert.That(view.Players[0].Cities, Has.Count.EqualTo(1));
            Assert.That(view.Players[0].Roads, Has.Count.EqualTo(1));
            Assert.That(view.Players[0].HandSize, Is.EqualTo(2));
            Assert.That(view.Players[0].PublicVictoryPoints, Is.EqualTo(5));
            Assert.That(view.Players[0].LongestRoadLength, Is.EqualTo(3));
            Assert.That(view.Players[0].PlayedKnightCount, Is.EqualTo(1));
            Assert.That(view.OwnResources[ResourceType.Wood], Is.EqualTo(2));
            Assert.That(view.BankCards[ResourceType.Brick], Is.EqualTo(19));
            Assert.Throws<System.NotSupportedException>(() => ((IDictionary<ResourceType, int>)view.OwnResources)[ResourceType.Wood] = 5);
            Assert.Throws<System.NotSupportedException>(() => ((IList<PublicPlayerView>)view.Players)[0] = null!);
            Assert.Throws<System.NotSupportedException>(() => ((IList<BoardVertexId>)view.Players[0].Cities)[0] = default);
        }

        [Test]
        public void PublicOpponentProjectionContainsNoPrivateResourceOrDeckProperties()
        {
            var player = new PlayerId(3);
            var summary = new PublicPlayerView(player, Enumerable.Empty<BoardVertexId>(), Enumerable.Empty<BoardEdgeId>(), 4);

            Assert.That(summary.Id, Is.EqualTo(player));
            Assert.That(summary.Settlements, Is.Empty);
            Assert.That(summary.Cities, Is.Empty);
            Assert.That(summary.Roads, Is.Empty);
            Assert.That(summary.HandSize, Is.EqualTo(4));
            Assert.That(summary.PublicVictoryPoints, Is.Zero);
            Assert.That(typeof(PublicPlayerView).GetProperties().Select(property => property.Name),
                Is.EquivalentTo(new[] { "Id", "Settlements", "Cities", "Roads", "HandSize", "PublicVictoryPoints", "LongestRoadLength", "PlayedKnightCount", "DevelopmentCardCount" }));
            Assert.That(summary.DevelopmentCardCount, Is.Zero);
        }

        [Test]
        public void PlayerViewExposesOwnDevelopmentCardsNewCardsAndRules()
        {
            var player = new PlayerId(0);
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 10UL);
            var own = new Dictionary<DevelopmentCardType, int> { [DevelopmentCardType.Knight] = 2, [DevelopmentCardType.VictoryPoint] = 1 };
            var fresh = new Dictionary<DevelopmentCardType, int> { [DevelopmentCardType.Knight] = 1 };
            var rules = new RulesConfig(victoryPointTarget: 12);
            var opponent = new PublicPlayerView(new PlayerId(1), Enumerable.Empty<BoardVertexId>(), Enumerable.Empty<BoardEdgeId>(), 0,
                developmentCardCount: 3);

            var view = new PlayerView(player, board, GamePhase.Main, player, player, 0, 0,
                new[] { opponent }, new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>(),
                ownDevelopmentCards: own, ownNewDevelopmentCards: fresh, rules: rules);
            own[DevelopmentCardType.Knight] = 0;
            fresh.Clear();

            Assert.That(view.OwnDevelopmentCards[DevelopmentCardType.Knight], Is.EqualTo(2));
            Assert.That(view.OwnDevelopmentCards[DevelopmentCardType.VictoryPoint], Is.EqualTo(1));
            Assert.That(view.OwnNewDevelopmentCards[DevelopmentCardType.Knight], Is.EqualTo(1));
            Assert.That(view.Rules, Is.SameAs(rules));
            Assert.That(view.Players[0].DevelopmentCardCount, Is.EqualTo(3));
            Assert.Throws<System.NotSupportedException>(() => ((IDictionary<DevelopmentCardType, int>)view.OwnDevelopmentCards)[DevelopmentCardType.Knight] = 5);
            Assert.Throws<System.NotSupportedException>(() => ((IDictionary<DevelopmentCardType, int>)view.OwnNewDevelopmentCards)[DevelopmentCardType.Knight] = 5);
        }

        [Test]
        public void PlayerViewDefaultsToNoDevelopmentCardsAndDefaultRules()
        {
            var player = new PlayerId(0);
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 10UL);
            var view = new PlayerView(player, board, GamePhase.Main, player, player, 0, 0,
                System.Array.Empty<PublicPlayerView>(), new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>());

            Assert.That(view.OwnDevelopmentCards, Is.Empty);
            Assert.That(view.OwnNewDevelopmentCards, Is.Empty);
            Assert.That(view.Rules, Is.SameAs(RulesConfig.Default));
        }

        [Test]
        public void PlayerViewCarriesThePublicPendingDomesticTradeOffer()
        {
            var proposer = new PlayerId(0);
            var target = new PlayerId(1);
            var offer = new DomesticTradeOffer(proposer, target, ResourceType.Wood, 2, ResourceType.Ore, 1);
            var board = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 10UL);
            var view = new PlayerView(target, board, GamePhase.AwaitingTradeResponse, target, proposer, 1, 0,
                System.Array.Empty<PublicPlayerView>(), new Dictionary<ResourceType, int>(),
                new Dictionary<ResourceType, int>(), offer);

            Assert.That(view.PendingDomesticTrade, Is.SameAs(offer));
            Assert.That(view.PendingDomesticTrade!.Proposer, Is.EqualTo(proposer));
            Assert.That(view.PendingDomesticTrade.Target, Is.EqualTo(target));
            Assert.That(view.PendingDomesticTrade.OfferedResource, Is.EqualTo(ResourceType.Wood));
            Assert.That(view.PendingDomesticTrade.OfferedAmount, Is.EqualTo(2));
            Assert.That(view.PendingDomesticTrade.RequestedResource, Is.EqualTo(ResourceType.Ore));
            Assert.That(view.PendingDomesticTrade.RequestedAmount, Is.EqualTo(1));
        }
    }
}
