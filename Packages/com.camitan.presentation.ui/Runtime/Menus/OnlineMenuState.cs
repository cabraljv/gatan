#nullable enable
using System;
using System.Collections.Generic;

namespace Camitan.Presentation.UI
{
    /// <summary>What the online screen's waiting panel shows; the app rebuilds it whenever something changes.</summary>
    public sealed class OnlineMenuState
    {
        /// <summary>True once the player is in the queue; before that the panel says <see cref="StatusKey"/>.</summary>
        public bool IsQueued { get; set; }
        /// <summary>What happens while not queued yet (connecting, or returning to a match).</summary>
        public string StatusKey { get; set; } = MenuTextKeys.OnlineConnecting;
        public IReadOnlyList<string> Players { get; set; } = Array.Empty<string>();
        public int SeatCount { get; set; } = 4;
        public int BotVotes { get; set; }
        public bool WantsBots { get; set; }
        /// <summary>Whole seconds until bots fill the match, or null while the queue waits for more people.</summary>
        public int? SecondsUntilBots { get; set; }
    }
}
