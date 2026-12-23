using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Bots;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Camitan.Online.Tests
{
    public sealed class GameWireTests
    {
        private static readonly PlayerId[] Players = { new PlayerId(0), new PlayerId(1), new PlayerId(2), new PlayerId(3) };

        [Test]
        public void WholeMatchSurvivesTheWireForEverySeat()
        {
            var session = CreateSession(7UL);
            var bots = new BotTurnScheduler(session, Players.Select(player => new BotSeat(player, new HeuristicBotStrategy(), 5UL + (ulong)player.Value)));
            var board = GameWire.DecodeBoard(GameWire.EncodeBoard(session.GetPlayerView(Players[0]).Board));
            var rules = session.GetPlayerView(Players[0]).Rules;
            var phases = new HashSet<GamePhase>();
            for (var step = 0; step < 4000 && session.GetPlayerView(Players[0]).Phase != GamePhase.GameOver; step++)
            {
                var result = bots.ExecuteNextCommand();
                Assert.That(result.IsSuccess, Is.True, result.Error);
                phases.Add(session.GetPlayerView(Players[0]).Phase);
                AssertSame(GameWire.EncodeEvents(result.Value.Events), GameWire.EncodeEvents(GameWire.DecodeEvents(GameWire.EncodeEvents(result.Value.Events))));
                var player = Players[step % 4];
                var view = session.GetPlayerView(player);
                var restored = GameWire.DecodeView(Reparse(GameWire.EncodeView(view)), board, rules);
                AssertSame(GameWire.EncodeView(view), GameWire.EncodeView(restored));
                Assert.That(restored.Board.Hexes, Is.EqualTo(view.Board.Hexes));
                Assert.That(restored.Board.Harbors, Is.EqualTo(view.Board.Harbors));
                Assert.That(restored.Board.BanditPosition, Is.EqualTo(view.BanditPosition));
                var legal = session.GetLegalCommands(view.CurrentPlayerId);
                // Sets, because a full hand allows thousands of offers and Is.EquivalentTo compares every pair.
                var decoded = GameWire.DecodeLegal(Reparse(GameWire.EncodeLegal(legal)));
                Assert.That(decoded, Has.Count.EqualTo(legal.Count));
                Assert.That(new HashSet<GameCommand>(decoded).SetEquals(legal), Is.True);
            }
            Assert.That(phases, Does.Contain(GamePhase.GameOver));
        }

        [Test]
        public void EveryEventTypeHasAWireForm()
        {
            var one = Players[0];
            var two = Players[1];
            var hex = new AxialCoord(1, -1);
            var edge = new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0));
            var vertex = new BoardVertexId(new AxialCoord(0, 0), new AxialCoord(1, 0), new AxialCoord(0, 1));
            var grants = new[] { new ResourceGrant(ResourceType.Wood, 1), new ResourceGrant(ResourceType.Ore, 2) };
            var offer = new DomesticTradeOffer(one, two, ResourceType.Wood, 2, ResourceType.Ore, 1);
            var open = new OpenTradeOffer(one, ResourceType.Wood, 2, ResourceType.Ore, 1, new[] { two, Players[2], Players[3] }).WithAnswer(two, true).WithAnswer(Players[3], false);
            var events = new GameEvent[]
            {
                new SetupSettlementPlacedEvent(one, vertex, 1, 2), new SetupRoadPlacedEvent(one, edge, 2, 1),
                new StartingResourcesGrantedEvent(two, grants), new SetupCompletedEvent(one), new DiceRolledEvent(one, new[] { 3, 4 }),
                new ResourceProducedEvent(one, ResourceType.Wool, 2, new[] { new TileResourceGrant(hex, 2) }), new TurnEndedEvent(one, two),
                new RoadBuiltEvent(one, edge), new SettlementBuiltEvent(one, vertex), new CityBuiltEvent(one, vertex),
                new DevelopmentCardPurchasedEvent(one, DevelopmentCardType.Monopoly), new DevelopmentCardPurchasedEvent(one, null),
                new DevelopmentCardPlayedEvent(one, DevelopmentCardType.Knight), new MaritimeTradeCompletedEvent(one, ResourceType.Wood, ResourceType.Ore, 3),
                new ResourcesDiscardedEvent(one, new Dictionary<ResourceType, int> { [ResourceType.Brick] = 4 }), new BanditMovedEvent(one, hex),
                new ResourceStolenEvent(one, two, ResourceType.Grain), new ResourceStolenEvent(one, two, null), new ResourcesTakenEvent(one, grants),
                new ResourceMonopolizedEvent(one, ResourceType.Brick, 5), new RoadBuildingFinishedEvent(one, 2), new DomesticTradeProposedEvent(offer),
                new DomesticTradeResolvedEvent(offer, true), new DomesticTradeCompletedEvent(offer), new GameWonEvent(one, 10, 2),
                new OpenTradeProposedEvent(open), new OpenTradeAnsweredEvent(two, true), new OpenTradeClosedEvent(one, two, false), new OpenTradeClosedEvent(one, null, true)
            };
            var eventTypes = typeof(GameEvent).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(GameEvent)));
            Assert.That(events.Select(gameEvent => gameEvent.GetType()).Distinct(), Is.EquivalentTo(eventTypes));

            var encoded = GameWire.EncodeEvents(events);
            var decoded = GameWire.DecodeEvents(JArray.Parse(encoded.ToString()));

            Assert.That(decoded.Select(gameEvent => gameEvent.GetType()), Is.EqualTo(events.Select(gameEvent => gameEvent.GetType())));
            AssertSame(encoded, GameWire.EncodeEvents(decoded));
            Assert.That(((DevelopmentCardPurchasedEvent)decoded[11]).Card, Is.Null);
            Assert.That(((ResourceStolenEvent)decoded[17]).Resource, Is.Null);
            Assert.That(((DiceRolledEvent)decoded[4]).Total, Is.EqualTo(7));
            Assert.Throws<NotSupportedException>(() => GameWire.EncodeEvents(new GameEvent[] { new UnknownEvent() }));
        }

        [Test]
        public void TradeOfferGridsTravelAsOneEntryAndGapsAreListed()
        {
            var grid = Enumerable.Range(1, 6).SelectMany(offered => Enumerable.Range(1, 9).Select(requested =>
                (GameCommand)new ProposeDomesticTradeCommand(Players[0], Players[1], ResourceType.Wood, offered, ResourceType.Ore, requested))).ToArray();
            grid = grid.Concat(Enumerable.Range(1, 3).Select(offered => new ProposeOpenTradeCommand(Players[0], ResourceType.Wood, offered, ResourceType.Ore, 1))).ToArray();
            var json = GameWire.EncodeLegal(grid);
            Assert.That(((JArray)json["offers"]!).Count, Is.EqualTo(2));
            Assert.That((JArray)json["commands"]!, Is.Empty);
            Assert.That(GameWire.DecodeLegal(json), Is.EquivalentTo(grid));

            var holed = grid.Skip(1).ToArray();
            Assert.That(GameWire.DecodeLegal(GameWire.EncodeLegal(holed)), Is.EquivalentTo(holed));
        }

        [Test]
        public void MalformedDocumentsAreRejected()
        {
            Assert.Throws<FormatException>(() => GameWire.DecodeBoard(new JObject()));
            Assert.Throws<FormatException>(() => GameWire.DecodeBoard(new JObject { ["hexes"] = new JArray(new JArray(1, 2)) }));
            Assert.Throws<FormatException>(() => GameWire.DecodeEvents(new JArray(new JObject { ["kind"] = "party", ["player"] = 0 })));
            Assert.Throws<FormatException>(() => GameWire.DecodeEvents(new JArray(new JObject { ["kind"] = "road" })));
        }

        [TestCase("  Bia  ", "Bia")]
        [TestCase("João  Vítor", "João Vítor")]
        [TestCase("x_X-9.", "x_X-9.")]
        public void NicknamesAreTrimmed(string input, string expected)
        {
            Assert.That(Nickname.TryNormalize(input, out var nickname), Is.True);
            Assert.That(nickname, Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" a ")]
        [TestCase("seventeen letters")]
        [TestCase("<size=99>")]
        [TestCase("tab\tbed")]
        [TestCase("猫猫")]
        public void NicknamesThatAreShortLongOrMarkupAreRefused(string? input) => Assert.That(Nickname.TryNormalize(input, out _), Is.False);

        [Test]
        public void MessagesRoundTripAndUnknownFramesAreIgnored()
        {
            var hello = (HelloMessage)MessageCodec.Decode(MessageCodec.Encode(new HelloMessage { Protocol = 3, Nickname = "Bia", Token = "abc" }))!;
            Assert.That((hello.Protocol, hello.Nickname, hello.Token), Is.EqualTo((3, "Bia", "abc")));
            Assert.That(MessageCodec.Decode(MessageCodec.Encode(new JoinQueueMessage())), Is.TypeOf<JoinQueueMessage>());
            foreach (var text in new[] { "", "nope", "[]", "{}", "{\"type\":7}", "{\"type\":\"party\"}", "{\"type\":\"hello\",\"protocol\":\"x\"}", new string('[', 60) })
                Assert.That(MessageCodec.Decode(text), Is.Null, text);
            Assert.Throws<ArgumentException>(() => MessageCodec.Encode("text"));
            Assert.Throws<ArgumentNullException>(() => MessageCodec.Encode(null!));
        }

        internal static LocalGameSession CreateSession(ulong seed) => new LocalGameSession(new MatchSetup(seed, new RulesConfig(victoryPointTarget: 8),
            BoardLayout.CreateStandard(), new BalancedRandomBoardGenerator(), Players, Players));

        private static JObject Reparse(JObject json) => JObject.Parse(json.ToString());

        private static void AssertSame(JToken expected, JToken actual) => Assert.That(actual.ToString(), Is.EqualTo(expected.ToString()));

        private sealed class UnknownEvent : GameEvent { }
    }
}
