using System;

namespace Camitan.Foundation.Geometry
{
    /// <summary>A coordinate in the axial hex grid using q/r axes.</summary>
    public readonly struct AxialCoord : IEquatable<AxialCoord>, IComparable<AxialCoord>
    {
        private static readonly AxialCoord[] Directions =
        {
            new AxialCoord(1, 0), new AxialCoord(1, -1), new AxialCoord(0, -1),
            new AxialCoord(-1, 0), new AxialCoord(-1, 1), new AxialCoord(0, 1)
        };

        public AxialCoord(int q, int r) { Q = q; R = r; }
        public int Q { get; }
        public int R { get; }
        public int DistanceTo(AxialCoord other)
        {
            var dq = Math.Abs(Q - other.Q);
            var dr = Math.Abs(R - other.R);
            var ds = Math.Abs((Q + R) - (other.Q + other.R));
            return (dq + dr + ds) / 2;
        }

        public AxialCoord Neighbor(int direction)
        {
            if (direction < 0 || direction >= Directions.Length)
                throw new ArgumentOutOfRangeException(nameof(direction), "Direction must be between 0 and 5.");
            return new AxialCoord(Q + Directions[direction].Q, R + Directions[direction].R);
        }

        public int CompareTo(AxialCoord other)
        {
            var qComparison = Q.CompareTo(other.Q);
            return qComparison != 0 ? qComparison : R.CompareTo(other.R);
        }

        public bool Equals(AxialCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object? obj) => obj is AxialCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Q * 397) ^ R);
        public override string ToString() => $"({Q},{R})";
        public static bool operator ==(AxialCoord left, AxialCoord right) => left.Equals(right);
        public static bool operator !=(AxialCoord left, AxialCoord right) => !left.Equals(right);
    }
}

