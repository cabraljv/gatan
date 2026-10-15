using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;

namespace Camitan.Game.Board
{
    public readonly struct BoardVertexId : IEquatable<BoardVertexId>, IComparable<BoardVertexId>
    {
        public BoardVertexId(AxialCoord first, AxialCoord second, AxialCoord third)
        {
            var positions = new[] { first, second, third };
            Array.Sort(positions);
            A = positions[0];
            B = positions[1];
            C = positions[2];
        }

        public AxialCoord A { get; }
        public AxialCoord B { get; }
        public AxialCoord C { get; }
        public int CompareTo(BoardVertexId other)
        {
            var comparison = A.CompareTo(other.A);
            if (comparison != 0) return comparison;
            comparison = B.CompareTo(other.B);
            return comparison != 0 ? comparison : C.CompareTo(other.C);
        }
        public bool Equals(BoardVertexId other) => A == other.A && B == other.B && C == other.C;
        public override bool Equals(object? obj) => obj is BoardVertexId other && Equals(other);
        public override int GetHashCode() => unchecked(((A.GetHashCode() * 397) ^ B.GetHashCode()) * 397 ^ C.GetHashCode());
        public static bool operator ==(BoardVertexId left, BoardVertexId right) => left.Equals(right);
        public static bool operator !=(BoardVertexId left, BoardVertexId right) => !left.Equals(right);
    }

    public readonly struct BoardEdgeId : IEquatable<BoardEdgeId>, IComparable<BoardEdgeId>
    {
        public BoardEdgeId(AxialCoord firstHex, AxialCoord secondHex)
        {
            if (firstHex.CompareTo(secondHex) <= 0) { A = firstHex; B = secondHex; }
            else { A = secondHex; B = firstHex; }
        }

        public AxialCoord A { get; }
        public AxialCoord B { get; }
        public int CompareTo(BoardEdgeId other)
        {
            var comparison = A.CompareTo(other.A);
            return comparison != 0 ? comparison : B.CompareTo(other.B);
        }
        public bool Equals(BoardEdgeId other) => A == other.A && B == other.B;
        public override bool Equals(object? obj) => obj is BoardEdgeId other && Equals(other);
        public override int GetHashCode() => unchecked((A.GetHashCode() * 397) ^ B.GetHashCode());
        public static bool operator ==(BoardEdgeId left, BoardEdgeId right) => left.Equals(right);
        public static bool operator !=(BoardEdgeId left, BoardEdgeId right) => !left.Equals(right);
    }

    public readonly struct BoardEdge : IEquatable<BoardEdge>
    {
        public BoardEdge(BoardEdgeId id, BoardVertexId firstVertex, BoardVertexId secondVertex, bool isBoundary)
        {
            Id = id;
            if (firstVertex.CompareTo(secondVertex) <= 0) { FirstVertex = firstVertex; SecondVertex = secondVertex; }
            else { FirstVertex = secondVertex; SecondVertex = firstVertex; }
            IsBoundary = isBoundary;
        }

        public BoardEdgeId Id { get; }
        public BoardVertexId FirstVertex { get; }
        public BoardVertexId SecondVertex { get; }
        public bool IsBoundary { get; }
        public bool Equals(BoardEdge other) => Id.Equals(other.Id);
        public override bool Equals(object? obj) => obj is BoardEdge other && Equals(other);
        public override int GetHashCode() => Id.GetHashCode();
    }

    public sealed class BoardTopology
    {
        private BoardTopology(IReadOnlyList<BoardVertexId> vertices, IReadOnlyList<BoardEdge> edges, IReadOnlyList<BoardEdgeId> boundaryEdges)
        {
            Vertices = vertices;
            Edges = edges;
            BoundaryEdges = boundaryEdges;
        }

        public IReadOnlyList<BoardVertexId> Vertices { get; }
        public IReadOnlyList<BoardEdge> Edges { get; }
        public IReadOnlyList<BoardEdgeId> BoundaryEdges { get; }

        public static BoardTopology Derive(BoardLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var positions = new HashSet<AxialCoord>(layout.HexPositions);
            var vertices = new SortedSet<BoardVertexId>();
            var edges = new SortedDictionary<BoardEdgeId, BoardEdge>();
            var boundary = new SortedSet<BoardEdgeId>();

            foreach (var position in layout.HexPositions)
            {
                for (var direction = 0; direction < 6; direction++)
                {
                    vertices.Add(VertexAt(position, direction));
                    var neighbor = position.Neighbor(direction);
                    var edgeId = new BoardEdgeId(position, neighbor);
                    var isBoundary = !positions.Contains(neighbor);
                    var firstVertex = VertexAt(position, (direction + 5) % 6);
                    var secondVertex = VertexAt(position, direction);
                    var edge = new BoardEdge(edgeId, firstVertex, secondVertex, isBoundary);
                    if (!edges.TryGetValue(edgeId, out var existing) || (existing.IsBoundary && !isBoundary))
                        edges[edgeId] = edge;
                    if (isBoundary) boundary.Add(edgeId);
                }
            }

            return new BoardTopology(
                Array.AsReadOnly(vertices.ToArray()),
                Array.AsReadOnly(edges.Values.ToArray()),
                Array.AsReadOnly(boundary.ToArray()));
        }

        internal static BoardVertexId VertexAt(AxialCoord position, int corner) =>
            new BoardVertexId(position, position.Neighbor(corner), position.Neighbor((corner + 1) % 6));
    }
}
