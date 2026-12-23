using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;
using Camitan.Session;
using NUnit.Framework;

namespace Camitan.Online.Tests
{
    public sealed class OnlineClientTests
    {
        private readonly List<FakeTransport> _opened = new List<FakeTransport>();
        private OnlineClient _client = null!;

        private FakeTransport Line => _opened[_opened.Count - 1];

        [SetUp]
        public void SetUp()
        {
            _opened.Clear();
            _client = new OnlineClient(() =>
            {
                _opened.Add(new FakeTransport());
                return Line;
            });
        }

        [TearDown]
        public void TearDown() => _client.Dispose();

        [Test]
        public void ConnectingIntroducesThePlayerAndEntersTheQueueOnceWelcomed()
        {
            var identities = 0;
            _client.IdentityChanged += () => identities++;
            _client.Connect(" Bia ");
            _client.JoinQueue();
            _client.Poll(0.1f);
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Connecting));
            Assert.That(Line.Sent, Is.Empty);

            Line.State = TransportState.Open;
            _client.Poll(0.1f);
            var hello = Line.Sent.OfType<HelloMessage>().Single();
            Assert.That((hello.Nickname, hello.Token, hello.Protocol), Is.EqualTo(("Bia", (string?)null, MessageCodec.ProtocolVersion)));

