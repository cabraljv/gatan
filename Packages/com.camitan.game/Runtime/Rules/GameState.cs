using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    public enum GamePhase { Setup, AwaitingRoll, Main, Discarding, AwaitingBanditMove, AwaitingTradeResponse, PlayingRoadBuilding, GameOver, ChoosingTradePartner }

    public sealed class PlayerState
    {
        private readonly List<BoardVertexId> _settlements = new List<BoardVertexId>();
        private readonly List<BoardVertexId> _cities = new List<BoardVertexId>();
        private readonly List<BoardEdgeId> _roads = new List<BoardEdgeId>();
        private readonly List<(DevelopmentCardType Type, int BoughtOnTurn)> _developmentCards = new List<(DevelopmentCardType, int)>();
        private readonly Dictionary<ResourceType, int> _resources = new Dictionary<ResourceType, int>();
        private readonly ReadOnlyDictionary<ResourceType, int> _resourcesView;
        private readonly int _roadPieceSupply;
        private readonly int _settlementPieceSupply;
        private readonly int _cityPieceSupply;
        internal int PlayedKnights { get; private set; }

        internal PlayerState(PlayerId id, RulesConfig rulesConfig)
        {
            Id = id;
            _roadPieceSupply = rulesConfig.RoadPieceSupply;
            _settlementPieceSupply = rulesConfig.SettlementPieceSupply;
            _cityPieceSupply = rulesConfig.CityPieceSupply;
            foreach (var resource in GameResources.All) _resources.Add(resource, 0);
            _resourcesView = new ReadOnlyDictionary<ResourceType, int>(_resources);
        }

        private PlayerState(PlayerState source) : this(source.Id, new RulesConfig(
            roadPieceSupply: source._roadPieceSupply,
            settlementPieceSupply: source._settlementPieceSupply,
            cityPieceSupply: source._cityPieceSupply))
        {
            _settlements.AddRange(source._settlements);
            _cities.AddRange(source._cities);
            PlayedKnights = source.PlayedKnights;
            _roads.AddRange(source._roads);
            _developmentCards.AddRange(source._developmentCards);
            foreach (var resource in GameResources.All) _resources[resource] = source._resources[resource];
        }

        public PlayerId Id { get; }
        public IReadOnlyList<BoardVertexId> Settlements => _settlements.AsReadOnly();
        public IReadOnlyList<BoardVertexId> Cities => _cities.AsReadOnly();
        public IReadOnlyList<BoardEdgeId> Roads => _roads.AsReadOnly();
        public IReadOnlyList<DevelopmentCardType> DevelopmentCards => Array.AsReadOnly(_developmentCards.Select(card => card.Type).ToArray());
        public int HiddenVictoryPointCards => _developmentCards.Count(card => card.Type == DevelopmentCardType.VictoryPoint);
        public int SettlementsRemaining => _settlementPieceSupply - _settlements.Count;
        public int CitiesRemaining => _cityPieceSupply - _cities.Count;
        public int RoadsRemaining => _roadPieceSupply - _roads.Count;
        public IReadOnlyDictionary<ResourceType, int> Resources => _resourcesView;
        public int GetResourceCount(ResourceType resource) => _resources[resource];

        /// <summary>Unplayed development cards bought on <paramref name="turn"/>; they cannot be played until a later turn.</summary>
        public IReadOnlyList<DevelopmentCardType> GetDevelopmentCardsBoughtOnTurn(int turn) =>
            Array.AsReadOnly(_developmentCards.Where(card => card.BoughtOnTurn == turn).Select(card => card.Type).ToArray());

        internal void AddSettlement(BoardVertexId vertex) => _settlements.Add(vertex);
        internal void UpgradeToCity(BoardVertexId vertex) { _settlements.Remove(vertex); _cities.Add(vertex); }
        internal void AddRoad(BoardEdgeId edge) => _roads.Add(edge);
        internal void AddDevelopmentCard(DevelopmentCardType card, int turn) => _developmentCards.Add((card, turn));
        internal void RecordKnightPlayed() => PlayedKnights++;
        internal bool HasPlayableDevelopmentCard(DevelopmentCardType card, int turn) =>
            card != DevelopmentCardType.VictoryPoint && _developmentCards.Any(holding => holding.Type == card && holding.BoughtOnTurn < turn);
        internal bool ConsumeDevelopmentCard(DevelopmentCardType card, int turn)
        {
            var index = _developmentCards.FindIndex(holding => holding.Type == card && holding.BoughtOnTurn < turn);
            if (index < 0) return false;
            _developmentCards.RemoveAt(index);
            return true;
        }
        internal void RemoveResource(ResourceType resource, int amount) => _resources[resource] -= amount;
        internal void AddResource(ResourceType resource, int amount) => _resources[resource] += amount;
        internal PlayerState Clone() => new PlayerState(this);
    }

    public sealed class GameState
    {
        private readonly Dictionary<PlayerId, PlayerState> _playersById;
        private readonly Dictionary<ResourceType, int> _bankCards = new Dictionary<ResourceType, int>();
        private readonly Dictionary<DevelopmentCardType, int> _developmentDeck = new Dictionary<DevelopmentCardType, int>();
        private readonly Queue<PlayerId> _pendingDiscards = new Queue<PlayerId>();
        private readonly ReadOnlyDictionary<ResourceType, int> _bankCardsView;
        private int _longestRoadHolderLength;

        internal GameState(BoardDefinition board, RulesConfig rulesConfig, IReadOnlyList<PlayerId> seatOrder)
        {
            Board = board;
            RulesConfig = rulesConfig;
            SeatOrder = Array.AsReadOnly(seatOrder.ToArray());
            Players = Array.AsReadOnly(seatOrder.OrderBy(id => id).Select(id => new PlayerState(id, rulesConfig)).ToArray());
            _playersById = Players.ToDictionary(player => player.Id);
            foreach (var resource in GameResources.All) _bankCards.Add(resource, rulesConfig.BankCardsPerResource);
            InitializeDevelopmentDeck();
            _bankCardsView = new ReadOnlyDictionary<ResourceType, int>(_bankCards);
            Topology = BoardTopology.Derive(board.Layout);
            Phase = GamePhase.Setup;
            BanditReturnPhase = GamePhase.Main;
            SetupRound = 0;
            SetupSeatIndex = 0;
            ActivePlayerId = SeatOrder[0];
        }

        private GameState(GameState source)
        {
            Board = source.Board;
            RulesConfig = source.RulesConfig;
            SeatOrder = Array.AsReadOnly(source.SeatOrder.ToArray());
            Players = Array.AsReadOnly(source.Players.Select(player => player.Clone()).ToArray());
            _playersById = Players.ToDictionary(player => player.Id);
            foreach (var resource in GameResources.All) _bankCards.Add(resource, source._bankCards[resource]);
            foreach (var card in GameResources.DevelopmentCardTypes) _developmentDeck.Add(card, source._developmentDeck[card]);
            _bankCardsView = new ReadOnlyDictionary<ResourceType, int>(_bankCards);
            Topology = source.Topology;
            Phase = source.Phase;
            BanditReturnPhase = source.BanditReturnPhase;
            RoadBuildingReturnPhase = source.RoadBuildingReturnPhase;
            RoadBuildingRemaining = source.RoadBuildingRemaining;
            RoadBuildingPlaced = source.RoadBuildingPlaced;
            foreach (var player in source._pendingDiscards) _pendingDiscards.Enqueue(player);
            RequiredDiscardAmount = source.RequiredDiscardAmount;
            TurnNumber = source.TurnNumber;
            HasPlayedDevelopmentCard = source.HasPlayedDevelopmentCard;
            LongestRoadHolder = source.LongestRoadHolder;
            _longestRoadHolderLength = source._longestRoadHolderLength;
            LargestArmyHolder = source.LargestArmyHolder;
            Winner = source.Winner;
            SetupRound = source.SetupRound;
            SetupSeatIndex = source.SetupSeatIndex;
            ActivePlayerId = source.ActivePlayerId;
            PendingSetupVertex = source.PendingSetupVertex;
            HasPendingSetupVertex = source.HasPendingSetupVertex;
            PendingDomesticTrade = source.PendingDomesticTrade;
            PendingOpenTrade = source.PendingOpenTrade;
        }

        public BoardDefinition Board { get; private set; }
        public RulesConfig RulesConfig { get; }
        public BoardTopology Topology { get; }
        public IReadOnlyList<PlayerId> SeatOrder { get; }
        public IReadOnlyList<PlayerState> Players { get; }
        public IReadOnlyDictionary<ResourceType, int> BankCards => _bankCardsView;
        public int DevelopmentCardsRemaining => _developmentDeck.Values.Sum();
        public int TurnNumber { get; private set; }
        public bool HasPlayedDevelopmentCard { get; private set; }
        public PlayerId? LongestRoadHolder { get; private set; }
        public PlayerId? LargestArmyHolder { get; private set; }
        public PlayerId? Winner { get; private set; }
        public int PlayedKnightCount => Players.Sum(player => player.PlayedKnights);
        public GamePhase BanditReturnPhase { get; private set; }
        public GamePhase RoadBuildingReturnPhase { get; private set; }
        public int RoadBuildingRemaining { get; private set; }
        public int RoadBuildingPlaced { get; private set; }
        public PlayerId CurrentDiscardPlayer => _pendingDiscards.Peek();
        public int RequiredDiscardAmount { get; private set; }
        public GamePhase Phase { get; private set; }
        public bool IsSetupComplete => Phase != GamePhase.Setup;
        public int SetupRound { get; private set; }
        public int SetupSeatIndex { get; private set; }
        public PlayerId ActivePlayerId { get; private set; }
        public PlayerId CurrentSetupPlayer => SeatOrder[SetupRound == 0 ? SetupSeatIndex : SeatOrder.Count - 1 - SetupSeatIndex];
        public BoardVertexId PendingSetupVertex { get; private set; }
        public bool HasPendingSetupVertex { get; private set; }
        public DomesticTradeOffer? PendingDomesticTrade { get; private set; }
        public OpenTradeOffer? PendingOpenTrade { get; private set; }

        public PlayerState GetPlayer(PlayerId id) => _playersById[id];
        internal GameState Clone() => new GameState(this);
        internal void SetPendingSetupVertex(BoardVertexId vertex) { PendingSetupVertex = vertex; HasPendingSetupVertex = true; }
        internal void ClearPendingSetupVertex() { PendingSetupVertex = default; HasPendingSetupVertex = false; }
        internal void SetSetupPosition(int round, int seatIndex) { SetupRound = round; SetupSeatIndex = seatIndex; }
        internal void CompleteSetup() { Phase = GamePhase.AwaitingRoll; ActivePlayerId = SeatOrder[0]; }
        internal void EnterMainPhase() => Phase = GamePhase.Main;
        internal void EndTurn(PlayerId nextPlayer)
        { ActivePlayerId = nextPlayer; Phase = GamePhase.AwaitingRoll; TurnNumber++; HasPlayedDevelopmentCard = false; }
        internal void AddSettlement(PlayerId player, BoardVertexId vertex) { _playersById[player].AddSettlement(vertex); RecomputeAwards(); }
        internal void UpgradeToCity(PlayerId player, BoardVertexId vertex) { _playersById[player].UpgradeToCity(vertex); RecomputeAwards(); }
        internal void AddRoad(PlayerId player, BoardEdgeId edge) { _playersById[player].AddRoad(edge); RecomputeAwards(); }
        internal void AddDevelopmentCard(PlayerId player, DevelopmentCardType card) => _playersById[player].AddDevelopmentCard(card, TurnNumber);
        internal void AddDevelopmentCard(PlayerId player, DevelopmentCardType card, int boughtOnTurn) => _playersById[player].AddDevelopmentCard(card, boughtOnTurn);
        internal bool HasPlayableDevelopmentCard(PlayerId player, DevelopmentCardType card) => _playersById[player].HasPlayableDevelopmentCard(card, TurnNumber);
        internal bool ConsumeDevelopmentCard(PlayerId player, DevelopmentCardType card) => _playersById[player].ConsumeDevelopmentCard(card, TurnNumber);
        internal void MarkDevelopmentCardPlayed() => HasPlayedDevelopmentCard = true;
        internal void RecordKnightPlayed(PlayerId player) { _playersById[player].RecordKnightPlayed(); RecomputeAwards(); }
        /// <summary>The player's unplayed development cards bought during the current turn.</summary>
        public IReadOnlyList<DevelopmentCardType> GetNewDevelopmentCards(PlayerId player) => _playersById[player].GetDevelopmentCardsBoughtOnTurn(TurnNumber);
        public int GetPlayedKnightCount(PlayerId player) => _playersById[player].PlayedKnights;
        public int GetLongestRoadLength(PlayerId player) => LongestRoadLength(player);
        public int GetVictoryPoints(PlayerId player)
        {
            var state = _playersById[player];
            return state.Settlements.Count + 2 * state.Cities.Count + state.HiddenVictoryPointCards +
                (LongestRoadHolder == player ? RulesConfig.SpecialCardVictoryPoints : 0) +
                (LargestArmyHolder == player ? RulesConfig.SpecialCardVictoryPoints : 0);
        }
        internal void SetWinner(PlayerId? player) { Winner = player; if (player.HasValue) Phase = GamePhase.GameOver; }
        internal void BeginRoadBuilding(GamePhase returnPhase)
        { RoadBuildingReturnPhase = returnPhase; RoadBuildingRemaining = 2; RoadBuildingPlaced = 0; Phase = GamePhase.PlayingRoadBuilding; }
        internal void RoadBuildingRoadPlaced() { RoadBuildingRemaining--; RoadBuildingPlaced++; }
        internal void FinishRoadBuilding() => Phase = RoadBuildingReturnPhase;
        internal int DevelopmentCardCount(DevelopmentCardType card) => _developmentDeck[card];
        internal void RemoveDevelopmentCard(DevelopmentCardType card) => _developmentDeck[card]--;
        internal void AddResource(PlayerId player, ResourceType resource, int amount) => _playersById[player].AddResource(resource, amount);
        internal void RemoveResource(PlayerId player, ResourceType resource, int amount) => _playersById[player].RemoveResource(resource, amount);
        internal void AddToBank(ResourceType resource, int amount) => _bankCards[resource] += amount;
        internal void RemoveFromBank(ResourceType resource, int amount) => _bankCards[resource] -= amount;
        internal void BeginSevenResolution(IEnumerable<PlayerId> players)
        {
            _pendingDiscards.Clear();
            foreach (var player in players) _pendingDiscards.Enqueue(player);
            Phase = _pendingDiscards.Count > 0 ? GamePhase.Discarding : GamePhase.AwaitingBanditMove;
            // A knight played before rolling leaves AwaitingRoll here; after a seven the turn always continues.
            BanditReturnPhase = GamePhase.Main;
        }
        internal void SetRequiredDiscardAmount(int amount) => RequiredDiscardAmount = amount;
        internal void CompleteDiscard()
        {
            _pendingDiscards.Dequeue();
            Phase = _pendingDiscards.Count > 0 ? GamePhase.Discarding : GamePhase.AwaitingBanditMove;
            RequiredDiscardAmount = 0;
        }
        internal void BeginBanditMove(GamePhase returnPhase)
        { BanditReturnPhase = returnPhase; Phase = GamePhase.AwaitingBanditMove; }
        internal void MoveBandit(AxialCoord target)
        {
            Board = Board.WithBanditPosition(target);
            Phase = BanditReturnPhase;
        }
        internal void BeginDomesticTrade(DomesticTradeOffer offer)
        { PendingDomesticTrade = offer; Phase = GamePhase.AwaitingTradeResponse; }
        /// <summary>Records an offer to everyone; the proposer chooses once nobody is left to answer.</summary>
        internal void SetOpenTrade(OpenTradeOffer offer)
        {
            PendingOpenTrade = offer;
            Phase = offer.Answers.Any(answer => !answer.Accepted.HasValue) ? GamePhase.AwaitingTradeResponse : GamePhase.ChoosingTradePartner;
        }
        internal void CloseOpenTrade()
        { PendingOpenTrade = null; Phase = GamePhase.Main; }
        internal DomesticTradeOffer CompleteDomesticTrade()
        {
            var offer = PendingDomesticTrade ?? throw new InvalidOperationException("There is no pending domestic trade.");
            PendingDomesticTrade = null;
            Phase = GamePhase.Main;
            return offer;
        }

        private void InitializeDevelopmentDeck()
        {
            foreach (var card in GameResources.DevelopmentCardTypes)
                _developmentDeck.Add(card, RulesConfig.DevelopmentCardCounts[card]);
        }

        internal void RecomputeAwards()
        {
            var lengths = SeatOrder.ToDictionary(player => player, LongestRoadLength);
            var maxLength = lengths.Values.Max();
            var roadLeaders = lengths.Where(pair => pair.Value == maxLength && pair.Value >= RulesConfig.LongestRoadMinimum)
                .Select(pair => pair.Key).ToArray();
            if (LongestRoadHolder.HasValue)
            {
                var incumbentLength = lengths[LongestRoadHolder.Value];
                if (incumbentLength < RulesConfig.LongestRoadMinimum || maxLength > incumbentLength ||
                    (maxLength == incumbentLength && roadLeaders.Length > 1 && incumbentLength < _longestRoadHolderLength))
                    LongestRoadHolder = roadLeaders.Length == 1 ? roadLeaders[0] : (PlayerId?)null;
            }
            else
            {
                LongestRoadHolder = roadLeaders.Length == 1 ? roadLeaders[0] : (PlayerId?)null;
            }
            _longestRoadHolderLength = LongestRoadHolder.HasValue ? lengths[LongestRoadHolder.Value] : 0;

            var armies = SeatOrder.ToDictionary(player => player, player => _playersById[player].PlayedKnights);
            var maxArmy = armies.Values.Max();
            var armyLeaders = armies.Where(pair => pair.Value == maxArmy && pair.Value >= RulesConfig.LargestArmyMinimumKnights)
                .Select(pair => pair.Key).ToArray();
            if (!LargestArmyHolder.HasValue || armies[LargestArmyHolder.Value] < RulesConfig.LargestArmyMinimumKnights ||
                maxArmy > armies[LargestArmyHolder.Value])
                LargestArmyHolder = armyLeaders.Length == 1 ? armyLeaders[0] : (PlayerId?)null;
        }

        private int LongestRoadLength(PlayerId player)
        {
            var roadIds = _playersById[player].Roads;
            if (roadIds.Count == 0) return 0;
            var ownedEdges = Topology.Edges.Where(edge => roadIds.Contains(edge.Id)).ToArray();
            var blocked = Players.Where(owner => owner.Id != player)
                .SelectMany(owner => owner.Settlements.Concat(owner.Cities)).ToArray();
            var used = new bool[ownedEdges.Length];
            var best = 0;
            foreach (var vertex in Topology.Vertices)
                SearchRoad(vertex, ownedEdges, blocked, used, 0, ref best);
            return best;
        }

        private static void SearchRoad(BoardVertexId vertex, IReadOnlyList<BoardEdge> edges,
            IReadOnlyCollection<BoardVertexId> blocked, bool[] used, int length, ref int best)
        {
            if (length > best) best = length;
            if (length > 0 && blocked.Contains(vertex)) return;
            for (var index = 0; index < edges.Count; index++)
            {
                if (used[index]) continue;
                var edge = edges[index];
                BoardVertexId next;
                if (edge.FirstVertex == vertex) next = edge.SecondVertex;
                else if (edge.SecondVertex == vertex) next = edge.FirstVertex;
                else continue;
                used[index] = true;
                SearchRoad(next, edges, blocked, used, length + 1, ref best);
                used[index] = false;
            }
        }
    }

    internal static class GameResources
    {
        internal static readonly ResourceType[] All =
        {
            ResourceType.Wood, ResourceType.Brick, ResourceType.Wool, ResourceType.Grain, ResourceType.Ore
        };

        internal static readonly DevelopmentCardType[] DevelopmentCardTypes =
        {
            DevelopmentCardType.Knight, DevelopmentCardType.VictoryPoint, DevelopmentCardType.RoadBuilding,
            DevelopmentCardType.YearOfPlenty, DevelopmentCardType.Monopoly
        };

        internal static ResourceType FromTerrain(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Forest: return ResourceType.Wood;
                case Terrain.Hills: return ResourceType.Brick;
                case Terrain.Pasture: return ResourceType.Wool;
                case Terrain.Fields: return ResourceType.Grain;
                case Terrain.Mountains: return ResourceType.Ore;
                default: throw new ArgumentOutOfRangeException(nameof(terrain), "Desert terrain produces no resource.");
            }
        }
    }
}
