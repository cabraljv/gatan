using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using Newtonsoft.Json.Linq;

namespace Camitan.Online
{
    /// <summary>One seat of an online match.</summary>
    public sealed class OnlineSeat
    {
        internal OnlineSeat(SeatDocument document)
        {
            Player = new PlayerId(document.Player);
            Nickname = document.Nickname;
            IsBot = document.IsBot;
            IsConnected = document.IsConnected;
        }

        public PlayerId Player { get; }
        public string Nickname { get; }
        public bool IsBot { get; }
        public bool IsConnected { get; }
    }

    /// <summary>
    /// The local player's window into a match that runs on the server. Updates wait until the presentation has caught up
    /// and asks for the next one, so the state never runs ahead of what is on screen.
    /// </summary>
    public sealed class RemoteGameSession : IGameSession
    {
        private readonly Action<SubmitCommandMessage> _send;
        private readonly BoardDefinition _board;
        private readonly RulesConfig _rules;
        private readonly Queue<Update> _pending = new Queue<Update>();
        private Update _current;
        private bool _awaitingAnswer;

        internal RemoteGameSession(MatchStartedMessage started, Action<SubmitCommandMessage> send)
        {
            _send = send ?? throw new ArgumentNullException(nameof(send));
            MatchId = started.MatchId;
            LocalPlayer = new PlayerId(started.Seat);
            Seats = ReadSeats(started.Seats);
            _board = GameWire.DecodeBoard(started.Board ?? throw new FormatException("A match needs a board."));
            _rules = new RulesConfig(victoryPointTarget: started.VictoryPointTarget);
            _current = Read(started.Update ?? throw new FormatException("A match needs a first update."));
        }

        public string MatchId { get; }
        public PlayerId LocalPlayer { get; }
        public IReadOnlyList<OnlineSeat> Seats { get; private set; }
        /// <summary>Updates received but not shown yet.</summary>
        public int PendingUpdates => _pending.Count;
        /// <summary>Decision time left when the shown update was sent, and the full budget it counts down from.</summary>
        public float RemainingSeconds => _current.RemainingSeconds;
        public float TotalSeconds => _current.TotalSeconds;

        /// <summary>A player left, returned, or lost the connection; carries the seats before the change.</summary>
        public event Action<IReadOnlyList<OnlineSeat>>? SeatsChanged;
        /// <summary>The server refused the last decision; the same choices are open again.</summary>
        public event Action? CommandRejected;
        /// <summary>The state jumped after a reconnection, without events to present.</summary>
        public event Action? Resynchronized;

        /// <summary>Empty while the server's answer or an unseen update is outstanding: those choices may no longer hold.</summary>
        public IReadOnlyList<GameCommand> GetLegalCommands(PlayerId player) =>
            player != LocalPlayer || _awaitingAnswer || _pending.Count > 0 ? Array.Empty<GameCommand>() : _current.Legal;

        public PlayerView GetPlayerView(PlayerId player) => player == LocalPlayer
            ? _current.View
            : throw new ArgumentOutOfRangeException(nameof(player), "An online session only knows the local player's view.");

        /// <summary>Sends a decision. Success means it is on its way: its events arrive with a later update.</summary>
        public Result<IReadOnlyList<GameEvent>> SubmitCommand(GameCommand command)
        {
            if (command == null) return Result<IReadOnlyList<GameEvent>>.Failure("A command is required.");
            if (!GetLegalCommands(LocalPlayer).Contains(command))
                return Result<IReadOnlyList<GameEvent>>.Failure("The command is not available right now.");
            _awaitingAnswer = true;
            _send(new SubmitCommandMessage { BasedOn = _current.Sequence, Command = GameCommandCodec.ToJson(command) });
            return Result<IReadOnlyList<GameEvent>>.Success(Array.Empty<GameEvent>());
        }

        /// <summary>Moves to the next received update and returns what happened in it.</summary>
        public bool TryAdvance(out IReadOnlyList<GameEvent> events)
        {
            events = Array.Empty<GameEvent>();
            if (_pending.Count == 0) return false;
            _current = _pending.Dequeue();
            events = _current.Events;
            return true;
        }

        internal void Receive(MatchUpdateMessage message)
        {
            var update = Read(message);
            if (update.Sequence <= Latest.Sequence) return;
            _pending.Enqueue(update);
            _awaitingAnswer = false;
        }

        internal void Receive(SeatsChangedMessage message)
        {
            var before = Seats;
            Seats = ReadSeats(message.Seats);
            SeatsChanged?.Invoke(before);
        }

        internal void Receive(CommandRejectedMessage message)
        {
            if (!_awaitingAnswer || message.BasedOn != _current.Sequence) return;
            _awaitingAnswer = false;
            CommandRejected?.Invoke();
        }

        /// <summary>Takes the server's snapshot after a reconnection; what happened meanwhile is not replayed.</summary>
        internal void Resynchronize(MatchStartedMessage message)
        {
            _pending.Clear();
            _awaitingAnswer = false;
            _current = Read(message.Update ?? throw new FormatException("A match needs an update."));
            Seats = ReadSeats(message.Seats);
            Resynchronized?.Invoke();
        }

        /// <summary>True once a winner was reported, even if that update was not shown yet.</summary>
        internal bool IsDecided => Latest.View.Winner.HasValue;

        private Update Latest => _pending.Count > 0 ? _pending.Last() : _current;

        private static IReadOnlyList<OnlineSeat> ReadSeats(SeatDocument[] seats) => Array.AsReadOnly(seats.Select(seat => new OnlineSeat(seat)).ToArray());

        private Update Read(MatchUpdateMessage message)
        {
            var view = GameWire.DecodeView(message.View ?? throw new FormatException("An update needs a view."), _board, _rules);
            if (view.Viewer != LocalPlayer) throw new FormatException("The update belongs to another seat.");
            return new Update(message.Sequence, view, GameWire.DecodeLegal(message.Legal ?? throw new FormatException("An update needs the legal commands.")),
                GameWire.DecodeEvents(message.Events ?? new JArray()), message.RemainingMilliseconds / 1000f, message.TotalMilliseconds / 1000f);
        }

        private sealed class Update
        {
            public Update(int sequence, PlayerView view, IReadOnlyList<GameCommand> legal, IReadOnlyList<GameEvent> events, float remaining, float total)
            {
                Sequence = sequence;
                View = view;
                Legal = legal;
                Events = events;
                RemainingSeconds = remaining;
                TotalSeconds = total;
            }

            public int Sequence { get; }
            public PlayerView View { get; }
            public IReadOnlyList<GameCommand> Legal { get; }
            public IReadOnlyList<GameEvent> Events { get; }
            public float RemainingSeconds { get; }
            public float TotalSeconds { get; }
        }
    }
}
