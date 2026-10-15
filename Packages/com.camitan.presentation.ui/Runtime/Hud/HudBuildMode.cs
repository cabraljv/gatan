#nullable enable
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>The board-target action the player picked in the main phase. Nothing is highlighted in <see cref="None"/>.</summary>
    public enum HudBuildMode { None, Road, Village, Town }

    /// <summary>Entries of the build bar.</summary>
    public enum HudBuildKind { Road, Village, Town, DevelopmentCard }

    /// <summary>One build-bar entry: its cost, whether the hand covers it, and whether the session lists it as legal.</summary>
    public sealed class HudBuildOption
    {
        public HudBuildOption(HudBuildKind kind, IReadOnlyDictionary<ResourceType, int> cost, bool isAffordable, bool isLegal)
        {
            Kind = kind;
            Cost = cost;
            IsAffordable = isAffordable;
            IsLegal = isLegal;
        }

        public HudBuildKind Kind { get; }
        /// <summary>Cost in resource order, only resources with a positive amount.</summary>
        public IReadOnlyDictionary<ResourceType, int> Cost { get; }
        public bool IsAffordable { get; }
        public bool IsLegal { get; }
    }

    /// <summary>One held development card type.</summary>
    public sealed class HudDevelopmentCard
    {
        public HudDevelopmentCard(DevelopmentCardType type, int count, int newCount, bool canPlay)
        {
            Type = type;
            Count = count;
            NewCount = newCount;
            CanPlay = canPlay;
        }

        public DevelopmentCardType Type { get; }
        /// <summary>All held cards of this type, including ones bought this turn.</summary>
        public int Count { get; }
        /// <summary>Cards bought this turn; they become playable next turn.</summary>
        public int NewCount { get; }
        /// <summary>True when the session lists a play command for this card type.</summary>
        public bool CanPlay { get; }
    }

    /// <summary>Selects which legal commands the board should highlight (spec: .docs/design/07-hud-and-menus.md, "Build mode").</summary>
    public static class HudHighlights
    {
        /// <summary>
        /// Setup targets, bandit hexes, and road crew paths are highlighted automatically; in the main phase only the
        /// targets of the chosen build mode are highlighted, and nothing when no mode is active.
        /// </summary>
        public static IReadOnlyList<GameCommand> Select(IReadOnlyList<GameCommand> legal, GamePhase phase, HudBuildMode mode)
        {
            var setup = legal.Where(command => command is PlaceSetupSettlementCommand || command is PlaceSetupRoadCommand).ToArray();
            if (setup.Length > 0) return setup;
            var bandit = legal.OfType<MoveBanditCommand>().Cast<GameCommand>().ToArray();
            if (bandit.Length > 0) return bandit;
            if (phase == GamePhase.PlayingRoadBuilding) return legal.OfType<BuildRoadCommand>().Cast<GameCommand>().ToArray();
            switch (mode)
            {
                case HudBuildMode.Road: return legal.OfType<BuildRoadCommand>().Cast<GameCommand>().ToArray();
                case HudBuildMode.Village: return legal.OfType<BuildSettlementCommand>().Cast<GameCommand>().ToArray();
                case HudBuildMode.Town: return legal.OfType<UpgradeSettlementToCityCommand>().Cast<GameCommand>().ToArray();
                default: return System.Array.Empty<GameCommand>();
            }
        }

        /// <summary>True when <paramref name="mode"/> still has at least one legal target.</summary>
        public static bool IsAvailable(IReadOnlyList<GameCommand> legal, HudBuildMode mode)
        {
            switch (mode)
            {
                case HudBuildMode.Road: return legal.OfType<BuildRoadCommand>().Any();
                case HudBuildMode.Village: return legal.OfType<BuildSettlementCommand>().Any();
                case HudBuildMode.Town: return legal.OfType<UpgradeSettlementToCityCommand>().Any();
                default: return true;
            }
        }
    }
}
