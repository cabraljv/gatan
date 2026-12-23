using System;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;

namespace Camitan.Session.Tests
{
    public sealed class GameEventPrivacyTests
    {
        private static readonly PlayerId Buyer = new PlayerId(0);
        private static readonly PlayerId Victim = new PlayerId(1);
        private static readonly PlayerId Bystander = new PlayerId(2);

        [Test]
        public void OnlyTheBuyerLearnsWhichDevelopmentCardWasDrawn()
        {
            var events = new GameEvent[] { new DevelopmentCardPurchasedEvent(Buyer, DevelopmentCardType.Monopoly) };

            Assert.That(((DevelopmentCardPurchasedEvent)GameEventPrivacy.ForViewer(events, Buyer).Single()).Card, Is.EqualTo(DevelopmentCardType.Monopoly));
            var seen = (DevelopmentCardPurchasedEvent)GameEventPrivacy.ForViewer(events, Bystander).Single();
            Assert.That(seen.PlayerId, Is.EqualTo(Buyer));
            Assert.That(seen.Card, Is.Null);
        }

        [Test]
        public void OnlyThiefAndVictimLearnWhichResourceWasStolen()
        {
            var events = new GameEvent[] { new ResourceStolenEvent(Buyer, Victim, ResourceType.Ore) };

            Assert.That(((ResourceStolenEvent)GameEventPrivacy.ForViewer(events, Buyer).Single()).Resource, Is.EqualTo(ResourceType.Ore));
            Assert.That(((ResourceStolenEvent)GameEventPrivacy.ForViewer(events, Victim).Single()).Resource, Is.EqualTo(ResourceType.Ore));
            Assert.That(((ResourceStolenEvent)GameEventPrivacy.ForViewer(events, Bystander).Single()).Resource, Is.Null);
        }

        [Test]
        public void PublicEventsPassThroughInOrder()
        {
            var events = new GameEvent[] { new BanditMovedEvent(Buyer, new AxialCoord(0, 0)), new TurnEndedEvent(Buyer, Victim) };

            Assert.That(GameEventPrivacy.ForViewer(events, Bystander), Is.EqualTo(events));
            Assert.Throws<ArgumentNullException>(() => GameEventPrivacy.ForViewer(null!, Buyer));
        }

        [Test]
        public void CommandCodecOmitsUnusedFieldsAndRestoresTheCommand()
        {
            var command = new MoveBanditCommand(Buyer, new AxialCoord(2, -1), Victim);
            var json = GameCommandCodec.ToJson(command);

            Assert.That(json.Properties().Select(property => property.Name), Is.EquivalentTo(new[] { "kind", "playerId", "a", "victimId" }));
            Assert.That(GameCommandCodec.FromJson(json), Is.EqualTo(command));
        }
    }
}
