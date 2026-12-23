using System;
using System.Collections.Generic;

namespace Camitan.Online
{
    public enum OnlineStatus
    {
        /// <summary>No connection and none wanted.</summary>
        Offline,
        /// <summary>Opening the first connection or restoring a lost one.</summary>
        Connecting,
        /// <summary>Connected, neither waiting nor playing.</summary>
        Idle,
        Queued,
        InMatch
    }

    /// <summary>Who waits in the queue, as last reported by the server.</summary>
    public sealed class QueueStatus
    {
        internal QueueStatus(QueueStatusMessage message)
        {
            Players = Array.AsReadOnly(message.Players);
            SeatCount = message.SeatCount;
            BotVotes = message.BotVotes;
            SecondsUntilBots = message.BotsInMilliseconds / 1000f;
        }

        public IReadOnlyList<string> Players { get; }
        public int SeatCount { get; }
        public int BotVotes { get; }
        /// <summary>Time until bots fill the match, or null while the queue waits for more people.</summary>
        public float? SecondsUntilBots { get; }
    }

    /// <summary>
    /// The player's connection to the game server: identity, queue, and match. Call <see cref="Poll"/> every frame; every
    /// event is raised from there. A lost connection is retried until <see cref="Disconnect"/> or a server error.
    /// </summary>
    public sealed class OnlineClient : IDisposable
    {
        private const float FirstRetrySeconds = 1f;
        private const float LongestRetrySeconds = 10f;
        private const float ConnectTimeoutSeconds = 12f;

        private readonly Func<IOnlineTransport> _openTransport;
        private IOnlineTransport? _transport;
        private string _nickname = string.Empty;
        private bool _wanted;
        private bool _helloSent;
        private bool _welcomed;
        private bool _wantsQueue;
        private bool _wantsBots;
        private float _connectingSeconds;
        private float _retrySeconds;
        private float _nextRetrySeconds = FirstRetrySeconds;
        private OnlineStatus _status = OnlineStatus.Offline;

        public OnlineClient(Func<IOnlineTransport> openTransport, string? token = null)
        {
            _openTransport = openTransport ?? throw new ArgumentNullException(nameof(openTransport));
            Token = token;
        }

        /// <summary>Secret that identifies this player to the server. Store it to come back to a match after a restart.</summary>
        public string? Token { get; private set; }
        public OnlineStatus Status => _status;
        /// <summary>True when an established connection was lost and is being restored.</summary>
        public bool IsReconnecting { get; private set; }
        /// <summary>Connection attempts that failed since the server last answered.</summary>
        public int FailedAttempts { get; private set; }
        public QueueStatus? Queue { get; private set; }
        public RemoteGameSession? Match { get; private set; }

        public event Action? StatusChanged;
        public event Action? QueueChanged;
        /// <summary>The server assigned an identity; store <see cref="Token"/>.</summary>
        public event Action? IdentityChanged;
        public event Action<RemoteGameSession>? MatchStarted;
        /// <summary>The match this client expected to return to is over.</summary>
        public event Action? MatchLost;
        /// <summary>The server ended the connection for good, with a code of <see cref="OnlineErrors"/>.</summary>
        public event Action<string>? Failed;

        /// <summary>Connects as <paramref name="nickname"/>; a match in progress resumes by itself.</summary>
        public void Connect(string nickname)
        {
            if (!Nickname.TryNormalize(nickname, out var normalized)) throw new ArgumentException("The nickname is not valid.", nameof(nickname));
            if (_wanted && normalized == _nickname) return;
            CloseTransport();
            _nickname = normalized;
            _wanted = true;
            FailedAttempts = 0;
            _nextRetrySeconds = FirstRetrySeconds;
            Open();
        }

        /// <summary>Joins the queue, now or as soon as the connection is ready.</summary>
        public void JoinQueue()
        {
            _wantsQueue = true;
            _wantsBots = false;
            if (_welcomed && Match == null) EnterQueue();
        }

        public void LeaveQueue()
        {
            _wantsQueue = false;
            _wantsBots = false;
            Queue = null;
            if (_status != OnlineStatus.Queued) return;
            Send(new LeaveQueueMessage());
            SetStatus(OnlineStatus.Idle);
        }

        /// <summary>Votes for bots in the empty seats; the match starts once everyone waiting agrees.</summary>
        public void StartWithBots(bool enabled)
        {
            _wantsBots = enabled;
            if (_status == OnlineStatus.Queued) Send(new StartWithBotsMessage { Enabled = enabled });
        }

