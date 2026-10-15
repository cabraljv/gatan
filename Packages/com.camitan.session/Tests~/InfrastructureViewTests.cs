using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using NUnit.Framework;

namespace Camitan.Session.Tests
{
    public sealed class InfrastructureViewTests
    {
        [Test]
        public void SessionProjectsPublicSettlementRoadAndBanditLocationsAsImmutableSnapshots()
        {
            var session = new LocalGameSession(CreateSetup(RulesConfig.Default));
            var expectedSettlements = Players().ToDictionary(player => player, _ => new List<BoardVertexId>());
            var expectedRoads = Players().ToDictionary(player => player, _ => new List<BoardEdgeId>());
            CompleteSetup(session, expectedSettlements, expectedRoads);

            var view = session.GetPlayerView(Player(0));

            Assert.That(view.BanditPosition, Is.EqualTo(view.Board.BanditPosition));
            foreach (var player in Players())
            {
                var projected = view.Players.Single(summary => summary.Id == player);
                Assert.That(projected.Settlements, Is.EqualTo(expectedSettlements[player]));
                Assert.That(projected.Cities, Is.Empty);
                Assert.That(projected.Roads, Is.EqualTo(expectedRoads[player]));
                Assert.That(projected.LongestRoadLength, Is.EqualTo(ExpectedRoadLength(view, player)));
                Assert.That(projected.PublicVictoryPoints, Is.EqualTo(2));
                Assert.Throws<System.NotSupportedException>(() => ((IList<BoardVertexId>)projected.Settlements).Add(default));
                Assert.Throws<System.NotSupportedException>(() => ((IList<BoardEdgeId>)projected.Roads).Clear());
            }

            var originalVertices = view.Players.SelectMany(player => player.Settlements.Concat(player.Cities)).ToArray();
            var originalEdges = view.Players.SelectMany(player => player.Roads).ToArray();
            Assert.That(session.GetPlayerView(Player(0)).Players.SelectMany(player => player.Settlements.Concat(player.Cities)),
                Is.EqualTo(originalVertices));
            Assert.That(session.GetPlayerView(Player(0)).Players.SelectMany(player => player.Roads), Is.EqualTo(originalEdges));
        }

        [Test]
        public void SessionProjectsWinnerAndViewerScoreAfterTheMatchEnds()
        {
            var session = new LocalGameSession(CreateSetup(new RulesConfig(victoryPointTarget: 2)));
            CompleteSetup(session, null, null);
            var active = session.GetPlayerView(Player(0)).ActivePlayerId;
            var rolled = session.SubmitCommand(new RollDiceCommand(active));

            Assert.That(rolled.IsSuccess, Is.True, rolled.Error);
            Assert.That(rolled.Value.OfType<GameWonEvent>().Single().PlayerId, Is.EqualTo(active));
            var view = session.GetPlayerView(Player(0));
            Assert.That(view.Phase, Is.EqualTo(GamePhase.GameOver));
            Assert.That(view.Winner, Is.EqualTo(active));
            Assert.That(view.VictoryPoints, Is.EqualTo(2));
            Assert.That(view.Players.Single(player => player.Id == active).PublicVictoryPoints, Is.EqualTo(2));
            Assert.That(session.GetLegalCommands(active), Is.Empty);
        }

        [Test]
        public void CurrentPlayerIdTracksTheSeatExpectedToRespondToATrade()
        {
            var session = new LocalGameSession(CreateSetup(RulesConfig.Default));
            CompleteSetup(session, null, null);
            var active = session.GetPlayerView(Player(0)).ActivePlayerId;
            for (var safety = 0; safety < 8 && session.GetPlayerView(Player(0)).Phase != GamePhase.Main; safety++)
            {
                var view = session.GetPlayerView(Player(0));
                GameCommand command;
                if (view.Phase == GamePhase.AwaitingRoll) command = new RollDiceCommand(active);
                else command = session.GetLegalCommands(view.CurrentPlayerId).First(candidate =>
                    candidate is DiscardResourcesCommand || candidate is MoveBanditCommand);
                Assert.That(session.SubmitCommand(command).IsSuccess, Is.True);
            }
            Assert.That(session.GetPlayerView(Player(0)).Phase, Is.EqualTo(GamePhase.Main));
            var proposal = session.GetLegalCommands(active).OfType<ProposeDomesticTradeCommand>().First();

            Assert.That(session.SubmitCommand(proposal).IsSuccess, Is.True);
            var responseView = session.GetPlayerView(Player(0));
            Assert.That(responseView.Phase, Is.EqualTo(GamePhase.AwaitingTradeResponse));
            Assert.That(responseView.CurrentPlayerId, Is.EqualTo(proposal.Target));
        }

        private static MatchSetup CreateSetup(RulesConfig rules) => new MatchSetup(
            42UL, rules, BoardLayout.CreateStandard(), new StarterBoardGenerator(), Players(), Players());

        private static PlayerId[] Players() => new[] { Player(0), Player(1), Player(2), Player(3) };
        private static PlayerId Player(int value) => new PlayerId(value);

        private static int ExpectedRoadLength(PlayerView view, PlayerId player)
        {
            var owned = view.Players.Single(summary => summary.Id == player).Roads;
            var blocked = view.Players.Where(summary => summary.Id != player)
                .SelectMany(summary => summary.Settlements.Concat(summary.Cities)).ToArray();
            var edges = BoardTopology.Derive(view.Board.Layout).Edges.Where(edge => owned.Contains(edge.Id)).ToArray();
            if (edges.Length < 2) return edges.Length;
            return edges.Any(first => edges.Any(second => first.Id != second.Id &&
                (first.FirstVertex == second.FirstVertex || first.FirstVertex == second.SecondVertex ||
                 first.SecondVertex == second.FirstVertex || first.SecondVertex == second.SecondVertex) &&
                !blocked.Contains(first.FirstVertex) && !blocked.Contains(first.SecondVertex) &&
                !blocked.Contains(second.FirstVertex) && !blocked.Contains(second.SecondVertex))) ? 2 : 1;
        }

        private static void CompleteSetup(IGameSession session,
            IDictionary<PlayerId, List<BoardVertexId>>? settlements,
            IDictionary<PlayerId, List<BoardEdgeId>>? roads)
        {
            while (session.GetPlayerView(Player(0)).Phase == GamePhase.Setup)
            {
                var current = session.GetPlayerView(Player(0)).CurrentPlayerId;
                var settlement = session.GetLegalCommands(current).OfType<PlaceSetupSettlementCommand>().FirstOrDefault();
                if (settlement != null)
                {
                    Assert.That(session.SubmitCommand(settlement).IsSuccess, Is.True);
                    if (settlements != null && settlements.TryGetValue(current, out var playerSettlements))
                        playerSettlements.Add(settlement.Vertex);
                    continue;
                }
                var road = session.GetLegalCommands(current).OfType<PlaceSetupRoadCommand>().First();
                Assert.That(session.SubmitCommand(road).IsSuccess, Is.True);
                if (roads != null && roads.TryGetValue(current, out var playerRoads))
                    playerRoads.Add(road.Edge);
            }
        }
    }
}
