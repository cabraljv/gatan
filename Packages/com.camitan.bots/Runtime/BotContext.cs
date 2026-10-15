using System;
using Camitan.Foundation.Randomness;

namespace Camitan.Bots
{
    public enum BotPersonality
    {
        Balanced,
        Builder,
        Merchant,
        Warlord
    }

    /// <summary>Deterministic per-bot decision state supplied by the session.</summary>
    public sealed class BotContext
    {
        private DeterministicRandom _random;

        public BotContext(ulong seed, BotPersonality personality = BotPersonality.Balanced)
        {
            if (!Enum.IsDefined(typeof(BotPersonality), personality)) throw new ArgumentOutOfRangeException(nameof(personality));
            _random = new DeterministicRandom(seed);
            Personality = personality;
        }

        public BotPersonality Personality { get; }

        internal int NextInt(int exclusiveMax) => _random.NextInt(exclusiveMax);
    }
}