        /// <summary>Gives the seat to a bot for the rest of the match, or closes a finished one.</summary>
        public void LeaveMatch()
        {
            if (Match == null) return;
            Match = null;
            Send(new LeaveMatchMessage());
            if (_welcomed) SetStatus(OnlineStatus.Idle);
        }

        public void Disconnect()
        {
            _wanted = false;
            _wantsQueue = false;
            _wantsBots = false;
            IsReconnecting = false;
            Queue = null;
            Match = null;
            CloseTransport();
            SetStatus(OnlineStatus.Offline);
        }

        /// <summary>Moves messages and retries; <paramref name="deltaSeconds"/> is real time since the last call.</summary>
        public void Poll(float deltaSeconds)
        {
            if (!_wanted) return;
            if (_transport == null)
            {
                _retrySeconds -= deltaSeconds;
                if (_retrySeconds <= 0f) Open();
                return;
            }
            if (_transport.State == TransportState.Open && !_helloSent)
            {
                _helloSent = true;
                Send(new HelloMessage { Protocol = MessageCodec.ProtocolVersion, Nickname = _nickname, Token = Token });
            }
            if (!_welcomed) _connectingSeconds += deltaSeconds;
            // A handler may close the connection, so the transport is read again for every message.
            while (_transport != null && _transport.TryReceive(out var text)) Handle(MessageCodec.Decode(text));
            if (_transport != null && (_transport.State == TransportState.Closed || !_welcomed && _connectingSeconds > ConnectTimeoutSeconds)) ConnectionLost();
        }

        public void Dispose() => Disconnect();

        private void Handle(object? message)
        {
            switch (message)
            {
                case WelcomeMessage welcome: Welcome(welcome); break;
                case QueueStatusMessage queue when _wantsQueue && Match == null:
                    Queue = new QueueStatus(queue);
                    QueueChanged?.Invoke();
                    break;
                case MatchStartedMessage started: StartMatch(started); break;
                case MatchUpdateMessage update: Match?.Receive(update); break;
                case SeatsChangedMessage seats: Match?.Receive(seats); break;
                case CommandRejectedMessage rejected: Match?.Receive(rejected); break;
                case ErrorMessage error:
                    Disconnect();
                    Failed?.Invoke(error.Code);
                    break;
            }
        }

        private void Welcome(WelcomeMessage welcome)
        {
            _welcomed = true;
            IsReconnecting = false;
            FailedAttempts = 0;
            _nextRetrySeconds = FirstRetrySeconds;
            if (Token != welcome.Token)
            {
                Token = welcome.Token;
                IdentityChanged?.Invoke();
            }
            if (welcome.InMatch) return;
            var lost = Match != null && !Match.IsDecided;
            if (lost) Match = null;
            if (Match != null) SetStatus(OnlineStatus.InMatch);
            else if (_wantsQueue) EnterQueue();
            else SetStatus(OnlineStatus.Idle);
            if (lost) MatchLost?.Invoke();
        }

        private void EnterQueue()
        {
            Queue = null;
            Send(new JoinQueueMessage());
            if (_wantsBots) Send(new StartWithBotsMessage { Enabled = true });
            SetStatus(OnlineStatus.Queued);
        }

        private void StartMatch(MatchStartedMessage started)
        {
            _wantsQueue = false;
            _wantsBots = false;
            Queue = null;
            if (Match != null && Match.MatchId == started.MatchId)
            {
                SetStatus(OnlineStatus.InMatch);
                Match.Resynchronize(started);
                return;
            }
            Match = new RemoteGameSession(started, message => Send(message));
            SetStatus(OnlineStatus.InMatch);
            MatchStarted?.Invoke(Match);
        }

        private void Open()
        {
            _helloSent = false;
            _welcomed = false;
            _connectingSeconds = 0f;
            _transport = _openTransport();
            SetStatus(OnlineStatus.Connecting);
        }

        private void ConnectionLost()
        {
            IsReconnecting |= _welcomed;
            FailedAttempts++;
            CloseTransport();
            _retrySeconds = _nextRetrySeconds;
            _nextRetrySeconds = Math.Min(LongestRetrySeconds, _nextRetrySeconds * 2f);
            _status = OnlineStatus.Connecting;
            StatusChanged?.Invoke();
        }

        private void CloseTransport()
        {
            _transport?.Dispose();
            _transport = null;
            _welcomed = false;
        }

        private void Send(object message) => _transport?.Send(MessageCodec.Encode(message));

        private void SetStatus(OnlineStatus status)
        {
            if (_status == status) return;
            _status = status;
            StatusChanged?.Invoke();
        }
    }
}
