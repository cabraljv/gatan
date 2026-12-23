using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Foundation.Geometry;

namespace Camitan.Game.Rules
{
    public abstract class GameCommand
    {
        protected GameCommand(PlayerId playerId) => PlayerId = playerId;
        public PlayerId PlayerId { get; }
    }

    public sealed class PlaceSetupSettlementCommand : GameCommand, IEquatable<PlaceSetupSettlementCommand>
    {
        public PlaceSetupSettlementCommand(PlayerId playerId, BoardVertexId vertex) : base(playerId) => Vertex = vertex;
        public BoardVertexId Vertex { get; }
        public bool Equals(PlaceSetupSettlementCommand? other) => other != null && PlayerId == other.PlayerId && Vertex == other.Vertex;
        public override bool Equals(object? obj) => Equals(obj as PlaceSetupSettlementCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ Vertex.GetHashCode());
    }

    public sealed class PlaceSetupRoadCommand : GameCommand, IEquatable<PlaceSetupRoadCommand>
    {
        public PlaceSetupRoadCommand(PlayerId playerId, BoardEdgeId edge) : base(playerId) => Edge = edge;
        public BoardEdgeId Edge { get; }
        public bool Equals(PlaceSetupRoadCommand? other) => other != null && PlayerId == other.PlayerId && Edge == other.Edge;
        public override bool Equals(object? obj) => Equals(obj as PlaceSetupRoadCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ Edge.GetHashCode());
    }

    public sealed class RollDiceCommand : GameCommand, IEquatable<RollDiceCommand>
    {
        public RollDiceCommand(PlayerId playerId) : base(playerId) { }
        public bool Equals(RollDiceCommand? other) => other != null && PlayerId == other.PlayerId;
        public override bool Equals(object? obj) => Equals(obj as RollDiceCommand);
        public override int GetHashCode() => PlayerId.GetHashCode();
    }

    public sealed class EndTurnCommand : GameCommand, IEquatable<EndTurnCommand>
    {
        public EndTurnCommand(PlayerId playerId) : base(playerId) { }
        public bool Equals(EndTurnCommand? other) => other != null && PlayerId == other.PlayerId;
        public override bool Equals(object? obj) => Equals(obj as EndTurnCommand);
        public override int GetHashCode() => PlayerId.GetHashCode();
    }

    public sealed class BuildRoadCommand : GameCommand, IEquatable<BuildRoadCommand>
    {
        public BuildRoadCommand(PlayerId playerId, BoardEdgeId edge) : base(playerId) => Edge = edge;
        public BoardEdgeId Edge { get; }
        public bool Equals(BuildRoadCommand? other) => other != null && PlayerId == other.PlayerId && Edge == other.Edge;
        public override bool Equals(object? obj) => Equals(obj as BuildRoadCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ Edge.GetHashCode());
    }

    public sealed class BuildSettlementCommand : GameCommand, IEquatable<BuildSettlementCommand>
    {
        public BuildSettlementCommand(PlayerId playerId, BoardVertexId vertex) : base(playerId) => Vertex = vertex;
        public BoardVertexId Vertex { get; }
        public bool Equals(BuildSettlementCommand? other) => other != null && PlayerId == other.PlayerId && Vertex == other.Vertex;
        public override bool Equals(object? obj) => Equals(obj as BuildSettlementCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ Vertex.GetHashCode());
    }

    public sealed class UpgradeSettlementToCityCommand : GameCommand, IEquatable<UpgradeSettlementToCityCommand>
    {
        public UpgradeSettlementToCityCommand(PlayerId playerId, BoardVertexId vertex) : base(playerId) => Vertex = vertex;
        public BoardVertexId Vertex { get; }
        public bool Equals(UpgradeSettlementToCityCommand? other) => other != null && PlayerId == other.PlayerId && Vertex == other.Vertex;
        public override bool Equals(object? obj) => Equals(obj as UpgradeSettlementToCityCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ Vertex.GetHashCode());
    }

    public sealed class BuyDevelopmentCardCommand : GameCommand, IEquatable<BuyDevelopmentCardCommand>
    {
        public BuyDevelopmentCardCommand(PlayerId playerId) : base(playerId) { }
        public bool Equals(BuyDevelopmentCardCommand? other) => other != null && PlayerId == other.PlayerId;
        public override bool Equals(object? obj) => Equals(obj as BuyDevelopmentCardCommand);
        public override int GetHashCode() => PlayerId.GetHashCode();
    }

