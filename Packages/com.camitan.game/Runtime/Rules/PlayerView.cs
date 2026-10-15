using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    /// <summary>Public information about a player; private resource types are deliberately absent.</summary>
    public sealed class PublicPlayerView
    {
        public PublicPlayerView(PlayerId id, IEnumerable<BoardVertexId> settlements, IEnumerable<BoardEdgeId> roads, int handSize,
            IEnumerable<BoardVertexId>? cities = null, int publicVictoryPoints = 0, int longestRoadLength = 0, int playedKnightCount = 0)
        {
            Id = id;
            Settlements = Array.AsReadOnly(settlements.ToArray());
            Cities = Array.AsReadOnly((cities ?? Array.Empty<BoardVertexId>()).ToArray());
            Roads = Array.AsReadOnly(roads.ToArray());
            HandSize = handSize;
            PublicVictoryPoints = publicVictoryPoints;
            LongestRoadLength = longestRoadLength;
            PlayedKnightCount = playedKnightCount;
        }

        public PlayerId Id { get; }
        public IReadOnlyList<BoardVertexId> Settlements { get; }
        public IReadOnlyList<BoardVertexId> Cities { get; }
        public IReadOnlyList<BoardEdgeId> Roads { get; }
        public int HandSize { get; }
        public int PublicVictoryPoints { get; }
        public int LongestRoadLength { get; }
        public int PlayedKnightCount { get; }
    }

    /// <summary>A read-only, seat-scoped projection of the current game state.</summary>
    public sealed class PlayerView
    {
        public PlayerView(
            PlayerId viewer,
            BoardDefinition board,
            GamePhase phase,
            PlayerId currentPlayerId,
            PlayerId activePlayerId,
            int setupRound,
            int setupSeatIndex,
            IEnumerable<PublicPlayerView> players,
            IReadOnlyDictionary<ResourceType, int> ownResources,
            IReadOnlyDictionary<ResourceType, int> bankCards,
            DomesticTradeOffer? pendingDomesticTrade = null,
            AxialCoord banditPosition = default,
            PlayerId? longestRoadHolder = null,
            PlayerId? largestArmyHolder = null,
            PlayerId? winner = null,
            int victoryPoints = 0)
        {
            Viewer = viewer;
            Board = board;
            Phase = phase;
            CurrentPlayerId = currentPlayerId;
            ActivePlayerId = activePlayerId;
            SetupRound = setupRound;
            SetupSeatIndex = setupSeatIndex;
            Players = Array.AsReadOnly(players.ToArray());
            OwnResources = new ReadOnlyDictionary<ResourceType, int>(new Dictionary<ResourceType, int>(ownResources));
            BankCards = new ReadOnlyDictionary<ResourceType, int>(new Dictionary<ResourceType, int>(bankCards));
            PendingDomesticTrade = pendingDomesticTrade;
            BanditPosition = banditPosition;
            LongestRoadHolder = longestRoadHolder;
            LargestArmyHolder = largestArmyHolder;
            Winner = winner;
            VictoryPoints = victoryPoints;
        }

        public PlayerId Viewer { get; }
        public BoardDefinition Board { get; }
        public GamePhase Phase { get; }
        public PlayerId CurrentPlayerId { get; }
        public PlayerId ActivePlayerId { get; }
        public int SetupRound { get; }
        public int SetupSeatIndex { get; }
        public IReadOnlyList<PublicPlayerView> Players { get; }
        public IReadOnlyDictionary<ResourceType, int> OwnResources { get; }
        public IReadOnlyDictionary<ResourceType, int> BankCards { get; }
        public DomesticTradeOffer? PendingDomesticTrade { get; }
        public AxialCoord BanditPosition { get; }
        public PlayerId? LongestRoadHolder { get; }
        public PlayerId? LargestArmyHolder { get; }
        public PlayerId? Winner { get; }
        public int VictoryPoints { get; }
    }
}
