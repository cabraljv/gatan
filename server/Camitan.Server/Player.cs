using Camitan.Online;

namespace Camitan.Server;

/// <summary>One identity known to the server. It outlives its connection, so a player can come back to a running match.</summary>
internal sealed class Player(string token, string nickname)
{
    public string Token { get; } = token;
    public string Nickname { get; set; } = nickname;
    public IClientConnection? Connection { get; set; }
    public MatchRoom? Room { get; set; }
    public bool WantsBots { get; set; }
    /// <summary>Time without a connection, used to forget identities nobody returns to.</summary>
    public TimeSpan Away { get; set; }

    public void Send(object message) => Connection?.Send(MessageCodec.Encode(message));
}
