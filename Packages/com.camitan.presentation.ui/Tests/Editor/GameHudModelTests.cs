using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using NUnit.Framework;
using UnityEngine;

namespace Camitan.Presentation.UI.Tests
{
    public sealed class GameHudModelTests
    {
        [Test]
        public void Create_ProjectsOnlyPlayerViewAndLegalCommands()
        {
            var player = new PlayerId(0);
            var session = new LocalGameSession(new MatchSetup(
                17UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(),
                new[] { player, new PlayerId(1), new PlayerId(2), new PlayerId(3) }));
            var view = session.GetPlayerView(player);
            var commands = session.GetLegalCommands(player);
            var model = GameHudModel.Create(view, commands);

            Assert.That(model.Viewer, Is.EqualTo(player));
            Assert.That(model.CurrentPlayer, Is.EqualTo(view.CurrentPlayerId));
            Assert.That(model.Opponents, Has.Count.EqualTo(3));
            Assert.That(model.Resources.Count, Is.EqualTo(view.OwnResources.Count));
            Assert.That(model.LegalSettlementTargets.Count, Is.EqualTo(commands.OfType<PlaceSetupSettlementCommand>().Count()));
            Assert.That(model.LegalRoadTargets.Count, Is.EqualTo(commands.OfType<PlaceSetupRoadCommand>().Count()));
            Assert.That(model.CanRoll, Is.False);
            Assert.That(model.CanEndTurn, Is.False);
        }

        [Test]
        public void Create_ExposesOnlyCurrentlyLegalTurnActions()
        {
            var player = new PlayerId(0);
            var session = new LocalGameSession(new MatchSetup(
                17UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(),
                new[] { player, new PlayerId(1), new PlayerId(2), new PlayerId(3) }));
            for (var placement = 0; placement < 8; placement++)
            {
                var current = session.GetPlayerView(player).CurrentPlayerId;
                var legal = session.GetLegalCommands(current);
                var settlement = legal.OfType<PlaceSetupSettlementCommand>().First();
                Assert.That(session.SubmitCommand(settlement).IsSuccess, Is.True);
                var road = session.GetLegalCommands(current).OfType<PlaceSetupRoadCommand>().First();
                Assert.That(session.SubmitCommand(road).IsSuccess, Is.True);
            }

            var next = session.GetPlayerView(player);
            var legalCommands = session.GetLegalCommands(player);
            var model = GameHudModel.Create(next, legalCommands);

            Assert.That(model.CurrentPlayer, Is.EqualTo(next.CurrentPlayerId));
            Assert.That(model.CanRoll, Is.EqualTo(legalCommands.OfType<RollDiceCommand>().Any()));
            Assert.That(model.CanEndTurn, Is.EqualTo(legalCommands.OfType<EndTurnCommand>().Any()));
            Assert.That(model.LegalSettlementTargets.Count, Is.EqualTo(legalCommands.OfType<PlaceSetupSettlementCommand>().Count()));
            Assert.That(model.LegalRoadTargets.Count, Is.EqualTo(legalCommands.OfType<PlaceSetupRoadCommand>().Count()));
        }

        [Test]
        public void AnimationControls_ForwardPauseSpeedAndSkipRequests()
        {
            var gameObject = new GameObject("HUD animation controls test");
            try
            {
                var controller = gameObject.AddComponent<GameHudController>();
                var pauseRequests = new List<bool>();
                var speedRequests = new List<int>();
                var skipCount = 0;
                controller.AnimationPauseRequested += pauseRequests.Add;
                controller.AnimationSpeedRequested += speedRequests.Add;
                controller.AnimationSkipRequested += () => skipCount++;

                controller.RequestAnimationPauseToggle();
                controller.RequestAnimationPauseToggle();
                controller.RequestAnimationSpeed(1);
                controller.RequestAnimationSpeed(2);
                controller.RequestAnimationSkip();

                Assert.That(pauseRequests, Is.EqualTo(new[] { true, false }));
                Assert.That(speedRequests, Is.EqualTo(new[] { 1, 2 }));
                Assert.That(skipCount, Is.EqualTo(1));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.RequestAnimationSpeed(3));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Create_ProjectsTerminalWinnerAndVictoryPoints()
        {
            var player = new PlayerId(0);
            var session = new LocalGameSession(new MatchSetup(
                17UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(),
                new[] { player, new PlayerId(1), new PlayerId(2), new PlayerId(3) }));
            var view = session.GetPlayerView(player);
            var finished = new PlayerView(view.Viewer, view.Board, GamePhase.GameOver, view.CurrentPlayerId,
                view.ActivePlayerId, view.SetupRound, view.SetupSeatIndex, view.Players, view.OwnResources,
                view.BankCards, view.PendingDomesticTrade, view.BanditPosition, view.LongestRoadHolder,
                view.LargestArmyHolder, player, 10);

            var model = GameHudModel.Create(finished, System.Array.Empty<GameCommand>());

            Assert.That(model.IsGameOver, Is.True);
            Assert.That(model.Winner, Is.EqualTo(player));
            Assert.That(model.VictoryPoints, Is.EqualTo(10));
            Assert.That(model.CanRoll, Is.False);
        }

        [Test]
        public void Create_ProjectsEveryLegalHumanDecisionFlow()
        {
            var player = new PlayerId(0);
            var session = new LocalGameSession(new MatchSetup(
                17UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(),
                new[] { player, new PlayerId(1), new PlayerId(2), new PlayerId(3) }));
            var view = session.GetPlayerView(player);
            var target = view.Board.Hexes[0].Position;
            var commands = new GameCommand[]
            {
                new DiscardResourcesCommand(player, new Dictionary<ResourceType, int> { [ResourceType.Wood] = 1 }),
                new MoveBanditCommand(player, target, new PlayerId(1)),
                new PlayKnightCommand(player), new PlayRoadBuildingCommand(player),
                new PlayYearOfPlentyCommand(player, ResourceType.Wood, ResourceType.Ore),
                new PlayMonopolyCommand(player, ResourceType.Grain),
                new ProposeDomesticTradeCommand(player, new PlayerId(1), ResourceType.Wood, 1, ResourceType.Ore, 1),
                new RespondDomesticTradeCommand(player, true), new RespondDomesticTradeCommand(player, false)
            };

            var model = GameHudModel.Create(view, commands);

            Assert.That(model.LegalDiscards, Has.Count.EqualTo(1));
            Assert.That(model.LegalBanditMoves, Has.Count.EqualTo(1));
            Assert.That(model.LegalBanditTargets, Is.EquivalentTo(new[] { target }));
            Assert.That(model.LegalKnights, Has.Count.EqualTo(1));
            Assert.That(model.LegalRoadBuildingCards, Has.Count.EqualTo(1));
            Assert.That(model.LegalYearOfPlentyCards, Has.Count.EqualTo(1));
            Assert.That(model.LegalMonopolyCards, Has.Count.EqualTo(1));
            Assert.That(model.LegalDomesticTradeProposals, Has.Count.EqualTo(1));
            Assert.That(model.LegalDomesticTradeResponses, Has.Count.EqualTo(2));
        }

    }
}
