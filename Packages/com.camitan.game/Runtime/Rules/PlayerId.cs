using System;

namespace Camitan.Game.Rules
{
    public readonly struct PlayerId : IEquatable<PlayerId>, IComparable<PlayerId>
    {
        public PlayerId(int value) => Value = value;
        public int Value { get; }
        public int CompareTo(PlayerId other) => Value.CompareTo(other.Value);
        public bool Equals(PlayerId other) => Value == other.Value;
        public override bool Equals(object? obj) => obj is PlayerId other && Equals(other);
        public override int GetHashCode() => Value;
        public override string ToString() => Value.ToString();
        public static bool operator ==(PlayerId left, PlayerId right) => left.Equals(right);
        public static bool operator !=(PlayerId left, PlayerId right) => !left.Equals(right);
    }
}
