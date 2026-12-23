namespace Camitan.Server;

/// <summary>The "Game" section of appsettings.json; environment variables such as <c>Game__TurnSeconds</c> override it.</summary>
public sealed class ServerOptions
{
    public const string Section = "Game";

    /// <summary>Thinking time for one turn; animations and the answers of other players do not use it up.</summary>
    public double TurnSeconds { get; set; } = 60;
    /// <summary>Time to answer a trade offer or to discard.</summary>
    public double ResponseSeconds { get; set; } = 20;
    /// <summary>Turn time for a connected player who let the last two turns expire.</summary>
    public double AbsentTurnSeconds { get; set; } = 15;
    /// <summary>How long a seat waits for a lost connection before a bot plays for it.</summary>
    public double BotTakeoverSeconds { get; set; } = 20;
    /// <summary>With two or more people waiting, bots fill the match after this long.</summary>
    public double QueueFillSeconds { get; set; } = 30;
    /// <summary>Every offer interrupts the turn clock, so a turn allows only this many.</summary>
    public int TradeOffersPerTurn { get; set; } = 6;
    public int VictoryPointTarget { get; set; } = 10;
    public int MaxConnections { get; set; } = 200;
}