            Line.Receive(new WelcomeMessage { Token = "secret", Nickname = "Bia" });
            _client.Poll(0.1f);
            Assert.That(_client.Token, Is.EqualTo("secret"));
            Assert.That(identities, Is.EqualTo(1));
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Queued));
            Assert.That(Line.Sent.Last(), Is.TypeOf<JoinQueueMessage>());
        }

        [Test]
        public void QueueReportsVotesAndLeavingTellTheServer()
        {
            Welcome();
            _client.JoinQueue();
            Line.Receive(new QueueStatusMessage { Players = new[] { "Bia", "Leo" }, SeatCount = 4, BotVotes = 1, BotsInMilliseconds = 12500 });
            _client.Poll(0.1f);
            Assert.That(_client.Queue!.Players, Is.EqualTo(new[] { "Bia", "Leo" }));
            Assert.That((_client.Queue.SeatCount, _client.Queue.BotVotes, _client.Queue.SecondsUntilBots), Is.EqualTo((4, 1, (float?)12.5f)));

            _client.StartWithBots(true);
            Assert.That(((StartWithBotsMessage)Line.Sent.Last()).Enabled, Is.True);
            _client.LeaveQueue();
            Assert.That(Line.Sent.Last(), Is.TypeOf<LeaveQueueMessage>());
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Idle));
            Assert.That(_client.Queue, Is.Null);
        }

        [Test]
        public void LostConnectionsAreRetriedWithGrowingPausesAndTheTokenAndTheQueueAreRestored()
        {
            Welcome();
            _client.JoinQueue();
            _client.StartWithBots(true);
            Line.State = TransportState.Closed;
            _client.Poll(0.1f);
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Connecting));
            Assert.That(_client.IsReconnecting, Is.True);
            _client.Poll(0.5f);
            Assert.That(_opened, Has.Count.EqualTo(1));
            _client.Poll(0.6f);
            Assert.That(_opened, Has.Count.EqualTo(2));

            Line.State = TransportState.Closed;
            _client.Poll(0.1f);
            _client.Poll(1.5f);
            Assert.That(_opened, Has.Count.EqualTo(2), "The second pause is longer.");
            _client.Poll(0.6f);
            Assert.That(_opened, Has.Count.EqualTo(3));

            Welcome(connect: false);
            Assert.That(Line.Sent.OfType<HelloMessage>().Single().Token, Is.EqualTo("secret"));
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Queued));
            Assert.That(_client.IsReconnecting, Is.False);
            Assert.That(Line.Sent.OfType<StartWithBotsMessage>().Single().Enabled, Is.True);
        }

        [Test]
        public void AServerThatNeverAnswersCountsAsALostConnection()
        {
            _client.Connect("Bia");
            _client.Poll(13f);
            Assert.That(Line.Disposed, Is.True);
            Assert.That(_client.IsReconnecting, Is.False);
            _client.Poll(1.1f);
            Assert.That(_opened, Has.Count.EqualTo(2));
        }

        [Test]
        public void ServerErrorsEndTheConnectionForGood()
        {
            string? code = null;
            _client.Failed += failure => code = failure;
            Welcome();
            Line.Receive(new ErrorMessage { Code = OnlineErrors.OpenedElsewhere });
            Line.Receive(new ErrorMessage { Code = "never read" });
            _client.Poll(0.1f);
            Assert.That(code, Is.EqualTo(OnlineErrors.OpenedElsewhere));
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Offline));
            _client.Poll(60f);
            Assert.That(_opened, Has.Count.EqualTo(1));
            Assert.Throws<ArgumentException>(() => _client.Connect("<b>"));
        }

        [Test]
        public void MatchesArePlayedThroughUpdatesOneAtATime()
        {
            var server = GameWireTests.CreateSession(3UL);
            var match = StartMatch(server, out var rejected);
            var me = match.LocalPlayer;
            Assert.That(match.Seats.Select(seat => seat.Nickname), Is.EqualTo(new[] { "Bia", "Leo", "Luna", "Nino" }));
            Assert.That((match.RemainingSeconds, match.TotalSeconds), Is.EqualTo((42f, 60f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => match.GetPlayerView(new PlayerId(1)));
            Assert.That(match.GetLegalCommands(new PlayerId(1)), Is.Empty);
            Assert.That(match.SubmitCommand(null!).IsFailure, Is.True);
            Assert.That(match.SubmitCommand(new EndTurnCommand(me)).IsFailure, Is.True);

            var village = match.GetLegalCommands(me)[0];
            Assert.That(match.SubmitCommand(village).Value, Is.Empty);
            Assert.That(match.GetLegalCommands(me), Is.Empty, "Nothing may be decided until the server answers.");
            var sent = Line.Sent.OfType<SubmitCommandMessage>().Single();
            Assert.That(sent.BasedOn, Is.EqualTo(0));
            Assert.That(GameCommandCodec.FromJson(sent.Command!), Is.EqualTo(village));

            Line.Receive(new CommandRejectedMessage { BasedOn = 0 });
            Line.Receive(new CommandRejectedMessage { BasedOn = 0 });
            _client.Poll(0.1f);
            Assert.That(rejected(), Is.EqualTo(1));
            Assert.That(match.GetLegalCommands(me), Is.Not.Empty);

            match.SubmitCommand(village);
            var first = server.SubmitCommand(village).Value;
            Line.Receive(Update(server, 1, first));
            var second = server.SubmitCommand(server.GetLegalCommands(me)[0]).Value;
            Line.Receive(Update(server, 2, second));
            Line.Receive(Update(server, 2, second));
            _client.Poll(0.1f);
            Assert.That(match.PendingUpdates, Is.EqualTo(2), "Repeated updates are dropped.");
            Assert.That(match.GetPlayerView(me).Players[0].Settlements, Is.Empty, "The view waits for the presentation.");
            Assert.That(match.TryAdvance(out var events), Is.True);
            Assert.That(events.Single(), Is.TypeOf<SetupSettlementPlacedEvent>());
            Assert.That(match.GetLegalCommands(me), Is.Empty, "Another update is still unseen.");
            Assert.That(match.TryAdvance(out _), Is.True);
            Assert.That(match.TryAdvance(out _), Is.False);
            Assert.That(match.GetPlayerView(me).Players[0].Roads, Has.Count.EqualTo(1));
        }

        [Test]
        public void SeatChangesAndReconnectionsReachTheRunningMatch()
        {
            var server = GameWireTests.CreateSession(3UL);
            var match = StartMatch(server, out _);
            IReadOnlyList<OnlineSeat>? before = null;
            var resynchronized = 0;
            match.SeatsChanged += seats => before = seats;
            match.Resynchronized += () => resynchronized++;

            var seats = Seats();
            seats[1].IsConnected = false;
            Line.Receive(new SeatsChangedMessage { Seats = seats });
            _client.Poll(0.1f);
            Assert.That(before![1].IsConnected, Is.True);
            Assert.That(match.Seats[1].IsConnected, Is.False);
            Assert.That(match.Seats[2].IsBot, Is.True);

            Line.State = TransportState.Closed;
            _client.Poll(0.1f);
            _client.Poll(1.1f);
            Welcome(connect: false, inMatch: true);
            server.SubmitCommand(server.GetLegalCommands(match.LocalPlayer)[0]);
            Line.Receive(Started(server, 5));
            _client.Poll(0.1f);
            Assert.That(_client.Match, Is.SameAs(match));
            Assert.That(resynchronized, Is.EqualTo(1));
            Assert.That(match.GetPlayerView(match.LocalPlayer).Players[0].Settlements, Has.Count.EqualTo(1));

            _client.LeaveMatch();
            _client.LeaveMatch();
            Assert.That(Line.Sent.OfType<LeaveMatchMessage>().Count(), Is.EqualTo(1));
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Idle));
        }

        [Test]
        public void AMatchThatEndedWhileAwayIsReportedAsLost()
        {
            var lost = 0;
            _client.MatchLost += () => lost++;
            StartMatch(GameWireTests.CreateSession(3UL), out _);
            Line.State = TransportState.Closed;
            _client.Poll(0.1f);
            _client.Poll(1.1f);
            Welcome(connect: false);
            Assert.That(lost, Is.EqualTo(1));
            Assert.That(_client.Match, Is.Null);
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.Idle));
        }

        private RemoteGameSession StartMatch(LocalGameSession server, out Func<int> rejections)
        {
            RemoteGameSession? match = null;
            var rejected = 0;
            _client.MatchStarted += started => match = started;
            Welcome();
            _client.JoinQueue();
            Line.Receive(Started(server, 0));
            _client.Poll(0.1f);
            Assert.That(match, Is.Not.Null);
            Assert.That(_client.Status, Is.EqualTo(OnlineStatus.InMatch));
            match!.CommandRejected += () => rejected++;
            rejections = () => rejected;
            return match;
        }

        private void Welcome(bool connect = true, bool inMatch = false)
        {
            if (connect) _client.Connect("Bia");
            Line.State = TransportState.Open;
            Line.Receive(new WelcomeMessage { Token = "secret", Nickname = "Bia", InMatch = inMatch });
            _client.Poll(0.1f);
        }

        private static SeatDocument[] Seats() => new[] { "Bia", "Leo", "Luna", "Nino" }
            .Select((name, index) => new SeatDocument { Player = index, Nickname = name, IsBot = index > 1, IsConnected = true }).ToArray();

        private static MatchStartedMessage Started(LocalGameSession server, int sequence) => new MatchStartedMessage
        {
            MatchId = "match",
            Seat = 0,
            Seats = Seats(),
            Board = GameWire.EncodeBoard(server.GetPlayerView(new PlayerId(0)).Board),
            VictoryPointTarget = 8,
            Update = Update(server, sequence, Array.Empty<GameEvent>())
        };

        private static MatchUpdateMessage Update(LocalGameSession server, int sequence, IReadOnlyList<GameEvent> events) => new MatchUpdateMessage
        {
            Sequence = sequence,
            View = GameWire.EncodeView(server.GetPlayerView(new PlayerId(0))),
            Legal = GameWire.EncodeLegal(server.GetLegalCommands(new PlayerId(0))),
            Events = GameWire.EncodeEvents(events),
            RemainingMilliseconds = 42000,
            TotalMilliseconds = 60000
        };

        private sealed class FakeTransport : IOnlineTransport
        {
            private readonly Queue<string> _incoming = new Queue<string>();
            public List<object> Sent { get; } = new List<object>();
            public bool Disposed { get; private set; }
            public TransportState State { get; set; }
            public void Send(string message) => Sent.Add(MessageCodec.Decode(message)!);
            public void Receive(object message) => _incoming.Enqueue(MessageCodec.Encode(message));
            public bool TryReceive(out string message) => _incoming.TryDequeue(out message!);
            public void Dispose() => Disposed = true;
        }
    }
}
