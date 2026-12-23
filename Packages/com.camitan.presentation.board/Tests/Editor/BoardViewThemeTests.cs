using System.Collections.Generic;
using System.Linq;
using Camitan.Content;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Camitan.Presentation.Board.Tests
{
    public sealed class BoardViewThemeTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void Render_WithThemeInstantiatesOneTerrainModelPerHexInsteadOfGrayboxMesh()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var view = CreateView(CreateTheme());

            view.Render(definition);

            Assert.That(view.GetComponent<MeshFilter>().sharedMesh, Is.Null,
                "Themed boards render terrain models, not the graybox prism mesh.");
            var tiles = Children(view, "Tile ");
            Assert.That(tiles, Has.Length.EqualTo(definition.Hexes.Count));
            foreach (var hex in definition.Hexes)
            {
                var expected = new Vector3(Mathf.Sqrt(3f) * (hex.Position.Q + hex.Position.R * 0.5f), 0f, 1.5f * hex.Position.R);
                var tile = tiles.Single(item => Vector3.Distance(item.transform.localPosition, expected) < 0.001f);
                Assert.That(tile.name, Is.EqualTo("Tile " + hex.Terrain));
                Assert.That(Mathf.Repeat(tile.transform.localEulerAngles.y + 0.01f, 60f), Is.LessThan(0.02f),
                    "Tiles rotate only by multiples of 60 degrees so the pointy-top hex outline is preserved.");
            }
        }

        [Test]
        public void Render_WithThemeIsDeterministicForTheSameBoard()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var theme = CreateTheme();
            var first = CreateView(theme);
            var second = CreateView(theme);

            first.Render(definition);
            second.Render(definition);

            Assert.That(Snapshot(first), Is.EqualTo(Snapshot(second)));
        }

        [Test]
        public void Render_WithThemeAddsNumberTokensSeaAndHarbors()
        {
            var definition = new StarterBoardGenerator().Generate(BoardLayout.CreateStandard(), 17UL);
            var view = CreateView(CreateTheme());

            view.Render(definition);

            Assert.That(Children(view, "Number Token "), Has.Length.EqualTo(definition.Hexes.Count(hex => hex.NumberToken.HasValue)));
            Assert.That(Children(view, "Sea"), Has.Length.EqualTo(1));
            var harbors = Children(view, "Harbor");
            Assert.That(harbors, Has.Length.EqualTo(definition.Harbors.Count));
            foreach (var harbor in harbors)
            {
                var outward = harbor.transform.right;
                Assert.That(Vector3.Dot(outward, new Vector3(harbor.transform.localPosition.x, 0f, harbor.transform.localPosition.z)),
                    Is.GreaterThan(0f), "Harbor piers must point from the coast out to sea.");
                Assert.That(Vector3.Dot(harbor.transform.up, Vector3.up), Is.EqualTo(1f).Within(0.001f),
                    "Piers facing local -X must turn around, not flip upside down.");
            }
        }

        [Test]
        public void Render_PlayerViewWithThemeTintsPiecesWithPlayerColors()
        {
            var player = new PlayerId(1);
            var layout = BoardLayout.CreateStandard();
            var definition = new StarterBoardGenerator().Generate(layout, 11UL);
            var topology = BoardTopology.Derive(layout);
            var publicPlayer = new PublicPlayerView(player, new[] { topology.Vertices[0] }, new[] { topology.Edges[0].Id }, 3,
                new[] { topology.Vertices[5] }, publicVictoryPoints: 3, longestRoadLength: 1);
            var playerView = new PlayerView(player, definition, GamePhase.Main, player, player, 0, 0,
                new[] { publicPlayer }, new Dictionary<ResourceType, int>(), new Dictionary<ResourceType, int>(),
                banditPosition: definition.BanditPosition, winner: null, victoryPoints: 3);
            var theme = CreateTheme();
            var view = CreateView(theme);

            view.Render(playerView);
            view.Render(playerView);

            Assert.That(Children(view, "Settlement"), Has.Length.EqualTo(1));
            Assert.That(Children(view, "City"), Has.Length.EqualTo(1));
            Assert.That(Children(view, "Road"), Has.Length.EqualTo(1));
            Assert.That(Children(view, "Bandit"), Has.Length.EqualTo(1));
            Assert.That(definition.Hexes.Single(hex => hex.Position == definition.BanditPosition).NumberToken, Is.Null);
            Assert.That(Children(view, "Bandit")[0].transform.localPosition.y, Is.EqualTo(theme.TileTopHeight).Within(0.0001f),
                "Without a number token the bandit stands directly on the tile.");
            var accent = Children(view, "Settlement")[0].GetComponentInChildren<MeshRenderer>().sharedMaterial.GetColor("_AccentColor");
            Assert.That(accent, Is.EqualTo(theme.GetPlayerColor(1)));
        }

        private BoardView CreateView(VisualTheme theme)
        {
            var root = new GameObject("Themed board test");
            created.Add(root);
            var view = root.AddComponent<BoardView>();
            view.Theme = theme;
            return view;
        }

        private VisualTheme CreateTheme()
        {
            var theme = ScriptableObject.CreateInstance<VisualTheme>();
            created.Add(theme);
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            created.Add(material);
            var terrains = new[] { "Forest", "Pasture", "Fields", "Hills", "Mountains", "Desert" }
                .Select(name => new VisualTheme.TerrainVisual { terrain = name, variants = new[] { Model(name + "0"), Model(name + "1") } })
                .ToArray();
            var tokens = new[] { 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 }
                .Select(number => new VisualTheme.NumberTokenVisual { number = number, model = Model("Token" + number) })
                .ToArray();
            theme.Configure(terrains, tokens, Model("Settlement"), Model("City"), Model("Road"), Model("Bandit"),
                Model("Harbor"), material, material, new VisualTheme.AccentColor[0]);
            return theme;
        }

        private GameObject Model(string name)
        {
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = name;
            Object.DestroyImmediate(model.GetComponent<Collider>());
            created.Add(model);
            return model;
        }

        private static GameObject[] Children(BoardView view, string prefix) =>
            Enumerable.Range(0, view.transform.childCount).Select(index => view.transform.GetChild(index).gameObject)
                .Where(child => child.name.StartsWith(prefix)).ToArray();

        private static string[] Snapshot(BoardView view) =>
            Enumerable.Range(0, view.transform.childCount).Select(index => view.transform.GetChild(index))
                .Select(child => $"{child.name}|{child.GetComponentInChildren<MeshFilter>()?.sharedMesh?.name}|{child.localPosition}|{child.localEulerAngles}")
                .ToArray();
    }
}
