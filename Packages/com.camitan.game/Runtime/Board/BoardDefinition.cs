using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;

namespace Camitan.Game.Board
{
    public enum Terrain { Forest, Pasture, Fields, Hills, Mountains, Desert }
    public enum ResourceType { Wood, Brick, Wool, Grain, Ore }
    public enum HarborType { Generic, Specific }

    public sealed class BoardHex : IEquatable<BoardHex>
    {
        public BoardHex(AxialCoord position, Terrain terrain, int? numberToken)
        {
            if (terrain < Terrain.Forest || terrain > Terrain.Desert) throw new ArgumentOutOfRangeException(nameof(terrain));
            if (numberToken.HasValue && (numberToken.Value < 2 || numberToken.Value > 12 || numberToken.Value == 7))
                throw new ArgumentOutOfRangeException(nameof(numberToken));
            if (terrain == Terrain.Desert && numberToken.HasValue)
                throw new ArgumentException("A desert cannot have a number token.", nameof(numberToken));
            Position = position;
            Terrain = terrain;
            NumberToken = numberToken;
        }

        public AxialCoord Position { get; }
        public Terrain Terrain { get; }
        public int? NumberToken { get; }
        public bool Equals(BoardHex? other) => other != null && Position == other.Position && Terrain == other.Terrain && NumberToken == other.NumberToken;
        public override bool Equals(object? obj) => Equals(obj as BoardHex);
        public override int GetHashCode() => unchecked((Position.GetHashCode() * 397 ^ (int)Terrain) * 397 ^ NumberToken.GetHashCode());
    }

    public sealed class HarborDefinition : IEquatable<HarborDefinition>
    {
        public HarborDefinition(BoardEdgeId slot, HarborType type, ResourceType? resource)
        {
            if (type != HarborType.Generic && type != HarborType.Specific) throw new ArgumentOutOfRangeException(nameof(type));
            if ((type == HarborType.Generic) != !resource.HasValue)
                throw new ArgumentException("Generic harbors have no resource and specific harbors require one.", nameof(resource));
            Slot = slot;
            Type = type;
            Resource = resource;
        }

        public BoardEdgeId Slot { get; }
        public HarborType Type { get; }
        public ResourceType? Resource { get; }
        public bool Equals(HarborDefinition? other) => other != null && Slot == other.Slot && Type == other.Type && Resource == other.Resource;
        public override bool Equals(object? obj) => Equals(obj as HarborDefinition);
        public override int GetHashCode() => unchecked((Slot.GetHashCode() * 397 ^ (int)Type) * 397 ^ Resource.GetHashCode());
    }

    public sealed class BoardDefinition
    {
        private readonly Dictionary<AxialCoord, BoardHex> _hexesByPosition;

        public BoardDefinition(BoardLayout layout, IEnumerable<BoardHex> hexes, IEnumerable<HarborDefinition> harbors, AxialCoord banditPosition)
            : this(layout, hexes, harbors, banditPosition, true)
        {
        }

        private BoardDefinition(BoardLayout layout, IEnumerable<BoardHex> hexes, IEnumerable<HarborDefinition> harbors,
            AxialCoord banditPosition, bool requireInitialDesert)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            if (hexes == null) throw new ArgumentNullException(nameof(hexes));
            if (harbors == null) throw new ArgumentNullException(nameof(harbors));
            var hexArray = hexes.OrderBy(hex => hex.Position).ToArray();
            if (hexArray.Length != layout.HexPositions.Count || !hexArray.Select(hex => hex.Position).SequenceEqual(layout.HexPositions))
                throw new ArgumentException("Board hexes must cover the layout exactly once.", nameof(hexes));
            if (hexArray.Count(hex => hex.Terrain == Terrain.Desert) != 1 || hexArray.Any(hex => hex.Terrain != Terrain.Desert && !hex.NumberToken.HasValue))
                throw new ArgumentException("A generated board must have exactly one desert and a number token on every producing hex.", nameof(hexes));
            var harborArray = harbors.OrderBy(harbor => harbor.Slot).ToArray();
            if (harborArray.Length != layout.HarborSlots.Count || !harborArray.Select(harbor => harbor.Slot).SequenceEqual(layout.HarborSlots))
                throw new ArgumentException("Harbor definitions must cover the layout harbor slots exactly once.", nameof(harbors));
            if (!layout.Contains(banditPosition) || (requireInitialDesert && hexArray.Single(hex => hex.Position == banditPosition).Terrain != Terrain.Desert))
                throw new ArgumentException(requireInitialDesert ? "The bandit must start on a desert hex." : "The bandit must be on a board hex.", nameof(banditPosition));

            Hexes = Array.AsReadOnly(hexArray);
            Harbors = Array.AsReadOnly(harborArray);
            _hexesByPosition = hexArray.ToDictionary(hex => hex.Position);
            BanditPosition = banditPosition;
        }

        public BoardLayout Layout { get; }
        public IReadOnlyList<BoardHex> Hexes { get; }
        public IReadOnlyList<HarborDefinition> Harbors { get; }
        public AxialCoord BanditPosition { get; }
        public BoardHex this[AxialCoord position] => _hexesByPosition[position];

        public BoardDefinition WithBanditPosition(AxialCoord position) => new BoardDefinition(Layout, Hexes, Harbors, position, false);
    }
}
