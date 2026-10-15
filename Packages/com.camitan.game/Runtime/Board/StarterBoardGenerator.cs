using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;

namespace Camitan.Game.Board
{
    public sealed class StarterBoardGenerator : IBoardGenerator
    {
        private static readonly Terrain[] Terrains =
        {
            Terrain.Fields, Terrain.Pasture, Terrain.Forest,
            Terrain.Forest, Terrain.Hills, Terrain.Mountains, Terrain.Fields,
            Terrain.Hills, Terrain.Pasture, Terrain.Desert, Terrain.Forest, Terrain.Pasture,
            Terrain.Fields, Terrain.Forest, Terrain.Hills, Terrain.Mountains,
            Terrain.Mountains, Terrain.Fields, Terrain.Pasture
        };

        private static readonly int?[] NumberTokens =
        {
            5, 2, 6,
            9, 3, 8, 10,
            11, 4, null, 5, 9,
            4, 3, 11, 12,
            10, 8, 6
        };

        private static readonly HarborDefinition[] StarterHarbors =
        {
            new HarborDefinition(default, HarborType.Generic, null),
            new HarborDefinition(default, HarborType.Specific, ResourceType.Wood),
            new HarborDefinition(default, HarborType.Generic, null),
            new HarborDefinition(default, HarborType.Specific, ResourceType.Brick),
            new HarborDefinition(default, HarborType.Specific, ResourceType.Wool),
            new HarborDefinition(default, HarborType.Generic, null),
            new HarborDefinition(default, HarborType.Specific, ResourceType.Grain),
            new HarborDefinition(default, HarborType.Generic, null),
            new HarborDefinition(default, HarborType.Specific, ResourceType.Ore)
        };

        public BoardDefinition Generate(BoardLayout layout, ulong seed)
        {
            BoardGeneratorValidation.ValidateStandardLayout(layout, requireStandardShape: true);
            var hexes = new List<BoardHex>(layout.HexPositions.Count);
            for (var index = 0; index < layout.HexPositions.Count; index++)
                hexes.Add(new BoardHex(layout.HexPositions[index], Terrains[index], NumberTokens[index]));

            var harbors = new List<HarborDefinition>(layout.HarborSlots.Count);
            for (var index = 0; index < layout.HarborSlots.Count; index++)
                harbors.Add(new HarborDefinition(layout.HarborSlots[index], StarterHarbors[index].Type, StarterHarbors[index].Resource));

            var desert = hexes.Single(hex => hex.Terrain == Terrain.Desert);
            return new BoardDefinition(layout, hexes, harbors, desert.Position);
        }
    }
}
