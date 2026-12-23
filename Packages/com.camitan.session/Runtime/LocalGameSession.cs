using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Session
{
    /// <summary>A presentation-facing boundary around one deterministic local match.</summary>
    public interface IGameSession
    {
        IReadOnlyList<GameCommand> GetLegalCommands(PlayerId player);
        PlayerView GetPlayerView(PlayerId player);
        Result<IReadOnlyList<GameEvent>> SubmitCommand(GameCommand command);
    }

    /// <summary>Runs the game engine locally and records accepted commands for replay saves.</summary>
    public sealed class LocalGameSession : IGameSession
    {
        private readonly MatchSetup _setup;
        private readonly GameEngine _engine;
        private readonly List<GameCommand> _commandLog = new List<GameCommand>();

        public LocalGameSession(MatchSetup setup)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _engine = GameEngine.Create(setup);
        }

        /// <summary>The generator that built this match's board, so a loaded match can be replayed with the same options.</summary>
        public IBoardGenerator BoardGenerator => _setup.BoardGenerator;

        public IReadOnlyList<GameCommand> GetLegalCommands(PlayerId player) => _engine.GetLegalCommands(player);

        public Result<IReadOnlyList<GameEvent>> SubmitCommand(GameCommand command)
        {
            if (command == null) return Result<IReadOnlyList<GameEvent>>.Failure("A command is required.");
            var result = _engine.Apply(command);
            if (result.IsSuccess) _commandLog.Add(command);
            return result;
        }

        public PlayerView GetPlayerView(PlayerId player)
        {
            if (!_engine.State.Players.Any(entry => entry.Id == player))
                throw new ArgumentOutOfRangeException(nameof(player), "The requested player is not seated in this match.");

            var publicPlayers = _engine.State.Players.Select(entry => new PublicPlayerView(
                entry.Id,
                entry.Settlements,
                entry.Roads,
                entry.Resources.Values.Sum(),
                entry.Cities,
                _engine.State.GetVictoryPoints(entry.Id) - entry.HiddenVictoryPointCards,
                _engine.State.GetLongestRoadLength(entry.Id),
                _engine.State.GetPlayedKnightCount(entry.Id),
                entry.DevelopmentCards.Count)).ToArray();
            var ownResources = _engine.State.GetPlayer(player).Resources;
            var open = _engine.State.PendingOpenTrade;
            return new PlayerView(
                player,
                _engine.State.Board,
                _engine.State.Phase,
                GetCurrentPlayerId(),
                _engine.State.ActivePlayerId,
                _engine.State.SetupRound,
                _engine.State.SetupSeatIndex,
                publicPlayers,
                ownResources,
                _engine.State.BankCards,
                open != null && open.IsWaitingFor(player) ? open.For(player) : _engine.State.PendingDomesticTrade,
                _engine.State.Board.BanditPosition,
                _engine.State.LongestRoadHolder,
                _engine.State.LargestArmyHolder,
                _engine.State.Winner,
                _engine.State.GetVictoryPoints(player),
                CountCards(_engine.State.GetPlayer(player).DevelopmentCards),
                CountCards(_engine.State.GetNewDevelopmentCards(player)),
                _engine.State.RulesConfig,
                open);
        }

        private static IReadOnlyDictionary<DevelopmentCardType, int> CountCards(IEnumerable<DevelopmentCardType> cards)
        {
            var counts = new Dictionary<DevelopmentCardType, int>();
            foreach (var card in cards)
            {
                counts.TryGetValue(card, out var count);
                counts[card] = count + 1;
            }
            return counts;
        }

        private PlayerId GetCurrentPlayerId()
        {
            if (_engine.State.Phase == GamePhase.Setup) return _engine.State.CurrentSetupPlayer;
            if (_engine.State.Phase == GamePhase.Discarding) return _engine.State.CurrentDiscardPlayer;
            if (_engine.State.Phase == GamePhase.AwaitingTradeResponse && _engine.State.PendingDomesticTrade != null)
                return _engine.State.PendingDomesticTrade.Target;
            // Answers to an offer to everyone may come in any order; the first open one stands for all of them.
            if (_engine.State.Phase == GamePhase.AwaitingTradeResponse && _engine.State.PendingOpenTrade != null)
                return _engine.State.PendingOpenTrade.Answers.First(answer => !answer.Accepted.HasValue).Player;
            return _engine.State.ActivePlayerId;
        }

        /// <summary>Creates a versioned JSON envelope that can recreate this match by replay.</summary>
        public Result<string> SaveToJson() => GameSessionSave.Serialize(_setup, _engine.State.SeatOrder, _commandLog);

        /// <summary>Recreates a match by validating and applying every recorded command in order.</summary>
        public static Result<LocalGameSession> LoadFromJson(string json) => GameSessionSave.Deserialize(json);
    }
}
