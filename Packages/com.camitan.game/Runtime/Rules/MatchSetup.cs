using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    public sealed class MatchSetup
    {
        public MatchSetup(
            ulong seed,
            RulesConfig rulesConfig,
            BoardLayout boardLayout,
            IBoardGenerator boardGenerator,
            IEnumerable<PlayerId> players,
            IEnumerable<PlayerId>? explicitSeatOrder = null)
        {
            Seed = seed;
            RulesConfig = rulesConfig ?? throw new ArgumentNullException(nameof(rulesConfig));
            BoardLayout = boardLayout ?? throw new ArgumentNullException(nameof(boardLayout));
            BoardGenerator = boardGenerator ?? throw new ArgumentNullException(nameof(boardGenerator));
            if (players == null) throw new ArgumentNullException(nameof(players));
            var sourcePlayers = players.ToArray();
            var playerArray = sourcePlayers.Distinct().OrderBy(player => player).ToArray();
            if (playerArray.Length < 2 || playerArray.Length > 4)
                throw new ArgumentException("A match requires between two and four players.", nameof(players));
            if (playerArray.Length != sourcePlayers.Length)
                throw new ArgumentException("Player IDs must be unique.", nameof(players));

            var seatOrder = explicitSeatOrder?.ToArray();
            if (seatOrder != null && (seatOrder.Length != playerArray.Length || !seatOrder.OrderBy(player => player).SequenceEqual(playerArray)))
                throw new ArgumentException("An explicit seat order must contain every player exactly once.", nameof(explicitSeatOrder));

            Players = Array.AsReadOnly(playerArray);
            ExplicitSeatOrder = seatOrder == null ? null : Array.AsReadOnly(seatOrder);
        }

        public ulong Seed { get; }
        public RulesConfig RulesConfig { get; }
        public BoardLayout BoardLayout { get; }
        public IBoardGenerator BoardGenerator { get; }
        public IReadOnlyList<PlayerId> Players { get; }
        public IReadOnlyList<PlayerId>? ExplicitSeatOrder { get; }
    }
}
