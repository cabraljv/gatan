#nullable enable
using System.Linq;
using Camitan.App;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Presentation.UI;
using Camitan.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.App.Tests
{
    public sealed class OpenTradeHudTests
    {
        private static readonly PlayerId Me = new PlayerId(0);

        [Test]
        public void TheOwnOfferToEveryoneShowsEachAnswerAndWhoCanBeChosen()
        {
            var root = new GameObject("Open Trade Test");
            try
            {
                var document = root.AddComponent<UIDocument>();
                document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
                var hud = root.AddComponent<GameHudController>();
                var session = PlayUntilAnOfferCanBeAccepted(out var offer);
                hud.Initialize(session, Me, document);
                Assert.That(session.SubmitCommand(offer).IsSuccess, Is.True);
                hud.Refresh();
                var modal = document.rootVisualElement.Q<VisualElement>("modal");
                Assert.That(hud.ActiveModal, Is.EqualTo(HudModalKind.OpenTrade));
                Assert.That(modal.Query(className: "hud-answer").ToList(), Has.Count.EqualTo(3));
                Assert.That(modal.Query(className: "hud-answer__choose").ToList(), Is.Empty);

                foreach (var rival in new[] { 1, 2, 3 }.Select(value => new PlayerId(value)))
                {
                    var answers = session.GetLegalCommands(rival).Cast<RespondDomesticTradeCommand>().ToArray();
                    Assert.That(session.SubmitCommand(answers.OrderByDescending(answer => answer.Accept).First()).IsSuccess, Is.True);
                }
                hud.Refresh();
                var accepted = session.GetPlayerView(Me).PendingOpenTrade!.Answers.Count(answer => answer.Accepted == true);
                Assert.That(accepted, Is.Positive);
                Assert.That(modal.Query(className: "hud-answer__choose").ToList(), Has.Count.EqualTo(accepted));
                Assert.That(modal.Query(className: "hud-answer--declined").ToList(), Has.Count.EqualTo(3 - accepted));

                Assert.That(session.SubmitCommand(new CloseOpenTradeCommand(Me, null)).IsSuccess, Is.True);
                hud.Refresh();
                Assert.That(hud.ActiveModal, Is.EqualTo(HudModalKind.None));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheOfferBuilderStartsWithEveryoneAndSwitchesToOneRival()
        {
            var one = new ProposeDomesticTradeCommand(Me, new PlayerId(2), ResourceType.Wood, 1, ResourceType.Ore, 1);
            var all = new ProposeOpenTradeCommand(Me, ResourceType.Wood, 1, ResourceType.Ore, 1);
            var builder = new HudDomesticOffer(new[] { one }, new[] { all });
            Assert.That(builder.ToEveryone, Is.True);
            Assert.That(builder.MatchingCommand, Is.EqualTo(all));
            builder.SelectTarget(new PlayerId(2));
            Assert.That(builder.MatchingCommand, Is.EqualTo(one));
            builder.SelectEveryone();
            Assert.That(builder.MatchingCommand, Is.EqualTo(all));
            builder.Update(new[] { one });
            Assert.That(builder.ToEveryone, Is.False);
            Assert.That(builder.MatchingCommand, Is.EqualTo(one));
        }

        private static LocalGameSession PlayUntilAnOfferCanBeAccepted(out ProposeOpenTradeCommand offer)
        {
            var session = SampleMatchApp.CreateSession(new MatchOptions { Seed = 21UL });
            for (var step = 0; step < 3000; step++)
            {
                var current = session.GetPlayerView(Me).CurrentPlayerId;
                var legal = session.GetLegalCommands(current);
                if (current == Me)
                {
                    var found = legal.OfType<ProposeOpenTradeCommand>().FirstOrDefault(candidate => candidate.RequestedAmount == 1 &&
                        new[] { 1, 2, 3 }.Any(rival => session.GetPlayerView(new PlayerId(rival)).OwnResources[candidate.RequestedResource] > 0));
                    if (found != null)
                    {
                        offer = found;
                        return session;
                    }
                }
                session.SubmitCommand(legal[0]);
            }
            throw new AssertionException("No offer was possible.");
        }
    }
}
