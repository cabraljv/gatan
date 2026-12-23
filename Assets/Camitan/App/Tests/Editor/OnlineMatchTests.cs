#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Camitan.App;
using Camitan.Game.Rules;
using Camitan.Online;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.App.Tests
{
    public sealed class OnlineMatchTests
    {
        private static readonly PlayerId Me = new PlayerId(0);
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject _root = null!;
        private GameObject _boardRoot = null!;
        private SampleMatchApp _app = null!;
        private BoardEventAnimationQueue _queue = null!;
        private VisualElement _hud = null!;
        private LocalGameSession _server = null!;
        private OnlineClient _client = null!;
        private FakeLine _line = null!;
        private int _sequence;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Online Test");
            _boardRoot = new GameObject("Online Board");
            _app = _root.AddComponent<SampleMatchApp>();
            var document = _root.AddComponent<UIDocument>();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
            _hud = document.rootVisualElement;
            _queue = _root.AddComponent<BoardEventAnimationQueue>();
            Set("uiDocument", document);
            Set("hud", _root.AddComponent<GameHudController>());
            Set("menus", _root.AddComponent<MenuController>());
            Set("animationQueue", _queue);
            Set("boardView", _boardRoot.AddComponent<BoardView>());

            _server = SampleMatchApp.CreateSession(new MatchOptions { Seed = 11UL });
            _sequence = 0;
            _line = new FakeLine();
            _client = new OnlineClient(() => _line);
            _client.MatchStarted += match => typeof(SampleMatchApp).GetMethod("BeginOnlineMatch", Private)!.Invoke(_app, new object[] { match });
            _client.Connect("Bia");
            _line.Receive(new WelcomeMessage { Token = "token", Nickname = "Bia", InMatch = true });
            _line.Receive(new MatchStartedMessage
            {
                MatchId = "match", Seat = 0, Seats = Seats(), VictoryPointTarget = 10,
                Board = GameWire.EncodeBoard(_server.GetPlayerView(Me).Board), Update = Update(Array.Empty<GameEvent>())
            });
            _client.Poll(0f);
        }

        [TearDown]
        public void TearDown()
        {
            _client.Dispose();
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_boardRoot);
        }

        [Test]
        public void OnlineMatchesShowNicknamesAndDropSaveAndPause()
        {
            Assert.That(_app.Session, Is.SameAs(_client.Match));
            Assert.That(_hud.Q<Button>("saveButton").ClassListContains("cm-hidden"), Is.True);
            Assert.That(_hud.Q<Button>("animationPauseButton").ClassListContains("cm-hidden"), Is.True);
            var names = new HudSeats(Me, Array.Empty<PlayerId>(), new[] { new SeatInfo(Me, true, null, "Bia"), new SeatInfo(new PlayerId(1), false, null, "Leo") });
            Assert.That(names.NameOf(new PlayerId(1)).Arguments, Is.EqualTo(new object[] { "Leo" }));
            Assert.That(names.NameOf(Me).Key, Is.EqualTo(CommonTextKeys.PlayerYou));
        }

        [Test]
        public void UpdatesWaitForTheAnimationOfThePreviousOne()
        {
            Play(2);
            Tick(0.1f);
            Assert.That(View.Players[0].Settlements, Has.Count.EqualTo(1));
            Assert.That(View.Players[0].Roads, Is.Empty);
            Tick(0.1f);
            Assert.That(View.Players[0].Roads, Is.Empty, "The first action is still on screen.");
            _queue.SkipAll();
            Tick(0.1f);
            Assert.That(View.Players[0].Roads, Has.Count.EqualTo(1));
        }

        [Test]
        public void SendingADecisionKeepsTheInstructionOnScreen()
        {
            var prompt = _hud.Q<Label>("promptLabel");
            prompt.text = "instruction";
            Assert.That(_client.Match!.SubmitCommand(_client.Match.GetLegalCommands(Me)[0]).IsSuccess, Is.True);
            typeof(GameHudController).GetMethod("Refresh")!.Invoke(_root.GetComponent<GameHudController>(), null);
            Assert.That(prompt.text, Is.EqualTo("instruction"));
        }

        [Test]
        public void ABackgroundTabCatchesUpWithoutReplayingEverything()
        {
            Play(8);
            Tick(0.1f);
            Assert.That(_client.Match!.PendingUpdates, Is.Zero);
            Assert.That(View.Players.Sum(player => player.Settlements.Count), Is.EqualTo(4));
            Assert.That(_queue.PendingCount + (_queue.IsAnimating ? 1 : 0), Is.LessThanOrEqualTo(2), "Only the newest action is animated.");
        }

        [Test]
        public void TheServerClockRunsDownAndAbsentPlayersAreMarked()
        {
            Tick(20f);
            Assert.That(_hud.Q<CatTimerElement>("turnClock").Value, Is.EqualTo(40f).Within(0.01f));

            var seats = Seats();
            seats[1].IsConnected = false;
            _line.Receive(new SeatsChangedMessage { Seats = seats });
            _client.Poll(0f);
            Assert.That(_hud.Query(className: "hud-seat--away").ToList(), Has.Count.EqualTo(1));
        }

        [TestCase("https://gatan.example.com/", "wss://gatan.example.com/ws")]
        [TestCase("http://192.168.0.10:8080/index.html?x=1#y", "ws://192.168.0.10:8080/ws")]
        [TestCase("https://home.example.com/gatan/", "wss://home.example.com/gatan/ws")]
        [TestCase("", "ws://localhost:8080/ws")]
        [TestCase("file:///C:/game/index.html", "ws://localhost:8080/ws")]
        public void TheServerIsFoundNextToThePage(string page, string expected) =>
            Assert.That(OnlinePlay.ServerAddress(page, "ws://localhost:8080/ws").AbsoluteUri, Is.EqualTo(expected));

        private PlayerView View => _app.Session!.GetPlayerView(Me);

        private void Tick(float seconds) => typeof(SampleMatchApp).GetMethod("AdvanceMatchTime", Private)!.Invoke(_app, new object[] { seconds });

        private void Set(string field, object value) => typeof(SampleMatchApp).GetField(field, Private)!.SetValue(_app, value);

        private void Play(int commands)
        {
            for (var index = 0; index < commands; index++)
            {
                var player = _server.GetPlayerView(Me).CurrentPlayerId;
                var events = _server.SubmitCommand(_server.GetLegalCommands(player)[0]).Value;
                _sequence++;
                _line.Receive(Update(events));
            }
            _client.Poll(0f);
        }

        private MatchUpdateMessage Update(IReadOnlyList<GameEvent> events) => new MatchUpdateMessage
        {
            Sequence = _sequence,
            View = GameWire.EncodeView(_server.GetPlayerView(Me)),
            Legal = GameWire.EncodeLegal(_server.GetLegalCommands(Me)),
            Events = GameWire.EncodeEvents(events),
            RemainingMilliseconds = 60000,
            TotalMilliseconds = 60000
        };

        private static SeatDocument[] Seats() => new[] { "Bia", "Leo", "Luna", "Nino" }
            .Select((name, index) => new SeatDocument { Player = index, Nickname = name, IsBot = index > 1, IsConnected = true }).ToArray();

        private sealed class FakeLine : IOnlineTransport
        {
            private readonly Queue<string> _incoming = new Queue<string>();
            public TransportState State { get; private set; } = TransportState.Open;
            public void Send(string message) { }
            public void Receive(object message) => _incoming.Enqueue(MessageCodec.Encode(message));
            public bool TryReceive(out string message) => _incoming.TryDequeue(out message!);
            public void Dispose() => State = TransportState.Closed;
        }
    }
}
