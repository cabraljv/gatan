using System;
using System.Linq;
using Camitan.Bots;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using NUnit.Framework;

namespace Camitan.Session.Tests
{
    public sealed class BotTurnSchedulerTests
    {
        [Test]
        public void BotSchedulerAdvancesBotSetupThenYieldsToHumanSeat()
        {
            var session = new LocalGameSession(CreateSetup());
            var current = session.GetPlayerView(Player(0)).CurrentPlayerId;
            var scheduler = new BotTurnScheduler(session, new[]
            {
                new BotSeat(current, new HeuristicBotStrategy(), 81UL, BotPersonality.Builder)
            });

            var settlement = scheduler.ExecuteNextCommand();
            Assert.That(settlement.IsSuccess, Is.True, settlement.Error);
            Assert.That(settlement.Value.Executed, Is.True);
            Assert.That(settlement.Value.Command, Is.TypeOf<PlaceSetupSettlementCommand>());
            Assert.That(settlement.Value.Events, Has.Count.EqualTo(1));

            var road = scheduler.ExecuteNextCommand();
            Assert.That(road.IsSuccess, Is.True, road.Error);
            Assert.That(road.Value.Executed, Is.True);
            Assert.That(road.Value.Command, Is.TypeOf<PlaceSetupRoadCommand>());

            var humanTurn = scheduler.ExecuteNextCommand();
            Assert.That(humanTurn.IsSuccess, Is.True, humanTurn.Error);
            Assert.That(humanTurn.Value.Executed, Is.False);
            Assert.That(humanTurn.Value.GameOver, Is.False);
            Assert.That(humanTurn.Value.Player, Is.EqualTo(session.GetPlayerView(Player(0)).CurrentPlayerId));
        }

        [Test]
        public void BotSchedulerRejectsMissingOrDuplicateSeatConfiguration()
        {
            var session = new LocalGameSession(CreateSetup());
            Assert.Throws<ArgumentNullException>(() => new BotTurnScheduler(null!, Array.Empty<BotSeat>()));
            Assert.Throws<ArgumentNullException>(() => new BotTurnScheduler(session, null!));
            Assert.Throws<ArgumentException>(() => new BotTurnScheduler(session, Array.Empty<BotSeat>()));
            Assert.Throws<ArgumentException>(() => new BotTurnScheduler(session, new BotSeat[] { null! }));
            Assert.Throws<ArgumentException>(() => new BotTurnScheduler(session, new[]
            {
                new BotSeat(Player(0), new HeuristicBotStrategy(), 1),
                new BotSeat(Player(0), new HeuristicBotStrategy(), 2)
            }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BotTurnScheduler(session, new[]
            {
                new BotSeat(Player(99), new HeuristicBotStrategy(), 3)
            }));
        }

        [Test]
        public void BotSchedulerReportsStrategyAndSessionFailuresAndStopsAtVictory()
        {
            var session = new LocalGameSession(CreateSetup());
            var view = session.GetPlayerView(Player(0));
            var bot = view.CurrentPlayerId;
            var seat = new[] { new BotSeat(bot, new FixedStrategy(new EndTurnCommand(bot)), 7) };

            var noCommands = new BotTurnScheduler(new StubSession(session, view, forceNoCommands: true), seat).ExecuteNextCommand();
            Assert.That(noCommands.IsFailure, Is.True);
            Assert.That(noCommands.Error, Does.Contain("no legal command"));

            var illegal = new BotTurnScheduler(new StubSession(session, view), seat).ExecuteNextCommand();
            Assert.That(illegal.IsFailure, Is.True);
            Assert.That(illegal.Error, Does.Contain("outside the legal-command list"));

            var legalStrategy = new FixedStrategy(session.GetLegalCommands(bot).First());
            var rejected = new BotTurnScheduler(new StubSession(session, view, rejectSubmit: true),
                new[] { new BotSeat(bot, legalStrategy, 8) }).ExecuteNextCommand();
            Assert.That(rejected.IsFailure, Is.True);
            Assert.That(rejected.Error, Does.Contain("forced submit failure"));

            var gameOverView = new PlayerView(view.Viewer, view.Board, GamePhase.GameOver, bot, bot,
                view.SetupRound, view.SetupSeatIndex, view.Players, view.OwnResources, view.BankCards);
            var finished = new BotTurnScheduler(new StubSession(session, gameOverView), seat).ExecuteNextCommand();
            Assert.That(finished.IsSuccess, Is.True);
            Assert.That(finished.Value.GameOver, Is.True);
            Assert.That(finished.Value.Executed, Is.False);
        }

        private static MatchSetup CreateSetup() => new MatchSetup(
            42UL,
            RulesConfig.Default,
            BoardLayout.CreateStandard(),
            new StarterBoardGenerator(),
            Enumerable.Range(0, 4).Select(Player),
            Enumerable.Range(0, 4).Select(Player));

        private static PlayerId Player(int value) => new PlayerId(value);

        private sealed class FixedStrategy : IBotStrategy
        {
            private readonly GameCommand _command;
            public FixedStrategy(GameCommand command) => _command = command;
            public GameCommand Decide(Camitan.Game.Rules.PlayerView view,
                System.Collections.Generic.IReadOnlyList<GameCommand> legalCommands, BotContext context) => _command;
        }

        private sealed class StubSession : IGameSession
        {
            private readonly IGameSession _inner;
            private readonly Camitan.Game.Rules.PlayerView _view;
            private readonly bool _forceNoCommands;
            private readonly bool _rejectSubmit;

            public StubSession(IGameSession inner, Camitan.Game.Rules.PlayerView view,
                bool forceNoCommands = false, bool rejectSubmit = false)
            { _inner = inner; _view = view; _forceNoCommands = forceNoCommands; _rejectSubmit = rejectSubmit; }

            public System.Collections.Generic.IReadOnlyList<GameCommand> GetLegalCommands(PlayerId player) =>
                _forceNoCommands ? Array.Empty<GameCommand>() : _inner.GetLegalCommands(player);
            public Camitan.Game.Rules.PlayerView GetPlayerView(PlayerId player) => _view;
            public Camitan.Foundation.Result<System.Collections.Generic.IReadOnlyList<GameEvent>> SubmitCommand(GameCommand command) =>
                _rejectSubmit
                    ? Camitan.Foundation.Result<System.Collections.Generic.IReadOnlyList<GameEvent>>.Failure("forced submit failure")
                    : _inner.SubmitCommand(command);
        }
    }
}