    public sealed class MaritimeTradeCommand : GameCommand, IEquatable<MaritimeTradeCommand>
    {
        public MaritimeTradeCommand(PlayerId playerId, ResourceType give, ResourceType receive) : base(playerId)
        { Give = give; Receive = receive; }
        public ResourceType Give { get; }
        public ResourceType Receive { get; }
        public bool Equals(MaritimeTradeCommand? other) => other != null && PlayerId == other.PlayerId && Give == other.Give && Receive == other.Receive;
        public override bool Equals(object? obj) => Equals(obj as MaritimeTradeCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397 ^ (int)Give) * 397 ^ (int)Receive);
    }

    public sealed class DiscardResourcesCommand : GameCommand, IEquatable<DiscardResourcesCommand>
    {
        public DiscardResourcesCommand(PlayerId playerId, IReadOnlyDictionary<ResourceType, int> resources) : base(playerId)
        {
            if (resources == null) throw new ArgumentNullException(nameof(resources));
            Resources = new System.Collections.ObjectModel.ReadOnlyDictionary<ResourceType, int>(
                resources.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value));
        }
        public IReadOnlyDictionary<ResourceType, int> Resources { get; }
        public bool Equals(DiscardResourcesCommand? other) => other != null && PlayerId == other.PlayerId &&
            Resources.Count == other.Resources.Count && Resources.All(pair => other.Resources.TryGetValue(pair.Key, out var count) && count == pair.Value);
        public override bool Equals(object? obj) => Equals(obj as DiscardResourcesCommand);
        public override int GetHashCode() => Resources.OrderBy(pair => pair.Key).Aggregate(PlayerId.GetHashCode(),
            (hash, pair) => unchecked((hash * 397 ^ (int)pair.Key) * 397 ^ pair.Value));
    }

    public sealed class MoveBanditCommand : GameCommand, IEquatable<MoveBanditCommand>
    {
        public MoveBanditCommand(PlayerId playerId, AxialCoord target, PlayerId? victim) : base(playerId)
        { Target = target; Victim = victim; }
        public AxialCoord Target { get; }
        public PlayerId? Victim { get; }
        public bool Equals(MoveBanditCommand? other) => other != null && PlayerId == other.PlayerId && Target == other.Target && Victim == other.Victim;
        public override bool Equals(object? obj) => Equals(obj as MoveBanditCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397 ^ Target.GetHashCode()) * 397 ^ Victim.GetHashCode());
    }

    public sealed class PlayKnightCommand : GameCommand, IEquatable<PlayKnightCommand>
    {
        public PlayKnightCommand(PlayerId playerId) : base(playerId) { }
        public bool Equals(PlayKnightCommand? other) => other != null && PlayerId == other.PlayerId;
        public override bool Equals(object? obj) => Equals(obj as PlayKnightCommand);
        public override int GetHashCode() => PlayerId.GetHashCode();
    }

    public sealed class PlayRoadBuildingCommand : GameCommand, IEquatable<PlayRoadBuildingCommand>
    {
        public PlayRoadBuildingCommand(PlayerId playerId) : base(playerId) { }
        public bool Equals(PlayRoadBuildingCommand? other) => other != null && PlayerId == other.PlayerId;
        public override bool Equals(object? obj) => Equals(obj as PlayRoadBuildingCommand);
        public override int GetHashCode() => PlayerId.GetHashCode();
    }

    public sealed class PlayYearOfPlentyCommand : GameCommand, IEquatable<PlayYearOfPlentyCommand>
    {
        public PlayYearOfPlentyCommand(PlayerId playerId, ResourceType first, ResourceType second) : base(playerId)
        { First = first; Second = second; }
        public ResourceType First { get; }
        public ResourceType Second { get; }
        public bool Equals(PlayYearOfPlentyCommand? other) => other != null && PlayerId == other.PlayerId && First == other.First && Second == other.Second;
        public override bool Equals(object? obj) => Equals(obj as PlayYearOfPlentyCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397 ^ (int)First) * 397 ^ (int)Second);
    }

    public sealed class PlayMonopolyCommand : GameCommand, IEquatable<PlayMonopolyCommand>
    {
        public PlayMonopolyCommand(PlayerId playerId, ResourceType resource) : base(playerId) => Resource = resource;
        public ResourceType Resource { get; }
        public bool Equals(PlayMonopolyCommand? other) => other != null && PlayerId == other.PlayerId && Resource == other.Resource;
        public override bool Equals(object? obj) => Equals(obj as PlayMonopolyCommand);
        public override int GetHashCode() => unchecked((PlayerId.GetHashCode() * 397) ^ (int)Resource);
    }

    public sealed class ProposeDomesticTradeCommand : GameCommand, IEquatable<ProposeDomesticTradeCommand>
    {
        public ProposeDomesticTradeCommand(PlayerId playerId, PlayerId target, ResourceType offeredResource, int offeredAmount,
            ResourceType requestedResource, int requestedAmount) : base(playerId)
        {
            Target = target; OfferedResource = offeredResource; OfferedAmount = offeredAmount;
            RequestedResource = requestedResource; RequestedAmount = requestedAmount;
        }
        public PlayerId Target { get; }
        public ResourceType OfferedResource { get; }
        public int OfferedAmount { get; }
        public ResourceType RequestedResource { get; }
        public int RequestedAmount { get; }
        public bool Equals(ProposeDomesticTradeCommand? other) => other != null && PlayerId == other.PlayerId && Target == other.Target &&
            OfferedResource == other.OfferedResource && OfferedAmount == other.OfferedAmount &&
            RequestedResource == other.RequestedResource && RequestedAmount == other.RequestedAmount;
        public override bool Equals(object? obj) => Equals(obj as ProposeDomesticTradeCommand);
        public override int GetHashCode() => unchecked((((((PlayerId.GetHashCode() * 397 ^ Target.GetHashCode()) * 397 ^ (int)OfferedResource) * 397 ^ OfferedAmount) * 397 ^
            (int)RequestedResource) * 397 ^ RequestedAmount));
    }

    /// <summary>Offers a trade to every other player at once; they answer with <see cref="RespondDomesticTradeCommand"/>.</summary>
    public sealed class ProposeOpenTradeCommand : GameCommand, IEquatable<ProposeOpenTradeCommand>
    {
        public ProposeOpenTradeCommand(PlayerId playerId, ResourceType offeredResource, int offeredAmount,
            ResourceType requestedResource, int requestedAmount) : base(playerId)
        {
            OfferedResource = offeredResource; OfferedAmount = offeredAmount;
            RequestedResource = requestedResource; RequestedAmount = requestedAmount;
        }
        public ResourceType OfferedResource { get; }
        public int OfferedAmount { get; }
        public ResourceType RequestedResource { get; }
        public int RequestedAmount { get; }
        public bool Equals(ProposeOpenTradeCommand? other) => other != null && PlayerId == other.PlayerId &&
            OfferedResource == other.OfferedResource && OfferedAmount == other.OfferedAmount &&
            RequestedResource == other.RequestedResource && RequestedAmount == other.RequestedAmount;
        public override bool Equals(object? obj) => Equals(obj as ProposeOpenTradeCommand);
        public override int GetHashCode() => unchecked((((PlayerId.GetHashCode() * 397 ^ (int)OfferedResource) * 397 ^ OfferedAmount) * 397 ^
            (int)RequestedResource) * 397 ^ RequestedAmount);
    }

    /// <summary>Closes an offer to everyone: trades with one player who accepted, or withdraws it when there is no partner.</summary>
    public sealed class CloseOpenTradeCommand : GameCommand, IEquatable<CloseOpenTradeCommand>
    {
        public CloseOpenTradeCommand(PlayerId playerId, PlayerId? partner) : base(playerId) => Partner = partner;
        public PlayerId? Partner { get; }
        public bool Equals(CloseOpenTradeCommand? other) => other != null && PlayerId == other.PlayerId && Partner == other.Partner;
        public override bool Equals(object? obj) => Equals(obj as CloseOpenTradeCommand);
        public override int GetHashCode() => unchecked(PlayerId.GetHashCode() * 397 ^ Partner.GetHashCode());
    }

    public sealed class RespondDomesticTradeCommand : GameCommand, IEquatable<RespondDomesticTradeCommand>
    {
        public RespondDomesticTradeCommand(PlayerId playerId, bool accept) : base(playerId) => Accept = accept;
        public bool Accept { get; }
        public bool Equals(RespondDomesticTradeCommand? other) => other != null && PlayerId == other.PlayerId && Accept == other.Accept;
        public override bool Equals(object? obj) => Equals(obj as RespondDomesticTradeCommand);
        public override int GetHashCode() => unchecked(PlayerId.GetHashCode() * 397 ^ Accept.GetHashCode());
    }
}
