using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;

namespace Camitan.Game.Board
{
    public sealed class BoardFrame
    {
        internal BoardFrame(IReadOnlyList<BoardEdgeId> boundaryEdges) => BoundaryEdges = boundaryEdges;
        public IReadOnlyList<BoardEdgeId> BoundaryEdges { get; }
    }

    public sealed class BoardLayout
    {
        private static readonly AxialCoord[] StandardPositionArray = CreateStandardPositions();
        private readonly HashSet<AxialCoord> _positionSet;

        public BoardLayout(IEnumerable<AxialCoord> hexPositions, IEnumerable<BoardEdgeId>? harborSlots = null)
        {
            if (hexPositions == null) throw new ArgumentNullException(nameof(hexPositions));
            var sourcePositions = hexPositions.ToArray();
            var positions = sourcePositions.Distinct().OrderBy(position => position).ToArray();
            if (positions.Length == 0) throw new ArgumentException("A board layout must contain at least one hex.", nameof(hexPositions));
            if (positions.Length != sourcePositions.Length) throw new ArgumentException("Hex positions must be unique.", nameof(hexPositions));

            HexPositions = Array.AsReadOnly(positions);
            _positionSet = new HashSet<AxialCoord>(positions);
            var topology = BoardTopology.Derive(this);
            Frame = new BoardFrame(topology.BoundaryEdges);

            var slots = (harborSlots ?? Array.Empty<BoardEdgeId>()).Distinct().OrderBy(slot => slot).ToArray();
            var boundarySet = new HashSet<BoardEdgeId>(Frame.BoundaryEdges);
            if (slots.Any(slot => !boundarySet.Contains(slot)))
                throw new ArgumentException("Every harbor slot must be an edge on the board frame.", nameof(harborSlots));
            HarborSlots = Array.AsReadOnly(slots);
        }

        public IReadOnlyList<AxialCoord> HexPositions { get; }
        public BoardFrame Frame { get; }
        public IReadOnlyList<BoardEdgeId> HarborSlots { get; }
        public bool Contains(AxialCoord position) => _positionSet.Contains(position);

        public static BoardLayout CreateStandard()
        {
            var boundaryEdges = BoardTopology.Derive(new BoardLayout(StandardPositionArray)).BoundaryEdges;
            var slots = new List<BoardEdgeId>();
            for (var i = 0; i < 9; i++) slots.Add(boundaryEdges[i * 30 / 9]);
            return new BoardLayout(StandardPositionArray, slots);
        }

        internal static IReadOnlyList<AxialCoord> StandardPositions => Array.AsReadOnly(StandardPositionArray);

        private static AxialCoord[] CreateStandardPositions()
        {
            var positions = new List<AxialCoord>();
            for (var q = -2; q <= 2; q++)
                for (var r = Math.Max(-2, -q - 2); r <= Math.Min(2, -q + 2); r++)
                    positions.Add(new AxialCoord(q, r));
            positions.Sort();
            return positions.ToArray();
        }
    }
}
