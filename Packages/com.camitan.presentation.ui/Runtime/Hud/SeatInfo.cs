#nullable enable
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>Who sits in one seat: the human or a rival with its play style. Supplied by the app via <see cref="GameHudController.ConfigureSeats"/>.</summary>
    public sealed class SeatInfo
    {
        public SeatInfo(PlayerId player, bool isHuman, RivalStyle? style)
        {
            Player = player;
            IsHuman = isHuman;
            Style = style;
        }

        public PlayerId Player { get; }
        public bool IsHuman { get; }
        public RivalStyle? Style { get; }
    }
}
