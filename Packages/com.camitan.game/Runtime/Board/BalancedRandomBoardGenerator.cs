using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Foundation.Randomness;

namespace Camitan.Game.Board
{
    public sealed class BalancedRandomBoardGenerator : IBoardGenerator
    {
        private static readonly Terrain[] TerrainDeck =
        {
            Terrain.Forest, Terrain.Forest, Terrain.Forest, Terrain.Forest,
            Terrain.Pasture, Terrain.Pasture, Terrain.Pasture, Terrain.Pasture,
            Terrain.Fields, Terrain.Fields, Terrain.Fields, Terrain.Fields,
            Terrain.Hills, Terrain.Hills, Terrain.Hills,
            Terrain.Mountains, Terrain.Mountains, Terrain.Mountains,
            Terrain.Desert
        };

        private static readonly int[] NumberDeck = { 2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12 };

        public BoardDefinition Generate(BoardLayout layout, ulong seed)
        {
            BoardGeneratorValidation.ValidateStandardLayout(layout);
            var random = new DeterministicRandom(seed);
            var terrainDeck = (Terrain[])TerrainDeck.Clone();
            var numberDeck = (int[])NumberDeck.Clone();
            Shuffle(terrainDeck, ref random);
            Shuffle(numberDeck, ref random);

            var terrainByPosition = new Dictionary<AxialCoord, Terrain>();
            for (var index = 0; index < layout.HexPositions.Count; index++)
                terrainByPosition.Add(layout.HexPositions[index], terrainDeck[index]);

            var coordinates = layout.HexPositions.Where(position => terrainByPosition[position] != Terrain.Desert).ToArray();
            Shuffle(coordinates, ref random);
            var numberByPosition = new Dictionary<AxialCoord, int>();
            if (!TryAssignNumbers(coordinates, numberDeck.ToList(), layout, numberByPosition))
                throw new InvalidOperationException("Could not assign balanced number tokens to the board layout.");

            var hexes = new List<BoardHex>(layout.HexPositions.Count);
            foreach (var position in layout.HexPositions)
            {
                var terrain = terrainByPosition[position];
                hexes.Add(new BoardHex(position, terrain, terrain == Terrain.Desert ? (int?)null : numberByPosition[position]));
            }

            var harborDeck = CreateHarborDeck(layout.HarborSlots);
            Shuffle(harborDeck, ref random);
            for (var index = 0; index < harborDeck.Count; index++)
                harborDeck[index] = new HarborDefinition(layout.HarborSlots[index], harborDeck[index].Type, harborDeck[index].Resource);

            var desertPosition = terrainByPosition.Single(pair => pair.Value == Terrain.Desert).Key;
            return new BoardDefinition(layout, hexes, harborDeck, desertPosition);
        }

        private static bool TryAssignNumbers(
            AxialCoord[] coordinates,
            List<int> remaining,
            BoardLayout layout,
            Dictionary<AxialCoord, int> assignment)
        {
            if (remaining.Count == 0) return true;

            var selectedPosition = default(AxialCoord);
            List<int>? selectedCandidates = null;
            foreach (var position in coordinates)
            {
                if (assignment.ContainsKey(position)) continue;
                var candidates = DistinctValues(remaining)
                    .Where(number => IsAllowed(position, number, layout, assignment))
                    .ToList();
                if (selectedCandidates == null || candidates.Count < selectedCandidates.Count)
                {
                    selectedPosition = position;
                    selectedCandidates = candidates;
                }
                if (selectedCandidates.Count == 0) return false;
            }

            foreach (var candidate in selectedCandidates!)
            {
                var index = remaining.IndexOf(candidate);
                remaining.RemoveAt(index);
                assignment.Add(selectedPosition, candidate);
                if (TryAssignNumbers(coordinates, remaining, layout, assignment)) return true;
                assignment.Remove(selectedPosition);
                remaining.Insert(index, candidate);
            }
            return false;
        }

        private static IEnumerable<int> DistinctValues(IEnumerable<int> values)
        {
            var seen = new HashSet<int>();
            foreach (var value in values)
                if (seen.Add(value)) yield return value;
        }

        private static bool IsAllowed(AxialCoord position, int number, BoardLayout layout, Dictionary<AxialCoord, int> assignment)
        {
            for (var direction = 0; direction < 6; direction++)
            {
                var neighbor = position.Neighbor(direction);
                if (!layout.Contains(neighbor) || !assignment.TryGetValue(neighbor, out var neighborNumber)) continue;
                if (neighborNumber == number) return false;
                if (IsHighToken(number) && IsHighToken(neighborNumber)) return false;
            }
            return true;
        }

        private static bool IsHighToken(int number) => number == 6 || number == 8;

        private static List<HarborDefinition> CreateHarborDeck(IReadOnlyList<BoardEdgeId> slots)
        {
            var harbors = new List<HarborDefinition>(slots.Count);
            for (var index = 0; index < slots.Count; index++) harbors.Add(new HarborDefinition(slots[index], HarborType.Generic, null));
            if (harbors.Count != 9) throw new ArgumentException("The standard harbor distribution requires exactly nine harbor slots.", nameof(slots));
            harbors[0] = new HarborDefinition(slots[0], HarborType.Specific, ResourceType.Wood);
            harbors[1] = new HarborDefinition(slots[1], HarborType.Specific, ResourceType.Brick);
            harbors[2] = new HarborDefinition(slots[2], HarborType.Specific, ResourceType.Wool);
            harbors[3] = new HarborDefinition(slots[3], HarborType.Specific, ResourceType.Grain);
            harbors[4] = new HarborDefinition(slots[4], HarborType.Specific, ResourceType.Ore);
            return harbors;
        }

        private static void Shuffle<T>(T[] values, ref DeterministicRandom random)
        {
            for (var index = values.Length - 1; index > 0; index--)
            {
                var swapIndex = random.NextInt(index + 1);
                (values[index], values[swapIndex]) = (values[swapIndex], values[index]);
            }
        }

        private static void Shuffle<T>(List<T> values, ref DeterministicRandom random)
        {
            for (var index = values.Count - 1; index > 0; index--)
            {
                var swapIndex = random.NextInt(index + 1);
                (values[index], values[swapIndex]) = (values[swapIndex], values[index]);
            }
        }
    }

    internal static class BoardGeneratorValidation
    {
        internal static void ValidateStandardLayout(BoardLayout layout, bool requireStandardShape = false)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (layout.HexPositions.Count != 19 || layout.HarborSlots.Count != 9)
                throw new ArgumentException("Standard board generators require 19 hex positions and nine harbor slots.", nameof(layout));
            if (requireStandardShape && !layout.HexPositions.SequenceEqual(BoardLayout.StandardPositions))
                throw new ArgumentException("The Starter generator requires the standard board shape.", nameof(layout));
        }
    }
}
