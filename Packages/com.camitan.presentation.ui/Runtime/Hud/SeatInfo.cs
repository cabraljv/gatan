#nullable enable
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>Who sits in one seat: the human or a rival with its play style, and an online player's nickname. Supplied by the app via <see cref="GameHudController.ConfigureSeats"/>.</summary>
    public sealed class SeatInfo
    {
        public SeatInfo(PlayerId player, bool isHuman, RivalStyle? style, string? name = null)
        {
            Player = player;
            IsHuman = isHuman;
            Style = style;
            Name = name;
        }

        public PlayerId Player { get; }
        public bool IsHuman { get; }
        public RivalStyle? Style { get; }
        /// <summary>Shown instead of the built-in rival names.</summary>
        public string? Name { get; }
    }
}
