#nullable enable
using Camitan.Game.Rules;

namespace Camitan.Presentation.Audio
{
    /// <summary>Every sound of the game; clip names live in <see cref="SoundCues.ClipName"/>.</summary>
    public enum SoundCue
    {
        None, Click, Open, Whoosh, Strike, Plank, VillageDone, TownDone, RoadDone, Dice, Gain, Trade, Card, Bandit, Steal, Turn, Win, Lose
    }

    /// <summary>Which sound a domain event makes. Building sounds come from the board's action sequence instead.</summary>
    public static class SoundCues
    {
        public static SoundCue For(GameEvent gameEvent, PlayerId listener)
        {
            switch (gameEvent)
            {
                case DiceRolledEvent _: return SoundCue.Dice;
                case MaritimeTradeCompletedEvent _: return SoundCue.Trade;
                case DomesticTradeResolvedEvent resolved: return resolved.Accepted ? SoundCue.Trade : SoundCue.None;
                case OpenTradeClosedEvent closed: return closed.Partner.HasValue ? SoundCue.Trade : SoundCue.None;
                case DevelopmentCardPurchasedEvent _:
                case DevelopmentCardPlayedEvent _: return SoundCue.Card;
                case BanditMovedEvent _: return SoundCue.Bandit;
                case ResourceStolenEvent _: return SoundCue.Steal;
                case TurnEndedEvent ended: return ended.NextPlayer == listener ? SoundCue.Turn : SoundCue.None;
                case GameWonEvent won: return won.PlayerId == listener ? SoundCue.Win : SoundCue.Lose;
                default: return SoundCue.None;
            }
        }

        /// <summary>Entry name in the content sound theme.</summary>
        public static string ClipName(SoundCue cue)
        {
            switch (cue)
            {
                case SoundCue.VillageDone: return "village_done";
                case SoundCue.TownDone: return "town_done";
                case SoundCue.RoadDone: return "road_done";
                default: return cue.ToString().ToLowerInvariant();
            }
        }
    }
}
