using System.Collections.Generic;
using Camitan.Game.Rules;

namespace Camitan.Bots
{
    /// <summary>Selects one command from the legal actions visible to a player.</summary>
    public interface IBotStrategy
    {
        GameCommand Decide(PlayerView view, IReadOnlyList<GameCommand> legalCommands, BotContext context);
    }
}
