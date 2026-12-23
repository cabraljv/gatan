using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Bots;
using Camitan.Foundation;
using Camitan.Game.Rules;

namespace Camitan.Session
{
    /// <summary>One configured bot seat in a local match.</summary>
    public sealed class BotSeat
    {
        public BotSeat(PlayerId player, IBotStrategy strategy, ulong seed, BotPersonality personality = BotPersonality.Balanced)
        {
            Player = player;
            Strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
            Context = new BotContext(seed, personality);
        }

        public PlayerId Player { get; }
        internal IBotStrategy Strategy { get; }
        internal BotContext Context { get; }
    }

    /// <summary>Result of advancing the current bot seat by one accepted command.</summary>
    public sealed class BotCommandResult
    {
        internal BotCommandResult(bool executed, bool gameOver, PlayerId? player, GameCommand? command, IReadOnlyList<GameEvent> events)
        {
            Executed = executed;
            GameOver = gameOver;
            Player = player;
            Command = command;
            Events = events;
        }

        public bool Executed { get; }
        public bool GameOver { get; }
        public PlayerId? Player { get; }
        public GameCommand? Command { get; }
        public IReadOnlyList<GameEvent> Events { get; }
    }

    /// <summary>Advances bot-owned seats using only their PlayerView and legal commands.</summary>
    public sealed class BotTurnScheduler
    {
        private readonly IGameSession _session;
        private readonly IReadOnlyDictionary<PlayerId, BotSeat> _seats;
        private readonly PlayerId _viewSeat;
        private readonly HashSet<PlayerId> _playersWhoProposedThisTurn = new HashSet<PlayerId>();

        public BotTurnScheduler(IGameSession session, IEnumerable<BotSeat> seats)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            if (seats == null) throw new ArgumentNullException(nameof(seats));
            var configured = seats.ToArray();
            if (configured.Length == 0) throw new ArgumentException("At least one bot seat is required.", nameof(seats));
            if (configured.Select(seat => seat ?? throw new ArgumentException("Bot seats cannot contain null.", nameof(seats)))
                .Select(seat => seat.Player).Distinct().Count() != configured.Length)
                throw new ArgumentException("Each player can have only one bot seat.", nameof(seats));
            _seats = configured.ToDictionary(seat => seat.Player);
            _viewSeat = configured[0].Player;
            _session.GetPlayerView(_viewSeat);
        }

        /// <summary>Executes one bot command, or reports a human turn/game over without changing state.</summary>
        public Result<BotCommandResult> ExecuteNextCommand()
        {
            var view = _session.GetPlayerView(_viewSeat);
            if (view.Phase == GamePhase.GameOver)
                return Result<BotCommandResult>.Success(new BotCommandResult(false, true, null, null, Array.Empty<GameEvent>()));

            var player = view.CurrentPlayerId;
            if (view.Phase == GamePhase.Discarding)
            {
                var pendingDiscarders = view.Players.Select(entry => entry.Id)
                    .Where(candidate => _session.GetLegalCommands(candidate).Count > 0).ToArray();
                if (pendingDiscarders.Length != 1)
                    return Result<BotCommandResult>.Failure("The active discard phase must expose commands for exactly one player.");
                player = pendingDiscarders[0];
            }
            return ExecuteCommandFor(player);
        }

        /// <summary>Executes one command for a seat that may act now, for phases in which several players answer at once.</summary>
        public Result<BotCommandResult> ExecuteCommandFor(PlayerId player)
        {
            if (!_seats.TryGetValue(player, out var seat))
                return Result<BotCommandResult>.Success(new BotCommandResult(false, false, player, null, Array.Empty<GameEvent>()));

            var legalCommands = _session.GetLegalCommands(player);
            if (_playersWhoProposedThisTurn.Contains(player))
                legalCommands = Array.AsReadOnly(legalCommands.Where(command => !IsProposal(command)).ToArray());
            if (legalCommands.Count == 0)
                return Result<BotCommandResult>.Failure($"Bot player {player} has no legal command while the game is active.");

            var command = seat.Strategy.Decide(_session.GetPlayerView(player), legalCommands, seat.Context);
            if (command == null || !legalCommands.Contains(command))
                return Result<BotCommandResult>.Failure($"Bot player {player} selected a command outside the legal-command list.");

            var applied = _session.SubmitCommand(command);
            if (applied.IsFailure) return Result<BotCommandResult>.Failure(applied.Error);

            if (IsProposal(command)) _playersWhoProposedThisTurn.Add(player);
            if (command is EndTurnCommand) _playersWhoProposedThisTurn.Remove(player);

            var gameOver = _session.GetPlayerView(_viewSeat).Phase == GamePhase.GameOver;
            return Result<BotCommandResult>.Success(new BotCommandResult(true, gameOver, player, command, applied.Value));
        }

        private static bool IsProposal(GameCommand command) => command is ProposeDomesticTradeCommand || command is ProposeOpenTradeCommand;
    }
}
