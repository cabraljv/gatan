using System.Security.Cryptography;
using Camitan.Online;

namespace Camitan.Server;

/// <summary>
/// Players, the matchmaking queue, and every running match. All state changes happen here on one thread
/// (<see cref="GameLoop"/>), and time only passes through <see cref="Tick"/>, so tests can play hours in milliseconds.
/// </summary>
public sealed class GameServer(ServerOptions options, ILogger<GameServer> logger)
{
    private static readonly TimeSpan IdentityLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(10);

    private readonly Dictionary<IClientConnection, Player> _connected = [];
    private readonly Dictionary<IClientConnection, TimeSpan> _strangers = [];
    private readonly Dictionary<string, Player> _players = new(StringComparer.Ordinal);
    private readonly List<Player> _queue = [];
    private readonly List<MatchRoom> _rooms = [];
    private double _queueSeconds;

    public int ConnectedPlayers => _connected.Count;
    public int QueuedPlayers => _queue.Count;
    public int RunningMatches => _rooms.Count;
    internal IReadOnlyList<MatchRoom> Rooms => _rooms;

    public void Connected(IClientConnection connection)
    {
        if (_connected.Count + _strangers.Count >= options.MaxConnections)
        {
            Refuse(connection, OnlineErrors.ServerFull);
            return;
        }
        _strangers.Add(connection, TimeSpan.Zero);
    }

    public void Received(IClientConnection connection, string text)
    {
        var message = MessageCodec.Decode(text);
        if (_connected.TryGetValue(connection, out var player)) Handle(player, message);
        else if (_strangers.ContainsKey(connection)) Welcome(connection, message as HelloMessage);
    }

    public void Disconnected(IClientConnection connection)
    {
        _strangers.Remove(connection);
        if (!_connected.Remove(connection, out var player)) return;
        player.Connection = null;
        player.Away = TimeSpan.Zero;
        LeaveQueue(player);
        player.Room?.ConnectionLost(player);
    }

    public void Tick(TimeSpan elapsed)
    {
        foreach (var (connection, waited) in _strangers.ToArray())
        {
            _strangers[connection] = waited + elapsed;
            if (_strangers[connection] < HelloTimeout) continue;
            _strangers.Remove(connection);
            connection.Close();
        }

        if (_queue.Count >= 2)
        {
            _queueSeconds -= elapsed.TotalSeconds;
            if (_queueSeconds <= 0) StartMatch();
        }

        foreach (var room in _rooms.ToArray())
        {
            try
            {
                room.Tick(elapsed);
            }
            catch (Exception exception)
            {
                // One broken match must not stop the others.
                logger.LogError(exception, "Match {Match} failed and was closed.", room.Id);
                CloseRoom(room);
                continue;
            }
            if (room.IsOver || !room.HasPeople) CloseRoom(room);
        }

        foreach (var player in _players.Values.Where(player => player.Connection == null).ToArray())
        {
            player.Away += elapsed;
            if (player.Room == null && player.Away >= IdentityLifetime) _players.Remove(player.Token);
            // Nobody came back: a match kept alive only by absent people ends as well.
            else if (player.Room != null && player.Away >= IdentityLifetime) player.Room.Leave(player);
        }
    }

    private void Welcome(IClientConnection connection, HelloMessage? hello)
    {
        _strangers.Remove(connection);
        if (hello == null || hello.Protocol != MessageCodec.ProtocolVersion)
        {
            Refuse(connection, hello == null ? OnlineErrors.BadRequest : OnlineErrors.OutdatedClient);
            return;
        }
        if (!Nickname.TryNormalize(hello.Nickname, out var nickname))
        {
            Refuse(connection, OnlineErrors.InvalidNickname);
            return;
        }

        if (hello.Token == null || !_players.TryGetValue(hello.Token, out var player))
        {
            player = new Player(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)), nickname);
            _players.Add(player.Token, player);
        }
        else if (player.Connection is { } previous)
        {
            LeaveQueue(player);
            _connected.Remove(previous);
            Refuse(previous, OnlineErrors.OpenedElsewhere);
        }
        // A running match keeps the name its seats were announced with.
        if (player.Room == null) player.Nickname = nickname;
        player.Connection = connection;
        _connected.Add(connection, player);
        player.Send(new WelcomeMessage { Token = player.Token, Nickname = player.Nickname, InMatch = player.Room != null });
        player.Room?.Reconnect(player);
    }

    private void Handle(Player player, object? message)
    {
        switch (message)
        {
            case JoinQueueMessage when player.Room == null && !_queue.Contains(player):
                player.WantsBots = false;
                _queue.Add(player);
                if (_queue.Count == 2) _queueSeconds = options.QueueFillSeconds;
                if (_queue.Count == MatchRoom.SeatCount) StartMatch();
                else SendQueueStatus();
                break;
            case LeaveQueueMessage:
                LeaveQueue(player);
                break;
            case StartWithBotsMessage vote when _queue.Contains(player):
                player.WantsBots = vote.Enabled;
                if (_queue.All(waiting => waiting.WantsBots)) StartMatch();
                else SendQueueStatus();
                break;
            case SubmitCommandMessage command:
                player.Room?.Submit(player, command);
                break;
            case LeaveMatchMessage:
                player.Room?.Leave(player);
                break;
            case null:
                logger.LogWarning("Closed a connection that sent an unknown message.");
                var connection = player.Connection!;
                Disconnected(connection);
                Refuse(connection, OnlineErrors.BadRequest);
                break;
        }
    }

    private void LeaveQueue(Player player)
    {
        if (!_queue.Remove(player)) return;
        if (_queue.Count > 0 && _queue.All(waiting => waiting.WantsBots)) StartMatch();
        else SendQueueStatus();
    }

    private void StartMatch()
    {
        var players = _queue.ToArray();
        _queue.Clear();
        var seed = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));
        var room = new MatchRoom(Guid.NewGuid().ToString("N"), players, options, seed, new Random(RandomNumberGenerator.GetInt32(int.MaxValue)));
        _rooms.Add(room);
        logger.LogInformation("Match {Match} started with {People} people.", room.Id, players.Length);
    }

    private void CloseRoom(MatchRoom room)
    {
        room.Close();
        _rooms.Remove(room);
        logger.LogInformation("Match {Match} closed.", room.Id);
    }

    private void SendQueueStatus()
    {
        var status = new QueueStatusMessage
        {
            Players = _queue.Select(player => player.Nickname).ToArray(),
            SeatCount = MatchRoom.SeatCount,
            BotVotes = _queue.Count(player => player.WantsBots),
            BotsInMilliseconds = _queue.Count >= 2 ? (int)(Math.Max(0, _queueSeconds) * 1000) : null
        };
        foreach (var player in _queue) player.Send(status);
    }

    private static void Refuse(IClientConnection connection, string code)
    {
        connection.Send(MessageCodec.Encode(new ErrorMessage { Code = code }));
        connection.Close();
    }
}
