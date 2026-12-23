using Camitan.Online;

namespace Camitan.Server.Tests;

/// <summary>A real <see cref="OnlineClient"/> wired to a <see cref="GameServer"/> in memory, keeping every frame it was sent.</summary>
internal sealed class TestPlayer : IDisposable
{
    private readonly GameServer _server;

    public TestPlayer(GameServer server, string name, string? token = null)
    {
        _server = server;
        Client = new OnlineClient(() => Line = new MemoryLine(_server, Frames), token);
        Client.Failed += code => Error = code;
        Client.Connect(name);
        Client.Poll(0.01f);
        Client.Poll(0.01f);
    }

    public OnlineClient Client { get; }
    public MemoryLine? Line { get; private set; }
    public List<string> Frames { get; } = [];
    public string? Error { get; private set; }
    public RemoteGameSession Match => Client.Match ?? throw new InvalidOperationException("Not in a match.");

    public void Poll() => Client.Poll(0.01f);

    /// <summary>Shows every received update at once.</summary>
    public void CatchUp()
    {
        Poll();
        while (Client.Match != null && Client.Match.TryAdvance(out _)) { }
    }

    public void Dispose() => Client.Dispose();

    internal sealed class MemoryLine : IOnlineTransport, IClientConnection
    {
        private readonly GameServer _server;
        private readonly List<string> _frames;
        private readonly Queue<string> _incoming = new();

        public MemoryLine(GameServer server, List<string> frames)
        {
            _server = server;
            _frames = frames;
            State = TransportState.Open;
            server.Connected(this);
        }

        public TransportState State { get; private set; }

        void IOnlineTransport.Send(string message) => _server.Received(this, message);

        void IClientConnection.Send(string message)
        {
            _frames.Add(message);
            _incoming.Enqueue(message);
        }

        void IClientConnection.Close() => State = TransportState.Closed;

        public bool TryReceive(out string message) => _incoming.TryDequeue(out message!);

        /// <summary>Cuts the line as a lost network would.</summary>
        public void Dispose()
        {
            State = TransportState.Closed;
            _server.Disconnected(this);
        }
    }
}
