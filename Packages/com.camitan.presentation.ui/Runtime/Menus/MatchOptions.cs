#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Camitan.Presentation.UI
{
    /// <summary>Board generator the player picks on the new game screen.</summary>
    public enum BoardKind
    {
        Starter,
        BalancedRandom
    }

    /// <summary>Play style of one rival seat; the app maps it to a bot personality.</summary>
    public enum RivalStyle
    {
        Balanced,
        Builder,
        Merchant,
        Warlord
    }

    /// <summary>Choices from the new game screen. The app turns them into a match setup.</summary>
    public sealed class MatchOptions
    {
        public const int MinVictoryPointTarget = 8;
        public const int MaxVictoryPointTarget = 12;
        public const int DefaultVictoryPointTarget = 10;
        public const int RivalCount = 3;

        /// <summary>Starter board, a fresh random seed, 10 victory points, rivals Balanced/Builder/Merchant.</summary>
        public MatchOptions()
        {
        }

        public BoardKind Board { get; set; } = BoardKind.Starter;
        public ulong Seed { get; set; } = NewRandomSeed();
        public int VictoryPointTarget { get; set; } = DefaultVictoryPointTarget;
        /// <summary>Exactly <see cref="RivalCount"/> styles, in seat order after the human seat.</summary>
        public IReadOnlyList<RivalStyle> Rivals { get; set; } = new[] { RivalStyle.Balanced, RivalStyle.Builder, RivalStyle.Merchant };

        /// <summary>True when the board, VP target (8–12), and the three rival styles are all valid.</summary>
        public bool IsValid => Validate().Count == 0;

        /// <summary>Human-readable (editor-facing, not localized) problems; empty when valid.</summary>
        public IReadOnlyList<string> Validate()
        {
            var problems = new List<string>();
            if (!Enum.IsDefined(typeof(BoardKind), Board)) problems.Add($"Unknown board kind {Board}.");
            if (VictoryPointTarget < MinVictoryPointTarget || VictoryPointTarget > MaxVictoryPointTarget)
                problems.Add($"Victory point target must be between {MinVictoryPointTarget} and {MaxVictoryPointTarget}.");
            if (Rivals == null || Rivals.Count != RivalCount) problems.Add($"Exactly {RivalCount} rival styles are required.");
            else if (Rivals.Any(style => !Enum.IsDefined(typeof(RivalStyle), style))) problems.Add("Unknown rival style.");
            return problems;
        }

        public MatchOptions Clone() => new MatchOptions
        {
            Board = Board,
            Seed = Seed,
            VictoryPointTarget = VictoryPointTarget,
            Rivals = (Rivals ?? Array.Empty<RivalStyle>()).ToArray()
        };

        /// <summary>Clamps a requested target into the allowed 8–12 range.</summary>
        public static int ClampVictoryPointTarget(int target) =>
            Math.Max(MinVictoryPointTarget, Math.Min(MaxVictoryPointTarget, target));

        /// <summary>A non-deterministic seed for a new match (presentation-side; rules stay seeded).</summary>
        public static ulong NewRandomSeed() => BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);

        /// <summary>
        /// Reads the seed text field: digits parse as a number, any other text hashes deterministically
        /// (FNV-1a over UTF-16 code units), and blank text yields null (meaning "pick a random seed").
        /// </summary>
        public static ulong? ParseSeed(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var trimmed = text!.Trim();
            if (ulong.TryParse(trimmed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number))
                return number;
            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            var hash = offset;
            foreach (var character in trimmed)
            {
                hash ^= character;
                hash *= prime;
            }
            return hash;
        }
    }
}
