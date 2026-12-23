using System;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;

namespace Camitan.Game.Tests
{
    public sealed class OpenTradeTests
    {
        private GameEngine _engine = null!;
        private PlayerId _proposer;
        private PlayerId[] _others = null!;

        [SetUp]
        public void SetUp()
        {
            var players = Enumerable.Range(0, 4).Select(value => new PlayerId(value)).ToArray();
            _engine = GameEngine.Create(new MatchSetup(20UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, players));
            while (!_engine.State.IsSetupComplete)
                Apply(_engine.GetLegalCommands(_engine.State.CurrentSetupPlayer)[0]);
            _proposer = _engine.State.ActivePlayerId;
            _others = players.Where(player => player != _proposer).ToArray();
            Assert.That(_engine.GetLegalCommands(_proposer).OfType<ProposeOpenTradeCommand>(), Is.Empty, "R-TRD-04: only after rolling.");
            Apply(new RollDiceCommand(_proposer));
            Assume.That(_engine.State.Phase, Is.EqualTo(GamePhase.Main));
            foreach (var player in players)
                foreach (ResourceType resource in Enum.GetValues(typeof(ResourceType)))
                {
                    var held = _engine.State.GetPlayer(player).GetResourceCount(resource);
                    _engine.State.RemoveResource(player, resource, held);
                    _engine.State.AddToBank(resource, held);
                }
            Give(_proposer, ResourceType.Wood, 2);
            Give(_others[0], ResourceType.Ore, 1);
            Give(_others[1], ResourceType.Ore, 2);
            Give(_others[2], ResourceType.Wool, 1);
        }

