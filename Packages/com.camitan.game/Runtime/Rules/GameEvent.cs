using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    public abstract class GameEvent { }

    public sealed class GameWonEvent : GameEvent
    {
        public GameWonEvent(PlayerId playerId, int victoryPoints, int revealedVictoryPointCards)
        { PlayerId = playerId; VictoryPoints = victoryPoints; RevealedVictoryPointCards = revealedVictoryPointCards; }
        public PlayerId PlayerId { get; }
        public int VictoryPoints { get; }
        public int RevealedVictoryPointCards { get; }
    }

    public sealed class SetupSettlementPlacedEvent : GameEvent
    {
        public SetupSettlementPlacedEvent(PlayerId playerId, BoardVertexId vertex, int setupRound, int seatIndex)
        { PlayerId = playerId; Vertex = vertex; SetupRound = setupRound; SeatIndex = seatIndex; }
        public PlayerId PlayerId { get; }
        public BoardVertexId Vertex { get; }
        public int SetupRound { get; }
        public int SeatIndex { get; }
    }

    public sealed class SetupRoadPlacedEvent : GameEvent
    {
        public SetupRoadPlacedEvent(PlayerId playerId, BoardEdgeId edge, int setupRound, int seatIndex)
        { PlayerId = playerId; Edge = edge; SetupRound = setupRound; SeatIndex = seatIndex; }
        public PlayerId PlayerId { get; }
        public BoardEdgeId Edge { get; }
        public int SetupRound { get; }
        public int SeatIndex { get; }
    }

    public readonly struct ResourceGrant
    {
        public ResourceGrant(ResourceType resource, int amount) { Resource = resource; Amount = amount; }
        public ResourceType Resource { get; }
        public int Amount { get; }
    }

    public sealed class StartingResourcesGrantedEvent : GameEvent
    {
        public StartingResourcesGrantedEvent(PlayerId playerId, IEnumerable<ResourceGrant> grants)
        { PlayerId = playerId; Grants = Array.AsReadOnly(grants.OrderBy(grant => grant.Resource).ToArray()); }
        public PlayerId PlayerId { get; }
        public IReadOnlyList<ResourceGrant> Grants { get; }
    }

    public sealed class SetupCompletedEvent : GameEvent
    {
        public SetupCompletedEvent(PlayerId firstPlayer) => FirstPlayer = firstPlayer;
        public PlayerId FirstPlayer { get; }
    }

    public sealed class DiceRolledEvent : GameEvent
    {
        public DiceRolledEvent(PlayerId playerId, IReadOnlyList<int> dice)
        { PlayerId = playerId; Dice = Array.AsReadOnly(dice.ToArray()); }
        public PlayerId PlayerId { get; }
        public IReadOnlyList<int> Dice { get; }
        public int FirstDie => Dice[0];
        public int SecondDie => Dice[1];
        public int Total => Dice.Sum();
    }

    public readonly struct TileResourceGrant
    {
        public TileResourceGrant(AxialCoord hex, int amount) { Hex = hex; Amount = amount; }
        public AxialCoord Hex { get; }
        public int Amount { get; }
    }

    public sealed class ResourceProducedEvent : GameEvent
    {
        public ResourceProducedEvent(PlayerId playerId, ResourceType resource, int amount, IEnumerable<TileResourceGrant>? sources = null)
        { PlayerId = playerId; Resource = resource; Amount = amount;
          Sources = Array.AsReadOnly((sources ?? Array.Empty<TileResourceGrant>()).ToArray()); }
        public IReadOnlyList<TileResourceGrant> Sources { get; }
        public PlayerId PlayerId { get; }
        public ResourceType Resource { get; }
        public int Amount { get; }
    }

    public sealed class TurnEndedEvent : GameEvent
    {
        public TurnEndedEvent(PlayerId playerId, PlayerId nextPlayer)
        { PlayerId = playerId; NextPlayer = nextPlayer; }
        public PlayerId PlayerId { get; }
        public PlayerId NextPlayer { get; }
    }

    public enum DevelopmentCardType { Knight, VictoryPoint, RoadBuilding, YearOfPlenty, Monopoly }

    public sealed class RoadBuiltEvent : GameEvent
    {
        public RoadBuiltEvent(PlayerId playerId, BoardEdgeId edge) { PlayerId = playerId; Edge = edge; }
        public PlayerId PlayerId { get; }
        public BoardEdgeId Edge { get; }
    }

    public sealed class SettlementBuiltEvent : GameEvent
    {
        public SettlementBuiltEvent(PlayerId playerId, BoardVertexId vertex) { PlayerId = playerId; Vertex = vertex; }
        public PlayerId PlayerId { get; }
        public BoardVertexId Vertex { get; }
    }

    public sealed class CityBuiltEvent : GameEvent
    {
        public CityBuiltEvent(PlayerId playerId, BoardVertexId vertex) { PlayerId = playerId; Vertex = vertex; }
        public PlayerId PlayerId { get; }
        public BoardVertexId Vertex { get; }
    }

    public sealed class DevelopmentCardPurchasedEvent : GameEvent
    {
        public DevelopmentCardPurchasedEvent(PlayerId playerId, DevelopmentCardType? card) { PlayerId = playerId; Card = card; }
        public PlayerId PlayerId { get; }
        /// <summary>The card drawn; null when the event was scoped to a player who may not see it.</summary>
        public DevelopmentCardType? Card { get; }
    }

    public sealed class MaritimeTradeCompletedEvent : GameEvent
    {
        public MaritimeTradeCompletedEvent(PlayerId playerId, ResourceType give, ResourceType receive, int ratio)
        { PlayerId = playerId; Give = give; Receive = receive; Ratio = ratio; }
        public PlayerId PlayerId { get; }
        public ResourceType Give { get; }
        public ResourceType Receive { get; }
        public int Ratio { get; }
    }

    public sealed class ResourcesDiscardedEvent : GameEvent
    {
        public ResourcesDiscardedEvent(PlayerId playerId, IReadOnlyDictionary<ResourceType, int> resources)
        { PlayerId = playerId; Resources = new System.Collections.ObjectModel.ReadOnlyDictionary<ResourceType, int>(
            resources.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value)); }
        public PlayerId PlayerId { get; }
        public IReadOnlyDictionary<ResourceType, int> Resources { get; }
    }

    public sealed class BanditMovedEvent : GameEvent
    {
        public BanditMovedEvent(PlayerId playerId, AxialCoord target) { PlayerId = playerId; Target = target; }
        public PlayerId PlayerId { get; }
        public AxialCoord Target { get; }
    }

    public sealed class ResourceStolenEvent : GameEvent
    {
        public ResourceStolenEvent(PlayerId thief, PlayerId victim, ResourceType? resource)
        { Thief = thief; Victim = victim; Resource = resource; }
        public PlayerId Thief { get; }
        public PlayerId Victim { get; }
        /// <summary>The card taken; null when the event was scoped to a player who may not see it.</summary>
        public ResourceType? Resource { get; }
    }

    public sealed class DevelopmentCardPlayedEvent : GameEvent
    {
        public DevelopmentCardPlayedEvent(PlayerId playerId, DevelopmentCardType card) { PlayerId = playerId; Card = card; }
        public PlayerId PlayerId { get; }
        public DevelopmentCardType Card { get; }
    }

    public sealed class ResourcesTakenEvent : GameEvent
    {
        public ResourcesTakenEvent(PlayerId playerId, IEnumerable<ResourceGrant> grants)
        { PlayerId = playerId; Grants = Array.AsReadOnly(grants.Where(grant => grant.Amount > 0).OrderBy(grant => grant.Resource).ToArray()); }
        public PlayerId PlayerId { get; }
        public IReadOnlyList<ResourceGrant> Grants { get; }
    }

    public sealed class ResourceMonopolizedEvent : GameEvent
    {
        public ResourceMonopolizedEvent(PlayerId playerId, ResourceType resource, int amount)
        { PlayerId = playerId; Resource = resource; Amount = amount; }
        public PlayerId PlayerId { get; }
        public ResourceType Resource { get; }
        public int Amount { get; }
    }

    public sealed class RoadBuildingFinishedEvent : GameEvent
    {
        public RoadBuildingFinishedEvent(PlayerId playerId, int roadsPlaced) { PlayerId = playerId; RoadsPlaced = roadsPlaced; }
        public PlayerId PlayerId { get; }
        public int RoadsPlaced { get; }
    }

    public sealed class DomesticTradeOffer
    {
        public DomesticTradeOffer(PlayerId proposer, PlayerId target, ResourceType offeredResource, int offeredAmount,
            ResourceType requestedResource, int requestedAmount)
        {
            Proposer = proposer; Target = target; OfferedResource = offeredResource; OfferedAmount = offeredAmount;
            RequestedResource = requestedResource; RequestedAmount = requestedAmount;
        }
        public PlayerId Proposer { get; }
        public PlayerId Target { get; }
        public ResourceType OfferedResource { get; }
        public int OfferedAmount { get; }
        public ResourceType RequestedResource { get; }
        public int RequestedAmount { get; }
    }

    public sealed class DomesticTradeProposedEvent : GameEvent
    {
        public DomesticTradeProposedEvent(DomesticTradeOffer offer) => Offer = offer;
        public DomesticTradeOffer Offer { get; }
    }

    public sealed class DomesticTradeResolvedEvent : GameEvent
    {
        public DomesticTradeResolvedEvent(DomesticTradeOffer offer, bool accepted) { Offer = offer; Accepted = accepted; }
        public DomesticTradeOffer Offer { get; }
        public bool Accepted { get; }
    }

    public sealed class DomesticTradeCompletedEvent : GameEvent
    {
        public DomesticTradeCompletedEvent(DomesticTradeOffer offer) => Offer = offer;
        public DomesticTradeOffer Offer { get; }
    }

    /// <summary>One player's answer to an offer made to everyone; null while they have not decided.</summary>
    public readonly struct TradeAnswer
    {
        public TradeAnswer(PlayerId player, bool? accepted) { Player = player; Accepted = accepted; }
        public PlayerId Player { get; }
        public bool? Accepted { get; }
    }

    /// <summary>An offer made to every other player, with their answers so far in seat order.</summary>
    public sealed class OpenTradeOffer
    {
        public OpenTradeOffer(PlayerId proposer, ResourceType offeredResource, int offeredAmount, ResourceType requestedResource, int requestedAmount,
            IEnumerable<PlayerId> others)
            : this(proposer, offeredResource, offeredAmount, requestedResource, requestedAmount, others.Select(player => new TradeAnswer(player, null)))
        {
        }

        public OpenTradeOffer(PlayerId proposer, ResourceType offeredResource, int offeredAmount, ResourceType requestedResource, int requestedAmount,
            IEnumerable<TradeAnswer> answers)
        {
            Proposer = proposer; OfferedResource = offeredResource; OfferedAmount = offeredAmount;
            RequestedResource = requestedResource; RequestedAmount = requestedAmount;
            Answers = Array.AsReadOnly(answers.ToArray());
        }

        public PlayerId Proposer { get; }
        public ResourceType OfferedResource { get; }
        public int OfferedAmount { get; }
        public ResourceType RequestedResource { get; }
        public int RequestedAmount { get; }
        public IReadOnlyList<TradeAnswer> Answers { get; }

        public bool IsWaitingFor(PlayerId player) => Answers.Any(answer => answer.Player == player && !answer.Accepted.HasValue);

        /// <summary>The same offer as one player sees it.</summary>
        public DomesticTradeOffer For(PlayerId target) =>
            new DomesticTradeOffer(Proposer, target, OfferedResource, OfferedAmount, RequestedResource, RequestedAmount);

        public OpenTradeOffer WithAnswer(PlayerId player, bool accepted)
        {
            if (!IsWaitingFor(player)) throw new ArgumentException("The offer is not waiting for this player.", nameof(player));
            return new OpenTradeOffer(Proposer, OfferedResource, OfferedAmount, RequestedResource, RequestedAmount,
                Answers.Select(answer => answer.Player == player ? new TradeAnswer(player, accepted) : answer));
        }
    }

    public sealed class OpenTradeProposedEvent : GameEvent
    {
        public OpenTradeProposedEvent(OpenTradeOffer offer) => Offer = offer;
        public OpenTradeOffer Offer { get; }
    }

    public sealed class OpenTradeAnsweredEvent : GameEvent
    {
        public OpenTradeAnsweredEvent(PlayerId playerId, bool accepted) { PlayerId = playerId; Accepted = accepted; }
        public PlayerId PlayerId { get; }
        public bool Accepted { get; }
    }

    /// <summary>The end of an offer to everyone; a <see cref="DomesticTradeCompletedEvent"/> follows when it found a partner.</summary>
    public sealed class OpenTradeClosedEvent : GameEvent
    {
        public OpenTradeClosedEvent(PlayerId proposer, PlayerId? partner, bool nobodyAccepted)
        { Proposer = proposer; Partner = partner; NobodyAccepted = nobodyAccepted; }
        public PlayerId Proposer { get; }
        public PlayerId? Partner { get; }
        /// <summary>True when every player declined; false when the proposer chose or withdrew.</summary>
        public bool NobodyAccepted { get; }
    }
}
