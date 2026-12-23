using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Bots
{
    /// <summary>Board adjacency reused between decisions on the same layout.</summary>
    internal sealed class BotMap
    {
        private static readonly IReadOnlyList<BoardEdge> NoEdges = Array.Empty<BoardEdge>();
        private readonly Dictionary<BoardVertexId, List<BoardEdge>> _edgesByVertex = new Dictionary<BoardVertexId, List<BoardEdge>>();
        private readonly Dictionary<BoardEdgeId, BoardEdge> _edgesById;

        internal BotMap(BoardLayout layout)
        {
            Layout = layout;
            var topology = BoardTopology.Derive(layout);
            Vertices = topology.Vertices;
            _edgesById = topology.Edges.ToDictionary(edge => edge.Id);
            foreach (var edge in topology.Edges)
            {
                Attach(edge.FirstVertex, edge);
                Attach(edge.SecondVertex, edge);
            }
        }

        internal BoardLayout Layout { get; }
        internal IReadOnlyList<BoardVertexId> Vertices { get; }
        internal IReadOnlyList<BoardEdge> EdgesAt(BoardVertexId vertex) => _edgesByVertex.TryGetValue(vertex, out var edges) ? edges : NoEdges;
        internal bool TryGetEdge(BoardEdgeId id, out BoardEdge edge) => _edgesById.TryGetValue(id, out edge);
        internal static BoardVertexId OtherEnd(BoardEdge edge, BoardVertexId vertex) => edge.FirstVertex == vertex ? edge.SecondVertex : edge.FirstVertex;

        private void Attach(BoardVertexId vertex, BoardEdge edge)
        {
            if (!_edgesByVertex.TryGetValue(vertex, out var edges)) _edgesByVertex.Add(vertex, edges = new List<BoardEdge>());
            edges.Add(edge);
        }
    }

    /// <summary>Purchases to save for; ties between equally good goals go to the earlier one.</summary>
    internal enum BotGoal { Town, Village, DevelopmentCard, Road }

    /// <summary>
    /// What one seat can conclude from its <see cref="PlayerView"/>: the purchase it is saving for, which cards that
    /// purchase needs, open village spots, road prospects, and how dangerous each rival is.
    /// </summary>
    internal sealed class BotSituation
    {
        private const int MaximumWaitPerCard = 14;
        private const int RoadLookahead = 2;
        internal static readonly ResourceType[] Resources = (ResourceType[])Enum.GetValues(typeof(ResourceType));

        private readonly PlayerView _view;
        private readonly BotMap _map;
        private readonly BotPersonality _personality;
        private readonly HashSet<BoardVertexId> _buildings;
        private readonly HashSet<BoardVertexId> _rivalBuildings;
        private readonly HashSet<BoardEdgeId> _roads;
        private readonly HashSet<BoardVertexId> _network = new HashSet<BoardVertexId>();
        private readonly Dictionary<PlayerId, int[]> _production;
        private readonly int[] _bankRatios;

        internal BotSituation(PlayerView view, BotMap map, BotPersonality personality)
        {
            _view = view;
            _map = map;
            _personality = personality;
            Own = view.Players.FirstOrDefault(player => player.Id == view.Viewer) ??
                new PublicPlayerView(view.Viewer, Array.Empty<BoardVertexId>(), Array.Empty<BoardEdgeId>(), view.OwnResources.Values.Sum());
            Rivals = view.Players.Where(player => player.Id != view.Viewer).ToArray();
            _buildings = new HashSet<BoardVertexId>(view.Players.SelectMany(player => player.Settlements.Concat(player.Cities)));
            _rivalBuildings = new HashSet<BoardVertexId>(Rivals.SelectMany(player => player.Settlements.Concat(player.Cities)));
            _roads = new HashSet<BoardEdgeId>(view.Players.SelectMany(player => player.Roads));
            foreach (var building in Own.Settlements.Concat(Own.Cities)) _network.Add(building);
            foreach (var road in Own.Roads)
            {
                if (!map.TryGetEdge(road, out var edge)) continue;
                _network.Add(edge.FirstVertex);
                _network.Add(edge.SecondVertex);
            }
            _production = view.Players.ToDictionary(player => player.Id, ProductionOf);
            _production[Own.Id] = ProductionOf(Own);
            _bankRatios = BankRatios();
            HandSize = view.OwnResources.Values.Sum();
            HasOpenSpot = Own.Settlements.Count < view.Rules.SettlementPieceSupply &&
                _network.Any(vertex => IsOpen(vertex) && TouchesOwnRoad(vertex));
            (Goal, GoalCost) = ChooseGoal();
        }

        internal PublicPlayerView Own { get; }
        internal IReadOnlyList<PublicPlayerView> Rivals { get; }
        internal BotGoal Goal { get; }
        internal ResourceCost GoalCost { get; }
        internal int HandSize { get; }
        internal bool HasOpenSpot { get; }
        /// <summary>Hands above the discard threshold are at risk, so spending beats saving.</summary>
        internal bool RisksDiscard => HandSize > _view.Rules.DiscardThreshold;

        internal int Count(ResourceType resource) => _view.OwnResources.TryGetValue(resource, out var amount) ? amount : 0;
        internal int BankRatio(ResourceType give) => _bankRatios[(int)give];

        /// <summary>Cards still missing for the goal after a hand change (positive gains, negative payments).</summary>
        internal int Missing(Func<ResourceType, int>? change = null) => MissingFor(GoalCost, change);

        /// <summary>True when giving <paramref name="amount"/> cards leaves everything the goal needs.</summary>
        internal bool IsSurplus(ResourceType resource, int amount) => Count(resource) - amount >= GoalCost[resource];

        /// <summary>True when paying <paramref name="cost"/> would push the goal further away.</summary>
        internal bool Delays(ResourceCost cost) => Missing(resource => -cost[resource]) > Missing();

        internal int VictoryPointsOf(PlayerId player) => _view.Players.FirstOrDefault(entry => entry.Id == player)?.PublicVictoryPoints ?? 0;

        /// <summary>Trading with a player this close to the target only helps them win.</summary>
        internal bool IsAboutToWin(PlayerId player) => VictoryPointsOf(player) >= _view.Rules.VictoryPointTarget - 2;

        /// <summary>Expected cards of a resource in a rival's hand, from public production and hand size (rounded).</summary>
        internal int ExpectedCards(PublicPlayerView rival, ResourceType resource)
        {
            var production = _production[rival.Id];
            var total = production.Sum();
            return total == 0 ? 0 : (2 * rival.HandSize * production[(int)resource] + total) / (2 * total);
        }

        internal int ProductionOf(PlayerId player, ResourceType resource) =>
            _production.TryGetValue(player, out var production) ? production[(int)resource] : 0;

        internal int PipsAt(AxialCoord position)
        {
            if (!_view.Board.Layout.Contains(position)) return 0;
            var token = _view.Board[position].NumberToken;
            return token.HasValue ? 6 - Math.Abs(7 - token.Value) : 0;
        }

        internal int PipsAt(BoardVertexId vertex) => PipsAt(vertex.A) + PipsAt(vertex.B) + PipsAt(vertex.C);

        /// <summary>Long-term worth of a village on a vertex: production, resources the seat still lacks, and harbors.</summary>
        internal int VertexValue(BoardVertexId vertex)
        {
            var value = 0;
            var seen = new HashSet<ResourceType>();
            foreach (var position in HexesOf(vertex))
            {
                var pips = PipsAt(position);
                if (pips == 0) continue;
                var resource = ResourceOf(_view.Board[position].Terrain);
                value += pips * 10;
                if (seen.Add(resource)) value += ProductionOf(Own.Id, resource) == 0 ? 20 : 5;
            }
            foreach (var harbor in _view.Board.Harbors)
            {
                if (!Touches(vertex, harbor.Slot)) continue;
                var useful = harbor.Type == HarborType.Generic || ProductionOf(Own.Id, harbor.Resource!.Value) > 0;
                value += (useful ? 20 : 8) * (_personality == BotPersonality.Merchant ? 3 : 2) / 2;
            }
            return value;
        }

        /// <summary>Best new village spot a road opens up, discounted by the further roads needed; 0 when it leads nowhere.</summary>
        internal int RoadProspect(BoardEdgeId road)
        {
            if (Own.Settlements.Count >= _view.Rules.SettlementPieceSupply || !_map.TryGetEdge(road, out var edge)) return 0;
            var best = 0;
            foreach (var end in new[] { edge.FirstVertex, edge.SecondVertex })
                if (!_network.Contains(end)) best = Math.Max(best, ProspectFrom(end, road));
            return best;
        }

        /// <summary>Length of the seat's longest road once <paramref name="road"/> is built.</summary>
        internal int LongestRoadWith(BoardEdgeId road)
        {
            var own = new HashSet<BoardEdgeId>(Own.Roads) { road };
            var best = 0;
            foreach (var start in own.Where(id => _map.TryGetEdge(id, out _)).SelectMany(EndsOf).Distinct())
                Extend(start, own, new HashSet<BoardEdgeId>(), ref best);
            return best;
        }

        /// <summary>True when a road of this length takes the longest-road award.</summary>
        internal bool TakesLongestRoad(int length) => _view.LongestRoadHolder != Own.Id && length >= _view.Rules.LongestRoadMinimum &&
            length > Rivals.Select(rival => rival.LongestRoadLength).DefaultIfEmpty(0).Max();

        internal static IEnumerable<AxialCoord> HexesOf(BoardVertexId vertex)
        {
            yield return vertex.A;
            yield return vertex.B;
            yield return vertex.C;
        }

        internal static bool Touches(BoardVertexId vertex, AxialCoord hex) => vertex.A == hex || vertex.B == hex || vertex.C == hex;

        private static bool Touches(BoardVertexId vertex, BoardEdgeId edge) => Touches(vertex, edge.A) && Touches(vertex, edge.B);

        private IEnumerable<BoardVertexId> EndsOf(BoardEdgeId road)
        {
            _map.TryGetEdge(road, out var edge);
            return new[] { edge.FirstVertex, edge.SecondVertex };
        }

        private void Extend(BoardVertexId vertex, HashSet<BoardEdgeId> own, HashSet<BoardEdgeId> used, ref int best)
        {
            best = Math.Max(best, used.Count);
            if (used.Count > 0 && _rivalBuildings.Contains(vertex)) return;
            foreach (var edge in _map.EdgesAt(vertex))
            {
                if (!own.Contains(edge.Id) || !used.Add(edge.Id)) continue;
                Extend(BotMap.OtherEnd(edge, vertex), own, used, ref best);
                used.Remove(edge.Id);
            }
        }

        private int ProspectFrom(BoardVertexId start, BoardEdgeId firstRoad)
        {
            var best = 0;
            var visited = new HashSet<BoardVertexId> { start };
            var frontier = new List<BoardVertexId> { start };
            for (var depth = 0; depth <= RoadLookahead; depth++)
            {
                var next = new List<BoardVertexId>();
                foreach (var vertex in frontier)
                {
                    if (IsOpen(vertex) && !_network.Contains(vertex)) best = Math.Max(best, VertexValue(vertex) / (depth + 1));
                    if (_rivalBuildings.Contains(vertex)) continue;
                    foreach (var edge in _map.EdgesAt(vertex))
                    {
                        if (edge.Id == firstRoad || _roads.Contains(edge.Id)) continue;
                        var other = BotMap.OtherEnd(edge, vertex);
                        if (visited.Add(other)) next.Add(other);
                    }
                }
                frontier = next;
            }
            return best;
        }

        private bool IsOpen(BoardVertexId vertex) => !_buildings.Contains(vertex) &&
            _map.EdgesAt(vertex).All(edge => !_buildings.Contains(BotMap.OtherEnd(edge, vertex)));

        private bool TouchesOwnRoad(BoardVertexId vertex) => _map.EdgesAt(vertex).Any(edge => Own.Roads.Contains(edge.Id));

        private int[] ProductionOf(PublicPlayerView player)
        {
            var production = new int[Resources.Length];
            foreach (var (vertex, yield) in player.Settlements.Select(vertex => (vertex, 1)).Concat(player.Cities.Select(vertex => (vertex, 2))))
                foreach (var position in HexesOf(vertex))
                {
                    var pips = PipsAt(position);
                    if (pips > 0) production[(int)ResourceOf(_view.Board[position].Terrain)] += pips * yield;
                }
            return production;
        }

        private int[] BankRatios()
        {
            var ratios = Enumerable.Repeat(4, Resources.Length).ToArray();
            var buildings = Own.Settlements.Concat(Own.Cities).ToArray();
            foreach (var harbor in _view.Board.Harbors.Where(harbor => buildings.Any(vertex => Touches(vertex, harbor.Slot))))
            {
                if (harbor.Type == HarborType.Specific) ratios[(int)harbor.Resource!.Value] = 2;
                else
                    for (var index = 0; index < ratios.Length; index++) ratios[index] = Math.Min(ratios[index], 3);
            }
            return ratios;
        }

        private (BotGoal, ResourceCost) ChooseGoal()
        {
            var rules = _view.Rules;
            var builder = _personality == BotPersonality.Builder ? 2 : 0;
            var options = new List<(BotGoal Goal, ResourceCost Cost, int Worth)>
            {
                (BotGoal.DevelopmentCard, rules.DevelopmentCardCost, 7)
            };
            if (Own.Settlements.Count > 0 && Own.Cities.Count < rules.CityPieceSupply) options.Add((BotGoal.Town, rules.CityCost, 12));
            if (HasOpenSpot) options.Add((BotGoal.Village, rules.SettlementCost, 13 + builder));
            else if (Own.Roads.Count < rules.RoadPieceSupply && HasRoadProspect()) options.Add((BotGoal.Road, rules.RoadCost, 7 + builder));
            var best = options.OrderByDescending(option => option.Worth * 1000 / (10 + Wait(option.Cost))).ThenBy(option => option.Goal).First();
            return (best.Goal, best.Cost);
        }

        private bool HasRoadProspect() => _network.Where(vertex => !_rivalBuildings.Contains(vertex))
            .SelectMany(_map.EdgesAt).Any(edge => !_roads.Contains(edge.Id) && RoadProspect(edge.Id) > 0);

        /// <summary>Rough number of turns until the missing cards of a purchase are produced.</summary>
        private int Wait(ResourceCost cost) => Resources.Sum(resource =>
            Math.Max(0, cost[resource] - Count(resource)) * Math.Min(MaximumWaitPerCard, 36 / Math.Max(1, ProductionOf(Own.Id, resource))));

        private int MissingFor(ResourceCost cost, Func<ResourceType, int>? change) => Resources.Sum(resource =>
            Math.Max(0, cost[resource] - Count(resource) - (change?.Invoke(resource) ?? 0)));

        private static ResourceType ResourceOf(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Forest: return ResourceType.Wood;
                case Terrain.Pasture: return ResourceType.Wool;
                case Terrain.Fields: return ResourceType.Grain;
                case Terrain.Hills: return ResourceType.Brick;
                case Terrain.Mountains: return ResourceType.Ore;
                default: throw new ArgumentOutOfRangeException(nameof(terrain));
            }
        }
    }
}
