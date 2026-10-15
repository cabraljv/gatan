using System;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using NUnit.Framework;

namespace Camitan.Game.Tests
{
    public sealed class BoardValidationTests
    {
        [Test]
        public void R_BRD_01_TopologyKeysHaveStableValueEqualityAndOrdering()
        {
            var a = new AxialCoord(0, 0);
            var b = new AxialCoord(1, 0);
            var c = new AxialCoord(0, 1);
            var vertex = new BoardVertexId(a, b, c);
            var sameVertex = new BoardVertexId(c, a, b);
            var edge = new BoardEdgeId(a, b);
            var sameEdge = new BoardEdgeId(b, a);
            var topology = BoardTopology.Derive(new BoardLayout(new[] { a }));
            var boundary = topology.Edges[0];

            Assert.That(vertex.A, Is.EqualTo(a));
            Assert.That(vertex.B, Is.EqualTo(c));
            Assert.That(vertex.C, Is.EqualTo(b));
            Assert.That(vertex, Is.EqualTo(sameVertex));
            Assert.That(vertex.Equals((object)sameVertex), Is.True);
            Assert.That(vertex.GetHashCode(), Is.EqualTo(sameVertex.GetHashCode()));
            Assert.That(vertex.CompareTo(new BoardVertexId(a, c, new AxialCoord(2, 0))), Is.LessThan(0));
            Assert.That(vertex == sameVertex, Is.True);
            Assert.That(vertex != new BoardVertexId(a, b, new AxialCoord(2, 0)), Is.True);
            Assert.That(edge.A, Is.EqualTo(a));
            Assert.That(edge.B, Is.EqualTo(b));
            Assert.That(edge, Is.EqualTo(sameEdge));
            Assert.That(edge.Equals((object)sameEdge), Is.True);
            Assert.That(edge.GetHashCode(), Is.EqualTo(sameEdge.GetHashCode()));
            Assert.That(edge.CompareTo(new BoardEdgeId(a, c)), Is.GreaterThan(0));
            Assert.That(edge == sameEdge, Is.True);
            Assert.That(edge != new BoardEdgeId(a, c), Is.True);
            Assert.That(boundary.Id, Is.Not.EqualTo(default(BoardEdgeId)));
            Assert.That(boundary.FirstVertex, Is.Not.EqualTo(default(BoardVertexId)));
            Assert.That(boundary.SecondVertex, Is.Not.EqualTo(default(BoardVertexId)));
            Assert.That(boundary.IsBoundary, Is.True);
            Assert.That(boundary.Equals((object)boundary), Is.True);
            Assert.That(boundary.GetHashCode(), Is.EqualTo(boundary.Id.GetHashCode()));
        }

        [Test]
        public void R_BRD_02_LayoutAndTopologyRejectInvalidInputs()
        {
            Assert.Throws<ArgumentNullException>(() => new BoardLayout(null!));
            Assert.Throws<ArgumentException>(() => new BoardLayout(Array.Empty<AxialCoord>()));
            Assert.Throws<ArgumentException>(() => new BoardLayout(new[] { new AxialCoord(0, 0), new AxialCoord(0, 0) }));
            Assert.Throws<ArgumentNullException>(() => BoardTopology.Derive(null!));
        }

        [Test]
        public void R_BRD_03_BoardValuesValidateTerrainTokensAndHarbors()
        {
            var position = new AxialCoord(0, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardHex(position, (Terrain)99, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardHex(position, Terrain.Forest, 7));
            Assert.Throws<ArgumentException>(() => new BoardHex(position, Terrain.Desert, 2));

            var firstHex = new BoardHex(position, Terrain.Forest, 2);
            var equalHex = new BoardHex(position, Terrain.Forest, 2);
            Assert.That(firstHex.Equals(equalHex), Is.True);
            Assert.That(firstHex.Equals((object)equalHex), Is.True);
            Assert.That(firstHex.GetHashCode(), Is.EqualTo(equalHex.GetHashCode()));

            Assert.Throws<ArgumentOutOfRangeException>(() => new HarborDefinition(default, (HarborType)99, null));
            Assert.Throws<ArgumentException>(() => new HarborDefinition(default, HarborType.Generic, ResourceType.Wood));
            Assert.Throws<ArgumentException>(() => new HarborDefinition(default, HarborType.Specific, null));

            var harbor = new HarborDefinition(default, HarborType.Specific, ResourceType.Wood);
            var sameHarbor = new HarborDefinition(default, HarborType.Specific, ResourceType.Wood);
            Assert.That(harbor.Equals(sameHarbor), Is.True);
            Assert.That(harbor.Equals((object)sameHarbor), Is.True);
            Assert.That(harbor.GetHashCode(), Is.EqualTo(sameHarbor.GetHashCode()));
        }

        [Test]
        public void R_BRD_05_BoardDefinitionRejectsMissingProducingTokensAndWrongBanditLocation()
        {
            var layout = BoardLayout.CreateStandard();
            var board = new StarterBoardGenerator().Generate(layout, 0UL);
            var invalidHexes = board.Hexes.Select(hex => hex.Position == board.BanditPosition
                ? new BoardHex(hex.Position, Terrain.Forest, 2)
                : hex);
            Assert.Throws<ArgumentException>(() => new BoardDefinition(layout, invalidHexes, board.Harbors, board.BanditPosition));
            Assert.Throws<ArgumentException>(() => new BoardDefinition(layout, board.Hexes, board.Harbors, layout.HexPositions[0]));
            Assert.Throws<ArgumentException>(() => new BoardDefinition(layout, board.Hexes, board.Harbors.Take(8), board.BanditPosition));
        }
    }
}
