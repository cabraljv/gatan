using System.Collections.Generic;
using System.Linq;
using Camitan.Content;
using Camitan.Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Camitan.Presentation.Board.Tests
{
    public sealed class DiceThrowViewTests
    {
        private const string ThrowsFolder = "Packages/com.camitan.content/Animations/Dice/";
        private const string TrayPath = "Packages/com.camitan.content/Models/Pieces/DiceTray.fbx";
        private const float PipSpacing = 0.048f;
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [TestCase(1, 1)]
        [TestCase(2, 5)]
        [TestCase(3, 4)]
        [TestCase(6, 6)]
        [TestCase(4, 3)]
        [TestCase(5, 2)]
        public void Roll_ComesToRestShowingTheRolledValues(int first, int second)
        {
            var (view, queue) = CreateView();

            Roll(queue, first, second);
            queue.Advance(10f);

            Assert.That(TopPips(view.DieMesh(0)!), Is.EqualTo(first));
            Assert.That(TopPips(view.DieMesh(1)!), Is.EqualTo(second));
        }

        [Test]
        public void Roll_FollowsQueueProgressAndSkip()
        {
            var (view, queue) = CreateView();

            Roll(queue, 2, 3);
            queue.Advance(0.1f);
            view.Sample();
            var early = view.DieMesh(0)!.position;
            queue.SetSpeed(2f);
            queue.Advance(0.2f);
            view.Sample();
            var later = view.DieMesh(0)!.position;

            Assert.That(early.y, Is.GreaterThan(0.2f), "Shortly after the throw the die is still in the air.");
            Assert.That(Vector3.Distance(early, later), Is.GreaterThan(0.2f), "2x speed advances the throw.");
            queue.SkipAll();
            Assert.That(view.DieMesh(0)!.parent.localPosition.y, Is.EqualTo(0.1f).Within(0.001f), "Skip jumps to the resting pose.");
            Assert.That(TopPips(view.DieMesh(0)!), Is.EqualTo(2));
        }

        [Test]
        public void Bind_StretchesTheDiceEventToTheLongestThrow()
        {
            var (_, queue) = CreateView();

            Assert.That(queue.DiceEventDurationSeconds, Is.EqualTo(2.6f).Within(0.05f));
        }

        [Test]
        public void ConsecutiveRollsUseDifferentThrows()
        {
            var (view, queue) = CreateView();

            Roll(queue, 1, 1);
            queue.Advance(10f);
            var firstRest = view.DieMesh(0)!.position;
            Roll(queue, 1, 1);
            queue.Advance(10f);

            Assert.That(Vector3.Distance(firstRest, view.DieMesh(0)!.position), Is.GreaterThan(0.01f));
        }

        [Test]
        public void TrayStandsBesideTheBoardAndOtherEventsLeaveTheDiceAlone()
        {
            var (view, queue) = CreateView();

            Assert.That(view.transform.Find("Dice Tray"), Is.Not.Null);
            Assert.That(view.DieMesh(0), Is.Null, "No dice until the first roll.");
            queue.EnqueueEvents(new GameEvent[] { new TurnEndedEvent(new PlayerId(0), new PlayerId(1)) });
            queue.Advance(10f);
            Assert.That(view.DieMesh(0), Is.Null);
        }

        [Test]
        public void ClearRemovesThePreviousMatchsDiceAndKeepsTheTray()
        {
            var (view, queue) = CreateView();
            queue.EnqueueEvents(new GameEvent[] { new DiceRolledEvent(new PlayerId(0), new[] { 2, 5 }) });
            queue.SkipAll();
            Assert.That(view.DieMesh(0), Is.Not.Null);

            view.Clear();

            Assert.That(view.DieMesh(0), Is.Null);
            Assert.That(view.transform.Find("Dice Tray"), Is.Not.Null);
        }

        [Test]
        public void WithoutThemedDiceTheViewStaysEmpty()
        {
            var root = new GameObject("Board");
            created.Add(root);
            var queue = root.AddComponent<BoardEventAnimationQueue>();
            var view = root.AddComponent<DiceThrowView>();

            view.Bind(queue);
            Roll(queue, 3, 4);
            queue.Advance(10f);

            Assert.That(root.transform.childCount, Is.Zero);
            Assert.That(queue.DiceEventDurationSeconds, Is.EqualTo(1.2f).Within(0.001f));
        }

        private (DiceThrowView view, BoardEventAnimationQueue queue) CreateView()
        {
            var theme = ScriptableObject.CreateInstance<VisualTheme>();
            created.Add(theme);
            var throws = Enumerable.Range(0, 4)
                .Select(index => AssetDatabase.LoadAssetAtPath<GameObject>($"{ThrowsFolder}DiceThrow_{index}.fbx"))
                .ToArray();
            Assert.That(throws, Has.None.Null, "Run art/blender/build_dice.py to generate the throws.");
            theme.ConfigureDice(AssetDatabase.LoadAssetAtPath<GameObject>(TrayPath), throws);
            var root = new GameObject("Board");
            created.Add(root);
            var queue = root.AddComponent<BoardEventAnimationQueue>();
            var view = root.AddComponent<DiceThrowView>();
            view.Theme = theme;
            view.Bind(queue);
            return (view, queue);
        }

        private static void Roll(BoardEventAnimationQueue queue, int first, int second) =>
            queue.EnqueueEvents(new GameEvent[] { new DiceRolledEvent(new PlayerId(0), new[] { first, second }) });

        /// <summary>Counts the pips on the face pointing up by snapping dark vertices to the 3x3 pip grid.</summary>
        private static int TopPips(Transform mesh)
        {
            var data = mesh.GetComponent<MeshFilter>().sharedMesh;
            var vertices = data.vertices;
            var colors = data.colors;
            var up = mesh.InverseTransformDirection(Vector3.up);
            var normal = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back }
                .OrderByDescending(axis => Vector3.Dot(axis, up)).First();
            Assert.That(Vector3.Dot(normal, up), Is.GreaterThan(0.999f), "The die rests flat.");
            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.5f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(normal, u);
            var cells = new HashSet<(int, int)>();
            for (var i = 0; i < vertices.Length; i++)
            {
                if (colors[i].g > 0.3f || Vector3.Dot(vertices[i], normal) < 0.075f) continue;
                cells.Add((Mathf.RoundToInt(Vector3.Dot(vertices[i], u) / PipSpacing),
                    Mathf.RoundToInt(Vector3.Dot(vertices[i], v) / PipSpacing)));
            }
            return cells.Count;
        }
    }
}
