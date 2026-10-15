using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using NUnit.Framework;

namespace Camitan.Game.Tests
{
    public sealed class BoardRulesTests
    {
        [Test]
        public void R_BRD_01_TopologyIsDerivedForAnyHexSet()
        {
            var layout = new BoardLayout(new[] { new AxialCoord(0, 0), new AxialCoord(1, 0) });
            var topology = BoardTopology.Derive(layout);

            Assert.That(topology.Vertices, Has.Count.EqualTo(10));
            Assert.That(topology.Edges, Has.Count.EqualTo(11));
            Assert.That(topology.BoundaryEdges, Has.Count.EqualTo(10));

            var isolated = BoardTopology.Derive(new BoardLayout(new[] { new AxialCoord(-8, 12) }));
            Assert.That(isolated.Vertices, Has.Count.EqualTo(6));
            Assert.That(isolated.Edges, Has.Count.EqualTo(6));
            Assert.That(isolated.BoundaryEdges, Has.Count.EqualTo(6));

            var disconnected = BoardTopology.Derive(new BoardLayout(new[] { new AxialCoord(-8, 12), new AxialCoord(8, -12) }));
            Assert.That(disconnected.Vertices, Has.Count.EqualTo(12));
            Assert.That(disconnected.Edges, Has.Count.EqualTo(12));
        }

        [Test]
        public void R_BRD_02_LayoutOwnsFrameAndHarborSlots()
        {
            var layout = BoardLayout.CreateStandard();

            Assert.That(layout.HexPositions, Has.Count.EqualTo(19));
            Assert.That(layout.Frame.BoundaryEdges, Has.Count.EqualTo(30));
            Assert.That(layout.HarborSlots, Has.Count.EqualTo(9));
            Assert.That(layout.HarborSlots.All(layout.Frame.BoundaryEdges.Contains), Is.True);
            Assert.Throws<System.ArgumentException>(() => new BoardLayout(
                new[] { new AxialCoord(0, 0), new AxialCoord(1, 0) },
                new[] { new BoardEdgeId(new AxialCoord(0, 0), new AxialCoord(1, 0)) }));
        }

        [Test]
        public void R_BRD_03_StarterAndBalancedGeneratorsUseConfiguredComponents()
        {
            var layout = BoardLayout.CreateStandard();
            var starter = new StarterBoardGenerator().Generate(layout, 123UL);
            var balanced = new BalancedRandomBoardGenerator().Generate(layout, 123UL);

            AssertTerrainDistribution(starter);
            AssertTokenDistribution(starter);
            AssertTerrainDistribution(balanced);
            AssertTokenDistribution(balanced);
            AssertBoardsEqual(new StarterBoardGenerator().Generate(layout, 456UL), starter);
            AssertBoardsEqual(new BalancedRandomBoardGenerator().Generate(layout, 123UL), balanced);
            Assert.That(new BalancedRandomBoardGenerator().Generate(layout, 456UL), Is.Not.EqualTo(balanced));
        }

        [Test]
        public void R_BRD_04_BalancedGeneratorSeparatesRiskyAndRepeatedTokens()
        {
            BoardDefinition board;
            for (ulong seed = 0; seed < 64; seed++)
            {
                board = new BalancedRandomBoardGenerator().Generate(BoardLayout.CreateStandard(), seed);
                foreach (var hex in board.Hexes.Where(hex => hex.NumberToken.HasValue))
                {
                    foreach (var neighbor in Neighbors(hex.Position).Where(board.Layout.Contains))
                    {
                        var neighborToken = board[neighbor].NumberToken;
                        Assert.That(neighborToken, Is.Not.EqualTo(hex.NumberToken), $"Repeated token at {hex.Position} and {neighbor} for seed {seed}.");
                        Assert.That(!(IsHighToken(hex.NumberToken.GetValueOrDefault()) && IsHighToken(neighborToken.GetValueOrDefault())), Is.True,
                            $"Adjacent high tokens at {hex.Position} and {neighbor} for seed {seed}.");
                    }
                }
                Assert.That(board.Hexes.Where(hex => hex.Terrain == Terrain.Desert).All(hex => !hex.NumberToken.HasValue), Is.True);
            }
        }

        [Test]
        public void R_BRD_05_BanditStartsOnTheDesert()
        {
            var board = new BalancedRandomBoardGenerator().Generate(BoardLayout.CreateStandard(), 44UL);
            Assert.That(board[board.BanditPosition].Terrain, Is.EqualTo(Terrain.Desert));
            Assert.That(board.BanditPosition, Is.EqualTo(board.Hexes.Single(hex => hex.Terrain == Terrain.Desert).Position));
        }

        private static bool IsHighToken(int? token) => token == 6 || token == 8;

        private static System.Collections.Generic.IEnumerable<AxialCoord> Neighbors(AxialCoord position)
        {
            for (var direction = 0; direction < 6; direction++)
                yield return position.Neighbor(direction);
        }

        private static void AssertBoardsEqual(BoardDefinition actual, BoardDefinition expected)
        {
            Assert.That(actual.Hexes, Is.EqualTo(expected.Hexes));
            Assert.That(actual.Harbors, Is.EqualTo(expected.Harbors));
            Assert.That(actual.BanditPosition, Is.EqualTo(expected.BanditPosition));
        }

        private static void AssertTerrainDistribution(BoardDefinition board)
        {
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Forest), Is.EqualTo(4));
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Pasture), Is.EqualTo(4));
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Fields), Is.EqualTo(4));
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Hills), Is.EqualTo(3));
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Mountains), Is.EqualTo(3));
            Assert.That(board.Hexes.Count(hex => hex.Terrain == Terrain.Desert), Is.EqualTo(1));
        }

        private static void AssertTokenDistribution(BoardDefinition board)
        {
            var tokens = board.Hexes.Where(hex => hex.NumberToken.HasValue).Select(hex => hex.NumberToken.GetValueOrDefault()).OrderBy(token => token).ToArray();
            Assert.That(tokens, Is.EqualTo(new[] { 2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12 }));
            Assert.That(board.Harbors, Has.Count.EqualTo(9));
            Assert.That(board.Harbors.Count(harbor => harbor.Type == HarborType.Generic), Is.EqualTo(4));
            Assert.That(board.Harbors.Count(harbor => harbor.Type == HarborType.Specific), Is.EqualTo(5));
            Assert.That(board.Harbors.Where(harbor => harbor.Type == HarborType.Specific).Select(harbor => harbor.Resource).Distinct().Count(), Is.EqualTo(5));
        }
    }
}
