#nullable enable
using System;
using Camitan.Online;
using Camitan.Presentation.UI;
using UnityEngine;

namespace Camitan.App
{
    /// <summary>Connects the online menu to the game server: identity, queue, and the way back into a running match.</summary>
    public sealed class OnlinePlay : IDisposable
    {
        public const string TokenKey = "Gatan.Online.Token";
        public const string NicknameKey = "Gatan.Online.Nickname";
        /// <summary>Present while the player has a seat, so a reloaded page returns to it.</summary>
        public const string PlayingKey = "Gatan.Online.Playing";

        private readonly OnlineClient _client;
        private readonly MenuController _menus;
        private bool _returning;
        private bool _wantsBots;
        private float? _botsIn;
        private int? _shownSeconds;

        public OnlinePlay(Uri server, MenuController menus)
        {
            _menus = menus != null ? menus : throw new ArgumentNullException(nameof(menus));
            _client = new OnlineClient(() => OnlineTransport.Open(server), PlayerPrefs.GetString(TokenKey, null));
            _client.IdentityChanged += () => Store(TokenKey, _client.Token!);
            _client.StatusChanged += HandleStatus;
            _client.QueueChanged += () =>
            {
                _botsIn = _client.Queue?.SecondsUntilBots;
                ShowQueue();
            };
            _client.MatchStarted += match =>
            {
                _returning = false;
                Store(PlayingKey, match.MatchId);
                MatchStarted?.Invoke(match);
            };
            _client.MatchLost += () => End(MenuTextKeys.OnlineErrorMatchOver);
            _client.Failed += code => End(ErrorText(code));
            _menus.Nickname = PlayerPrefs.GetString(NicknameKey, string.Empty);
            _menus.QueueRequested += JoinQueue;
            _menus.QueueLeft += LeaveQueue;
            _menus.StartWithBotsRequested += StartWithBots;
        }

        public event Action<RemoteGameSession>? MatchStarted;
        /// <summary>The match cannot go on; the online menu already shows why.</summary>
        public event Action? MatchEnded;

        public bool IsReconnecting => _client.IsReconnecting;

        /// <summary>
        /// The server's WebSocket next to the page the player was loaded from, or <paramref name="fallback"/> outside a browser.
        /// </summary>
        public static Uri ServerAddress(string? pageUrl, string fallback)
        {
            if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var page) || page.Scheme != Uri.UriSchemeHttp && page.Scheme != Uri.UriSchemeHttps)
                return new Uri(fallback);
            var socket = new Uri(page, "ws");
            var scheme = page.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
            return new Uri($"{scheme}://{socket.Authority}{socket.AbsolutePath}");
        }

        /// <summary>Reconnects when the last session ended in the middle of a match.</summary>
        public bool TryReturnToMatch()
        {
            if (!PlayerPrefs.HasKey(PlayingKey) || !Nickname.TryNormalize(PlayerPrefs.GetString(NicknameKey), out var nickname)) return false;
            _returning = true;
            _client.Connect(nickname);
            ShowQueue();
            return true;
        }

        public void Update(float deltaSeconds)
        {
            _client.Poll(deltaSeconds);
            if (_client.Status != OnlineStatus.Queued || !_botsIn.HasValue) return;
            _botsIn = Mathf.Max(0f, _botsIn.Value - deltaSeconds);
            if (_shownSeconds != Mathf.CeilToInt(_botsIn.Value)) ShowQueue();
        }

        /// <summary>The match reached its end; reloading the page starts at the menu again.</summary>
        public void MatchFinished() => PlayerPrefs.DeleteKey(PlayingKey);

        public void LeaveMatch()
        {
            MatchFinished();
            _client.LeaveMatch();
            _client.Disconnect();
        }

        /// <summary>Leaves the finished match and queues again under the same nickname.</summary>
        public void FindAnotherMatch()
        {
            MatchFinished();
            _client.LeaveMatch();
            JoinQueue(PlayerPrefs.GetString(NicknameKey));
        }

        public void Dispose()
        {
            _menus.QueueRequested -= JoinQueue;
            _menus.QueueLeft -= LeaveQueue;
            _menus.StartWithBotsRequested -= StartWithBots;
            _client.Dispose();
        }

        private void JoinQueue(string input)
        {
            if (!Nickname.TryNormalize(input, out var nickname))
            {
                _menus.ShowOnlineEntry(MenuTextKeys.OnlineErrorNickname);
                return;
            }
            _menus.Nickname = nickname;
            Store(NicknameKey, nickname);
            _returning = false;
            _wantsBots = false;
            _client.Connect(nickname);
            _client.JoinQueue();
            ShowQueue();
        }

        private void LeaveQueue()
        {
            _returning = false;
            _client.LeaveQueue();
            _client.Disconnect();
        }

        private void StartWithBots(bool enabled)
        {
            _wantsBots = enabled;
            _client.StartWithBots(enabled);
            ShowQueue();
        }

        private void HandleStatus()
        {
            if (_client.Match != null) return;
            if (_client.Status == OnlineStatus.Connecting || _client.Status == OnlineStatus.Queued) ShowQueue();
            // Connected to return to a match, but the server no longer has it.
            else if (_client.Status == OnlineStatus.Idle && _returning) End(MenuTextKeys.OnlineErrorMatchOver);
        }

        private void End(string errorKey)
        {
            _returning = false;
            MatchFinished();
            _client.Disconnect();
            MatchEnded?.Invoke();
            _menus.ShowOnlineEntry(errorKey);
        }

        private void ShowQueue()
        {
            var queued = _client.Status == OnlineStatus.Queued;
            _shownSeconds = queued && _botsIn.HasValue ? Mathf.CeilToInt(_botsIn.Value) : (int?)null;
            _menus.ShowOnlineQueue(new OnlineMenuState
            {
                IsQueued = queued && _client.Queue != null,
                StatusKey = _client.FailedAttempts > 0 ? MenuTextKeys.OnlineRetrying
                    : _returning ? MenuTextKeys.OnlineReturning : MenuTextKeys.OnlineConnecting,
                Players = _client.Queue?.Players ?? Array.Empty<string>(),
                SeatCount = _client.Queue?.SeatCount ?? 4,
                BotVotes = _client.Queue?.BotVotes ?? 0,
                WantsBots = _wantsBots,
                SecondsUntilBots = _shownSeconds
            });
        }

        private static string ErrorText(string code) => code switch
        {
            OnlineErrors.InvalidNickname => MenuTextKeys.OnlineErrorNickname,
            OnlineErrors.OutdatedClient => MenuTextKeys.OnlineErrorOutdated,
            OnlineErrors.OpenedElsewhere => MenuTextKeys.OnlineErrorElsewhere,
            OnlineErrors.ServerFull => MenuTextKeys.OnlineErrorFull,
            _ => MenuTextKeys.OnlineErrorConnection
        };

        private static void Store(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }
    }
}
