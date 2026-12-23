#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>Seat naming ("You" / "Rival n") and colors. Rivals are numbered 1..n in seat order, skipping the human.</summary>
    public sealed class HudSeats
    {
        private readonly Dictionary<PlayerId, int> _rivalNumbers = new Dictionary<PlayerId, int>();
        private readonly Dictionary<PlayerId, string> _names = new Dictionary<PlayerId, string>();
        private readonly Dictionary<PlayerId, RivalStyle?> _styles = new Dictionary<PlayerId, RivalStyle?>();

        public HudSeats(PlayerId human, IEnumerable<PlayerId> seatOrder, IReadOnlyList<SeatInfo>? seats = null)
        {
            if (seatOrder == null) throw new ArgumentNullException(nameof(seatOrder));
            Human = human;
            var order = seats != null && seats.Count > 0 ? seats.Select(seat => seat.Player) : seatOrder;
            var number = 1;
            foreach (var player in order.Distinct())
            {
                if (player == human) continue;
                _rivalNumbers[player] = number++;
            }
            if (seats == null) return;
            foreach (var seat in seats)
            {
                _styles[seat.Player] = seat.Style;
                if (!string.IsNullOrEmpty(seat.Name)) _names[seat.Player] = seat.Name!;
            }
        }

        public static string FriendlyName(int number) => number == 1 ? "Milo" : number == 2 ? "Luna" : number == 3 ? "Pipoca" : "Nino " + number;

        public PlayerId Human { get; }

        public bool IsHuman(PlayerId player) => player == Human;

        public HudText NameOf(PlayerId player) => player == Human
            ? new HudText(CommonTextKeys.PlayerYou)
            : _names.TryGetValue(player, out var name) ? new HudText(CommonTextKeys.PlayerBot, name)
            : _rivalNumbers.TryGetValue(player, out var number)
                ? new HudText(CommonTextKeys.PlayerBot, FriendlyName(number))
                : new HudText(CommonTextKeys.PlayerSeat, player.Value + 1);

        public RivalStyle? StyleOf(PlayerId player) => _styles.TryGetValue(player, out var style) ? style : null;

        /// <summary>Theme class for the seat color (player-0..3), matching the board's piece colors.</summary>
        public static string ColorClass(PlayerId player) => "player-" + (((player.Value % 4) + 4) % 4);

        public static string BorderClass(PlayerId player) => "player-border-" + (((player.Value % 4) + 4) % 4);
    }
}
