using System.Collections.Generic;
using System.Linq;
using Camitan.Content;
using Camitan.Game.Rules;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Camitan.App.Tests
{
    /// <summary>Board actions as the app stages them: prepare, enqueue, render, then play through the queue.</summary>
    public sealed class ActionSequenceTests
    {
        private static readonly PlayerId Human = new PlayerId(0);
        private GameObject root;
        private GameObject cameraObject;
        private BoardView board;
        private BoardCameraRig rig;
        private BoardEventAnimationQueue queue;
        private ActionSequenceView sequences;
        private LocalGameSession session;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Sequence Test");
            cameraObject = new GameObject("Sequence Camera", typeof(Camera));
            var rigObject = new GameObject("Rig");
            rigObject.transform.SetParent(root.transform);
            cameraObject.transform.SetParent(rigObject.transform);
            rig = rigObject.AddComponent<BoardCameraRig>();
            board = root.AddComponent<BoardView>();
            board.Theme = AssetDatabase.LoadAssetAtPath<VisualTheme>("Packages/com.camitan.content/Themes/DioramaTheme.asset");
            queue = root.AddComponent<BoardEventAnimationQueue>();
            sequences = root.AddComponent<ActionSequenceView>();
            sequences.Bind(queue, board, rig);
            session = SampleMatchApp.CreateSession(new MatchOptions { Seed = 5UL });
            board.Render(session.GetPlayerView(Human));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void NewVillageStaysHiddenThenRisesToItsRenderedSize()
        {
            var placed = Submit<PlaceSetupSettlementCommand>().OfType<SetupSettlementPlacedEvent>().Single();
            Assert.That(board.BuildingAt(placed.Vertex).activeSelf, Is.False, "The queue has not presented it yet.");

            Advance(1.1f);
            Assert.That(sequences.IsPlaying, Is.True);
            var building = board.BuildingAt(placed.Vertex);
            Assert.That(building.activeSelf, Is.True);
            var early = building.transform.localScale.y;
            Advance(0.9f);
            Assert.That(building.transform.localScale.y, Is.GreaterThan(early), "Each strike raises the walls.");
            Advance(10f);

            Assert.That(sequences.IsPlaying, Is.False);
            Assert.That(building.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(root.transform.Find("Action Sequence Props"), Is.Null);
        }

        [Test]
        public void SkippingFinishesEveryPieceAtOnce()
        {
            var village = Submit<PlaceSetupSettlementCommand>().OfType<SetupSettlementPlacedEvent>().Single();
            var road = Submit<PlaceSetupRoadCommand>().OfType<SetupRoadPlacedEvent>().Single();
            Assert.That(board.RoadAt(road.Edge).activeSelf, Is.False);

            queue.SkipAll();

            Assert.That(board.BuildingAt(village.Vertex).activeSelf, Is.True);
            Assert.That(board.RoadAt(road.Edge).activeSelf, Is.True);
            Assert.That(board.RoadAt(road.Edge).transform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void StrikesAreCuedOnceEachAndPauseHoldsThem()
        {
            var cues = new List<ActionCue>();
            sequences.CuePlayed += cues.Add;
            Submit<PlaceSetupSettlementCommand>();

            Advance(1.1f);
            queue.IsPaused = true;
            Advance(5f);
            Assert.That(cues, Is.EqualTo(new[] { ActionCue.CameraMove, ActionCue.Strike }));
            queue.IsPaused = false;
            for (var step = 0; step < 60; step++) Advance(0.05f);

            Assert.That(cues.Count(cue => cue == ActionCue.Strike), Is.EqualTo(4));
            Assert.That(cues.Count(cue => cue == ActionCue.VillageDone), Is.EqualTo(1));
        }

        [Test]
        public void CameraOptionOffKeepsThePlayersViewAndShortensTheSequence()
        {
            var move = new SetupSettlementPlacedEvent(Human, Submit<PlaceSetupSettlementCommand>().OfType<SetupSettlementPlacedEvent>().Single().Vertex, 0, 0);
            var full = sequences.DurationOf(move);
            sequences.CameraFilter = _ => false;

            Assert.That(sequences.DurationOf(move), Is.LessThan(full));
            Advance(0.5f);
            Assert.That(rig.IsInShot, Is.False);
            Assert.That(sequences.IsPlaying, Is.True, "The piece is still built up.");
        }

        [Test]
        public void CameraFilterPicksWhoseActionsAreFilmed()
        {
            var vertex = Submit<PlaceSetupSettlementCommand>().OfType<SetupSettlementPlacedEvent>().Single().Vertex;
            sequences.CameraFilter = player => player == Human;

            Assert.That(sequences.DurationOf(new SetupSettlementPlacedEvent(new PlayerId(2), vertex, 0, 0)),
                Is.LessThan(sequences.DurationOf(new SetupSettlementPlacedEvent(Human, vertex, 0, 0))));
            Advance(0.5f);
            Assert.That(sequences.IsFilming, Is.True, "The human's own village.");
            Assert.That(sequences.IsFilmingUnwanted, Is.False);
            sequences.CameraFilter = _ => false;
            Assert.That(sequences.IsFilmingUnwanted, Is.True, "Turned off during the close-up.");
        }

        [Test]
        public void SkippingAShotFinishesOnlyThatAction()
        {
            var village = Submit<PlaceSetupSettlementCommand>().OfType<SetupSettlementPlacedEvent>().Single();
            var road = Submit<PlaceSetupRoadCommand>().OfType<SetupRoadPlacedEvent>().Single();
            Advance(0.3f);

            queue.SkipCurrent();

            Assert.That(sequences.IsFilming, Is.False);
            Assert.That(board.BuildingAt(village.Vertex).transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(board.RoadAt(road.Edge).activeSelf, Is.False, "The road still gets its own moment.");
            Advance(0.3f);
            Assert.That(sequences.IsFilming, Is.True);
        }

        private IReadOnlyList<GameEvent> Submit<TCommand>() where TCommand : GameCommand
        {
            var result = session.SubmitCommand(session.GetLegalCommands(Human).OfType<TCommand>().First());
            Assert.That(result.IsSuccess, Is.True);
            sequences.Prepare(result.Value);
            queue.EnqueueEvents(result.Value);
            board.Render(session.GetPlayerView(Human));
            return result.Value;
        }

        private void Advance(float seconds)
        {
            queue.Advance(seconds);
            sequences.Sample();
        }
    }
}