        [Test]
        public void R_TRD_06_OffersToEveryoneCollectAnswersInAnyOrderAndTheProposerChooses()
        {
            Apply(Offer(2, 1));
            Assert.That(_engine.State.Phase, Is.EqualTo(GamePhase.AwaitingTradeResponse));
            foreach (var other in _others) Assert.That(_engine.GetLegalCommands(other), Is.Not.Empty, "Everyone may answer at once.");
            Assert.That(_engine.GetLegalCommands(_others[2]), Is.EqualTo(new GameCommand[] { new RespondDomesticTradeCommand(_others[2], false) }),
                "R-TRD-05: only a holder of the requested cards can accept.");
            Assert.That(_engine.GetLegalCommands(_proposer), Is.EqualTo(new GameCommand[] { new CloseOpenTradeCommand(_proposer, null) }));

            var answered = Apply(new RespondDomesticTradeCommand(_others[1], true)).OfType<OpenTradeAnsweredEvent>().Single();
            Assert.That((answered.PlayerId, answered.Accepted), Is.EqualTo((_others[1], true)));
            Assert.That(_engine.Apply(new RespondDomesticTradeCommand(_others[1], false)).IsFailure, Is.True, "An answer is final.");
            Apply(new RespondDomesticTradeCommand(_others[0], true));
            Apply(new RespondDomesticTradeCommand(_others[2], false));

            Assert.That(_engine.State.Phase, Is.EqualTo(GamePhase.ChoosingTradePartner));
            Assert.That(_engine.State.PendingOpenTrade!.Answers.Select(answer => answer.Accepted), Is.EqualTo(new bool?[] { true, true, false }));
            Assert.That(_engine.GetLegalCommands(_proposer), Is.EqualTo(new GameCommand[]
            {
                new CloseOpenTradeCommand(_proposer, null), new CloseOpenTradeCommand(_proposer, _others[0]), new CloseOpenTradeCommand(_proposer, _others[1])
            }));
            foreach (var other in _others) Assert.That(_engine.GetLegalCommands(other), Is.Empty);
            Assert.That(_engine.Apply(new CloseOpenTradeCommand(_proposer, _others[2])).IsFailure, Is.True);

            var events = Apply(new CloseOpenTradeCommand(_proposer, _others[1]));
            Assert.That(events.OfType<OpenTradeClosedEvent>().Single().Partner, Is.EqualTo(_others[1]));
            Assert.That(events.OfType<DomesticTradeCompletedEvent>().Single().Offer.Target, Is.EqualTo(_others[1]));
            Assert.That((Held(_proposer, ResourceType.Wood), Held(_proposer, ResourceType.Ore)), Is.EqualTo((0, 1)));
            Assert.That((Held(_others[1], ResourceType.Wood), Held(_others[1], ResourceType.Ore)), Is.EqualTo((2, 1)));
            Assert.That(Held(_others[0], ResourceType.Ore), Is.EqualTo(1));
            Assert.That(_engine.State.Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(_engine.State.PendingOpenTrade, Is.Null);
        }

        [Test]
        public void R_TRD_06_TheProposerMayCloseEarlyOrWithdraw()
        {
            Apply(Offer(1, 1));
            Apply(new RespondDomesticTradeCommand(_others[0], true));
            Apply(new CloseOpenTradeCommand(_proposer, _others[0]));
            Assert.That(Held(_others[0], ResourceType.Wood), Is.EqualTo(1));
            Assert.That(_engine.GetLegalCommands(_others[1]), Is.Empty, "The offer is gone for those who did not answer.");

            Give(_proposer, ResourceType.Wood, 1);
            Apply(Offer(1, 1));
            var closed = Apply(new CloseOpenTradeCommand(_proposer, null)).Cast<OpenTradeClosedEvent>().Single();
            Assert.That((closed.Partner, closed.NobodyAccepted), Is.EqualTo(((PlayerId?)null, false)));
            Assert.That(_engine.State.Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(_engine.GetLegalCommands(_proposer).OfType<CloseOpenTradeCommand>(), Is.Empty);
        }

        [Test]
        public void R_TRD_06_TheOfferClosesByItselfWhenNobodyAccepts()
        {
            Apply(Offer(1, 1));
            Apply(new RespondDomesticTradeCommand(_others[0], false));
            Apply(new RespondDomesticTradeCommand(_others[1], false));
            var events = Apply(new RespondDomesticTradeCommand(_others[2], false));
            Assert.That(events.OfType<OpenTradeClosedEvent>().Single().NobodyAccepted, Is.True);
            Assert.That(_engine.State.Phase, Is.EqualTo(GamePhase.Main));
            Assert.That(Held(_proposer, ResourceType.Wood), Is.EqualTo(2));
        }

        [Test]
        public void R_TRD_05_06_OpenOffersAreBoundedByTheLargestPublicHandOnly()
        {
            var offers = _engine.GetLegalCommands(_proposer).OfType<ProposeOpenTradeCommand>().ToArray();
            Assert.That(offers.Max(offer => offer.RequestedAmount), Is.EqualTo(2));
            Assert.That(offers.Max(offer => offer.OfferedAmount), Is.EqualTo(2));
            Assert.That(offers.Select(offer => offer.RequestedResource).Distinct().Count(), Is.EqualTo(4), "Any resource may be asked for except the one offered.");
            Assert.That(_engine.GetLegalCommands(_others[0]).OfType<ProposeOpenTradeCommand>(), Is.Empty);
            Assert.That(offers[0].Equals(offers[1]), Is.False);
            Assert.That(offers[0].Equals((object)Copy(offers[0])), Is.True);
            Assert.That(offers[0].GetHashCode(), Is.EqualTo(Copy(offers[0]).GetHashCode()));
            Assert.That(new CloseOpenTradeCommand(_proposer, _others[0]).GetHashCode(), Is.EqualTo(new CloseOpenTradeCommand(_proposer, _others[0]).GetHashCode()));
            Assert.Throws<ArgumentException>(() => new OpenTradeOffer(_proposer, ResourceType.Wood, 1, ResourceType.Ore, 1, _others).WithAnswer(_proposer, true));
        }

        [Test]
        public void R_TRD_06_WithTwoPlayersTheDirectOfferIsEnough()
        {
            var players = new[] { new PlayerId(0), new PlayerId(1) };
            var engine = GameEngine.Create(new MatchSetup(3UL, RulesConfig.Default, BoardLayout.CreateStandard(), new StarterBoardGenerator(), players, players));
            while (!engine.State.IsSetupComplete) engine.Apply(engine.GetLegalCommands(engine.State.CurrentSetupPlayer)[0]);
            for (var step = 0; step < 40; step++)
            {
                var player = engine.State.Phase == GamePhase.Discarding ? engine.State.CurrentDiscardPlayer : engine.State.ActivePlayerId;
                var legal = engine.GetLegalCommands(player);
                Assert.That(legal.OfType<ProposeOpenTradeCommand>(), Is.Empty);
                engine.Apply(legal[0]);
            }
        }

        private static ProposeOpenTradeCommand Copy(ProposeOpenTradeCommand offer) =>
            new ProposeOpenTradeCommand(offer.PlayerId, offer.OfferedResource, offer.OfferedAmount, offer.RequestedResource, offer.RequestedAmount);

        private ProposeOpenTradeCommand Offer(int give, int get) => new ProposeOpenTradeCommand(_proposer, ResourceType.Wood, give, ResourceType.Ore, get);

        private System.Collections.Generic.IReadOnlyList<GameEvent> Apply(GameCommand command)
        {
            var result = _engine.Apply(command);
            Assert.That(result.IsSuccess, Is.True, command.GetType().Name + ": " + (result.IsSuccess ? "" : result.Error));
            return result.Value;
        }

        private int Held(PlayerId player, ResourceType resource) => _engine.State.GetPlayer(player).GetResourceCount(resource);

        private void Give(PlayerId player, ResourceType resource, int amount)
        {
            _engine.State.RemoveFromBank(resource, amount);
            _engine.State.AddResource(player, resource, amount);
        }
    }
}
