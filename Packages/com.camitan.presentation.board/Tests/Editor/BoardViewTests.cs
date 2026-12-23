using System.Linq;
using System.Collections.Generic;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;
using UnityEngine;
using BoardTerrain = Camitan.Game.Board.Terrain;

namespace Camitan.Presentation.Board.Tests
{
    public sealed class BoardViewTests
    {
        [Test]
        public void Render_CreatesOnePrismPerBoardHexAndGroupsTerrainSubmeshes()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var gameObject = new GameObject("Board view test");
            try
            {
                var view = gameObject.AddComponent<BoardView>();
                view.Render(definition);

                var mesh = gameObject.GetComponent<MeshFilter>().sharedMesh;
                var renderer = gameObject.GetComponent<MeshRenderer>();
                Assert.That(mesh.vertexCount, Is.EqualTo(definition.Hexes.Count * 13));
                Assert.That(mesh.normals[0].y, Is.GreaterThan(0.99f));
                Assert.That(mesh.subMeshCount, Is.EqualTo(6));
                Assert.That(renderer.sharedMaterials, Has.Length.EqualTo(6));
                Assert.That(renderer.sharedMaterials.All(material => material.shader.name == "Camitan/GrayboxUnlit"), Is.True,
                    "Graybox terrain must use the packaged shader so player builds do not depend on stripped built-in shaders.");
                Assert.That(Enumerable.Range(0, mesh.subMeshCount).Sum(index => (long)mesh.GetIndexCount(index)),
                    Is.EqualTo((long)(definition.Hexes.Count * 54)));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Render_UsesAxialCoordinatesForWorldSpacing()
        {
            var layout = new BoardLayout(new[] { new AxialCoord(0, 0), new AxialCoord(1, 0) });
            var definition = new BoardDefinition(layout, new[]
            {
                new BoardHex(new AxialCoord(0, 0), BoardTerrain.Forest, 5),
                new BoardHex(new AxialCoord(1, 0), BoardTerrain.Desert, null)
            }, System.Array.Empty<HarborDefinition>(), new AxialCoord(1, 0));
            var gameObject = new GameObject("Board spacing test");
            try
            {
                gameObject.AddComponent<BoardView>().Render(definition);
                var bounds = gameObject.GetComponent<MeshFilter>().sharedMesh.bounds;

                Assert.That(bounds.size.x, Is.EqualTo(Mathf.Sqrt(3f) * 2f).Within(0.001f));
                Assert.That(bounds.size.z, Is.EqualTo(2f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Render_NullDefinitionThrows()
        {
            var gameObject = new GameObject("Invalid board test");
            try
            {
                var view = gameObject.AddComponent<BoardView>();
                Assert.Throws<System.ArgumentNullException>(() => view.Render((BoardDefinition)null));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void CameraRig_PanOrbitAndZoomUpdateWithinConfiguredLimits()
        {
            var root = new GameObject("Camera rig test");
            var cameraObject = new GameObject("Board camera");
            cameraObject.transform.SetParent(root.transform);
            cameraObject.AddComponent<Camera>();
            try
            {
                var rig = root.AddComponent<BoardCameraRig>();
                rig.Focus(Vector3.zero);
                rig.Pan(new Vector2(20f, 0f));
                rig.Orbit(new Vector2(120f, 1000f));
                rig.Zoom(10000f);

                Assert.That(rig.FocusPoint, Is.Not.EqualTo(Vector3.zero));
                Assert.That(rig.Pitch, Is.EqualTo(25f).Within(0.001f));
                Assert.That(rig.Distance, Is.EqualTo(4.5f).Within(0.001f), "Close zoom lets players inspect the diorama models.");
                Assert.That(cameraObject.transform.position, Is.Not.EqualTo(rig.FocusPoint));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CameraRig_ZoomKeepsThePointedSpotStillAndReturnsToTheStartingView()
        {
            var root = new GameObject("Camera zoom test");
            var cameraObject = new GameObject("Board camera");
            cameraObject.transform.SetParent(root.transform);
            var view = cameraObject.AddComponent<Camera>();
            try
            {
                var rig = root.AddComponent<BoardCameraRig>();
                var home = new Vector3(0f, 0f, -1f);
                rig.ResetView(home, 1.16f);
                var start = rig.Distance;
                var spot = new Vector3(1.5f, 0f, 0.5f);
                var before = view.WorldToViewportPoint(spot);

                rig.Pinch(1.5f, spot);
                Assert.That(rig.Distance, Is.EqualTo(start / 1.5f).Within(0.001f));
                var after = view.WorldToViewportPoint(spot);
                Assert.That(after.x, Is.EqualTo(before.x).Within(0.001f));
                Assert.That(after.y, Is.EqualTo(before.y).Within(0.001f));

                rig.Zoom(1f, spot);
                Assert.That(rig.IsInShot, Is.False, "Zooming never blocks the next input.");
                Assert.That(rig.Distance, Is.LessThan(start / 1.5f * 0.95f), "One wheel notch is clearly visible.");
                for (var step = 0; step < 12; step++) rig.Zoom(1f, new Vector3(30f, 0f, 30f));
                Assert.That(Vector3.Distance(rig.FocusPoint, home), Is.LessThan(6f), "The island stays in reach.");
                while (rig.Distance < start - 0.001f) rig.Zoom(-1f, spot);
                Assert.That(Vector3.Distance(rig.FocusPoint, home), Is.LessThan(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(1f, 1f)]
        [TestCase(-120f, -1f)]
        [TestCase(0.2f, 0.2f)]
        [TestCase(2400f, 4f)]
        public void CameraInput_ReadsWheelNotchesOfEveryPlatform(float scroll, float steps) =>
            Assert.That(BoardCameraInput.ToSteps(scroll), Is.EqualTo(steps).Within(0.001f));

        [Test]
        public void CameraRig_ResetViewRestoresStartingPitchYawAndDistance()
        {
            var root = new GameObject("Camera reset test");
            var cameraObject = new GameObject("Board camera");
            cameraObject.transform.SetParent(root.transform);
            cameraObject.AddComponent<Camera>();
            try
            {
                var rig = root.AddComponent<BoardCameraRig>();
                var pitch = rig.Pitch;
                var yaw = rig.Yaw;
                var distance = rig.Distance;
                rig.Orbit(new Vector2(200f, 50f));
                rig.Zoom(800f);

                rig.ResetView(new Vector3(1f, 0f, 2f));

                Assert.That(rig.Pitch, Is.EqualTo(pitch).Within(0.001f));
                Assert.That(rig.Yaw, Is.EqualTo(yaw).Within(0.001f));
                Assert.That(rig.Distance, Is.EqualTo(distance).Within(0.001f));
                Assert.That(rig.FocusPoint, Is.EqualTo(new Vector3(1f, 0f, 2f)));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LegalTargetHighlighter_BuildsTypedTargetsFromCommandsAndHexIds()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var topology = BoardTopology.Derive(definition.Layout);
            var root = new GameObject("Legal target test");
            try
            {
                var highlighter = root.AddComponent<BoardLegalTargetHighlighter>();
                highlighter.SetTargets(definition, new[] { definition.BanditPosition }, topology.Vertices.Take(2), topology.Edges.Take(3).Select(edge => edge.Id));

                Assert.That(highlighter.LegalHexCount, Is.EqualTo(1));
                Assert.That(highlighter.LegalVertexCount, Is.EqualTo(2));
                Assert.That(highlighter.LegalEdgeCount, Is.EqualTo(3));
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(), Has.Length.EqualTo(3));
                Assert.That(root.GetComponentsInChildren<MeshRenderer>().All(renderer =>
                    renderer.sharedMaterial.shader.name == "Camitan/GrayboxUnlit"), Is.True);

                var commands = new GameCommand[]
                {
                    new PlaceSetupSettlementCommand(new PlayerId(0), topology.Vertices[3]),
                    new PlaceSetupRoadCommand(new PlayerId(0), topology.Edges[4].Id),
                    new RollDiceCommand(new PlayerId(0))
                };
                highlighter.SetLegalCommands(definition, commands);
                Assert.That(highlighter.LegalHexCount, Is.Zero);
                Assert.That(highlighter.LegalVertexCount, Is.EqualTo(1));
                Assert.That(highlighter.LegalEdgeCount, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LegalTargetHighlighter_RoadStripFollowsSharedHexEdge()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var edge = new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0));
            var root = new GameObject("Road target orientation test");
            try
            {
                var highlighter = root.AddComponent<BoardLegalTargetHighlighter>();
                highlighter.SetTargets(definition, System.Array.Empty<AxialCoord>(),
                    System.Array.Empty<BoardVertexId>(), new[] { edge });
                var bounds = root.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;

                Assert.That(bounds.size.z, Is.GreaterThan(bounds.size.x * 4f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LegalTargetHighlighter_RoadStripFacesUpwardFromTheBoard()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var edge = new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0));
            var root = new GameObject("Road target visibility test");
            try
            {
                root.AddComponent<BoardLegalTargetHighlighter>().SetTargets(definition,
                    System.Array.Empty<AxialCoord>(), System.Array.Empty<BoardVertexId>(), new[] { edge });
                var normals = root.GetComponentInChildren<MeshFilter>().sharedMesh.normals;

                Assert.That(normals, Is.Not.Empty);
                Assert.That(normals.All(normal => normal.y > 0.99f), Is.True,
                    "Legal road markers must face the camera above the board to remain visible.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Render_PlayerViewCreatesTerrainAndPublicPieces()
        {
            var player = new PlayerId(0);
            var layout = BoardLayout.CreateStandard();
            var definition = new StarterBoardGenerator().Generate(layout, 11UL);
            var topology = BoardTopology.Derive(layout);
            var publicPlayer = new PublicPlayerView(player,
                new[] { topology.Vertices[0] }, new[] { topology.Edges[0].Id }, 3,
                new[] { topology.Vertices[1] }, publicVictoryPoints: 3, longestRoadLength: 1);
            var view = new PlayerView(player, definition, GamePhase.Main, player, player, 0, 0,
                new[] { publicPlayer }, new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>(),
                banditPosition: definition.BanditPosition, winner: null, victoryPoints: 3);
            var gameObject = new GameObject("Board view infrastructure test");
            try
            {
                gameObject.AddComponent<BoardView>().Render(view);

                Assert.That(gameObject.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
                Assert.That(gameObject.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThanOrEqualTo(5));
                Assert.That(gameObject.GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => renderer.GetComponent<TextMesh>() == null)
                    .All(renderer => renderer.sharedMaterial.shader.name == "Camitan/GrayboxUnlit"), Is.True);
                var names = gameObject.GetComponentsInChildren<Transform>().Select(item => item.name).ToArray();
                Assert.That(names.Count(name => name == "Graybox Settlement"), Is.EqualTo(1));
                Assert.That(names.Count(name => name == "Graybox City"), Is.EqualTo(1));
                Assert.That(names.Count(name => name == "Graybox Road"), Is.EqualTo(1));
                Assert.That(names.Count(name => name == "Graybox Bandit"), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void Render_PlayerViewShowsNumberTokensOnEveryProducingHex()
        {
            var player = new PlayerId(0);
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 11UL);
            var view = new PlayerView(player, definition, GamePhase.Setup, player, player, 0, 0,
                new[] { new PublicPlayerView(player, System.Array.Empty<BoardVertexId>(), System.Array.Empty<BoardEdgeId>(), 0) },
                new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>(),
                banditPosition: definition.BanditPosition, winner: null, victoryPoints: 0);
            var gameObject = new GameObject("Board number token test");
            try
            {
                gameObject.AddComponent<BoardView>().Render(view);
                var expected = definition.Hexes.Where(hex => hex.NumberToken.HasValue)
                    .Select(hex => hex.NumberToken!.Value).OrderBy(number => number).ToArray();
                var labelMeshes = gameObject.GetComponentsInChildren<Transform>()
                    .Where(transform => transform.name == "Graybox Number Token")
                    .Select(transform =>
                    {
                        var label = transform.Find("Number Label");
                        return label != null && label.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    })
                    .Where(mesh => mesh != null)
                    .ToArray();
                Assert.That(labelMeshes, Has.Length.EqualTo(expected.Length));
                Assert.That(labelMeshes.All(mesh => mesh!.normals.All(normal => normal.y > 0.99f)), Is.True,
                    "Number glyphs must face upward so the camera can read them.");
                var actual = labelMeshes
                    .Select(mesh => int.Parse(mesh!.name.Replace("Graybox Number ", string.Empty).Replace(" Glyphs", string.Empty)))
                    .OrderBy(number => number).ToArray();

                Assert.That(actual, Is.EqualTo(expected),
                    "The board must display every generated number token so players can make informed placements.");
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void EventAnimationQueue_ConsumesEventsInOrderWithSpeedPauseAndSkip()
        {
            var root = new GameObject("Animation queue test");
            try
            {
                var queue = root.AddComponent<BoardEventAnimationQueue>();
                var first = new SetupCompletedEvent(new PlayerId(0));
                var second = new TurnEndedEvent(new PlayerId(0), new PlayerId(1));
                var timeline = new List<string>();
                queue.AnimationStarted += gameEvent => timeline.Add("start:" + gameEvent.GetType().Name);
                queue.AnimationCompleted += gameEvent => timeline.Add("end:" + gameEvent.GetType().Name);
                queue.SetSpeed(2f);
                queue.EnqueueEvents(new GameEvent[] { first, second });

                queue.Advance(0.2f);
                Assert.That(queue.CurrentEvent, Is.SameAs(first));
                Assert.That(queue.PendingCount, Is.EqualTo(1));
                queue.IsPaused = true;
                queue.Advance(2f);
                Assert.That(queue.CurrentEvent, Is.SameAs(first));
                queue.IsPaused = false;
                queue.IsSuspended = true;
                queue.Advance(5f);
                Assert.That(queue.CurrentEvent, Is.SameAs(first), "Menu suspension freezes playback independently.");
                queue.IsSuspended = false;
                queue.Advance(0.1f);
                Assert.That(queue.CurrentEvent, Is.SameAs(second));
                queue.SkipAll();

                Assert.That(queue.IsAnimating, Is.False);
                Assert.That(queue.PendingCount, Is.Zero);
                Assert.That(timeline, Is.EqualTo(new[]
                {
                    "start:SetupCompletedEvent", "end:SetupCompletedEvent",
                    "start:TurnEndedEvent", "end:TurnEndedEvent"
                }));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => queue.SetSpeed(1.5f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
