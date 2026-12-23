using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Camitan.Session
{
    /// <summary>The one JSON shape of every <see cref="GameCommand"/>, shared by replay saves and the online protocol.</summary>
    public static class GameCommandCodec
    {
        private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        });

        public static JObject ToJson(GameCommand command) =>
            JObject.FromObject(ToDocument(command ?? throw new ArgumentNullException(nameof(command))), Serializer);

        /// <summary>Decodes a command, or throws <see cref="ArgumentException"/> or <see cref="JsonException"/> for malformed input. Legality is up to the engine.</summary>
        public static GameCommand FromJson(JObject json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            return FromDocument(json.ToObject<CommandDocument>(Serializer)!);
        }

        internal static CoordinateDocument ToDocument(AxialCoord coordinate) => new CoordinateDocument { Q = coordinate.Q, R = coordinate.R };
        internal static CoordinateDocument ToDocument(BoardEdgeId edge) => new CoordinateDocument { Q = edge.A.Q, R = edge.A.R, SecondQ = edge.B.Q, SecondR = edge.B.R };
        internal static AxialCoord FromDocument(CoordinateDocument coordinate) => new AxialCoord(coordinate.Q, coordinate.R);
        internal static BoardEdgeId FromEdgeDocument(CoordinateDocument edge) => new BoardEdgeId(new AxialCoord(edge.Q, edge.R), new AxialCoord(edge.SecondQ, edge.SecondR));

        internal static CommandDocument ToDocument(GameCommand command)
        {
            var document = new CommandDocument { PlayerId = command.PlayerId.Value };
            if (command is PlaceSetupSettlementCommand settlement)
            {
                document.Kind = "setup-settlement";
                document.A = ToDocument(settlement.Vertex.A);
                document.B = ToDocument(settlement.Vertex.B);
                document.C = ToDocument(settlement.Vertex.C);
            }
            else if (command is PlaceSetupRoadCommand road)
            {
                document.Kind = "setup-road";
                document.A = ToDocument(road.Edge);
            }
            else if (command is RollDiceCommand)
            {
                document.Kind = "roll-dice";
            }
            else if (command is EndTurnCommand)
            {
                document.Kind = "end-turn";
            }
            else if (command is BuildRoadCommand buildRoad)
            {
                document.Kind = "build-road";
                document.A = ToDocument(buildRoad.Edge);
            }
            else if (command is BuildSettlementCommand buildSettlement)
            {
                document.Kind = "build-settlement";
                document.A = ToDocument(buildSettlement.Vertex.A);
                document.B = ToDocument(buildSettlement.Vertex.B);
                document.C = ToDocument(buildSettlement.Vertex.C);
            }
            else if (command is UpgradeSettlementToCityCommand upgradeCity)
            {
                document.Kind = "upgrade-settlement-to-city";
                document.A = ToDocument(upgradeCity.Vertex.A);
                document.B = ToDocument(upgradeCity.Vertex.B);
                document.C = ToDocument(upgradeCity.Vertex.C);
            }
            else if (command is BuyDevelopmentCardCommand)
            {
                document.Kind = "buy-development-card";
            }
            else if (command is MaritimeTradeCommand maritimeTrade)
            {
                document.Kind = "maritime-trade";
                document.Give = maritimeTrade.Give.ToString();
                document.Receive = maritimeTrade.Receive.ToString();
            }
            else if (command is DiscardResourcesCommand discard)
            {
                document.Kind = "discard-resources";
                document.Resources = discard.Resources.OrderBy(pair => pair.Key)
                    .Select(pair => new ResourceAmountDocument { Resource = pair.Key.ToString(), Amount = pair.Value }).ToArray();
            }
            else if (command is MoveBanditCommand moveBandit)
            {
                document.Kind = "move-bandit";
                document.A = ToDocument(moveBandit.Target);
                document.VictimId = moveBandit.Victim?.Value;
            }
            else if (command is PlayKnightCommand)
            {
                document.Kind = "play-knight";
            }
            else if (command is PlayRoadBuildingCommand)
            {
                document.Kind = "play-road-building";
            }
            else if (command is PlayYearOfPlentyCommand yearOfPlenty)
            {
                document.Kind = "play-year-of-plenty";
                document.FirstResource = yearOfPlenty.First.ToString();
                document.SecondResource = yearOfPlenty.Second.ToString();
            }
            else if (command is PlayMonopolyCommand monopoly)
            {
                document.Kind = "play-monopoly";
                document.Resource = monopoly.Resource.ToString();
            }
            else if (command is ProposeDomesticTradeCommand proposal)
            {
                document.Kind = "propose-domestic-trade";
                document.TargetPlayerId = proposal.Target.Value;
                document.OfferedResource = proposal.OfferedResource.ToString();
                document.OfferedAmount = proposal.OfferedAmount;
                document.RequestedResource = proposal.RequestedResource.ToString();
                document.RequestedAmount = proposal.RequestedAmount;
            }
            else if (command is ProposeOpenTradeCommand openProposal)
            {
                document.Kind = "propose-open-trade";
                document.OfferedResource = openProposal.OfferedResource.ToString();
                document.OfferedAmount = openProposal.OfferedAmount;
                document.RequestedResource = openProposal.RequestedResource.ToString();
                document.RequestedAmount = openProposal.RequestedAmount;
            }
            else if (command is CloseOpenTradeCommand closing)
            {
                document.Kind = "close-open-trade";
                document.TargetPlayerId = closing.Partner?.Value;
            }
            else if (command is RespondDomesticTradeCommand response)
            {
                document.Kind = "respond-domestic-trade";
                document.Accept = response.Accept;
            }
            else
            {
                throw new NotSupportedException($"Saving is not supported for command '{command.GetType().Name}'.");
            }
            return document;
        }

        internal static GameCommand FromDocument(CommandDocument command)
        {
            if (command == null) throw new ArgumentException("A replay command cannot be null.", nameof(command));
            var player = new PlayerId(command.PlayerId);
            switch (command.Kind)
            {
                case "setup-settlement":
                    if (command.A == null || command.B == null || command.C == null)
                        throw new ArgumentException("A setup settlement command requires three vertex coordinates.");
                    return new PlaceSetupSettlementCommand(player,
                        new BoardVertexId(FromDocument(command.A), FromDocument(command.B), FromDocument(command.C)));
                case "setup-road":
                    if (command.A == null) throw new ArgumentException("A setup road command requires an edge.");
                    return new PlaceSetupRoadCommand(player, FromEdgeDocument(command.A));
                case "roll-dice": return new RollDiceCommand(player);
                case "end-turn": return new EndTurnCommand(player);
                case "build-road":
                    if (command.A == null) throw new ArgumentException("A build road command requires an edge.");
                    return new BuildRoadCommand(player, FromEdgeDocument(command.A));
                case "build-settlement":
                    if (command.A == null || command.B == null || command.C == null)
                        throw new ArgumentException("A build settlement command requires three vertex coordinates.");
                    return new BuildSettlementCommand(player,
                        new BoardVertexId(FromDocument(command.A), FromDocument(command.B), FromDocument(command.C)));
                case "upgrade-settlement-to-city":
                    if (command.A == null || command.B == null || command.C == null)
                        throw new ArgumentException("An upgrade command requires three vertex coordinates.");
                    return new UpgradeSettlementToCityCommand(player,
                        new BoardVertexId(FromDocument(command.A), FromDocument(command.B), FromDocument(command.C)));
                case "buy-development-card": return new BuyDevelopmentCardCommand(player);
                case "maritime-trade":
                    var give = ParseResource(command.Give, "A maritime trade command requires known resource types.");
                    var receive = ParseResource(command.Receive, "A maritime trade command requires known resource types.");
                    return new MaritimeTradeCommand(player, give, receive);
                case "discard-resources":
                    if (command.Resources == null) throw new ArgumentException("A discard command requires resource counts.");
                    var discarded = new Dictionary<ResourceType, int>();
                    foreach (var item in command.Resources)
                    {
                        if (item == null) throw new ArgumentException("A discard resource entry cannot be null.");
                        var resource = ParseResource(item.Resource, "A discard command requires known resource types.");
                        if (discarded.ContainsKey(resource)) throw new ArgumentException("A discard command cannot repeat a resource type.");
                        discarded.Add(resource, item.Amount);
                    }
                    return new DiscardResourcesCommand(player, discarded);
                case "move-bandit":
                    if (command.A == null) throw new ArgumentException("A bandit move requires a target coordinate.");
                    return new MoveBanditCommand(player, FromDocument(command.A), command.VictimId.HasValue ? new PlayerId(command.VictimId.Value) : (PlayerId?)null);
                case "play-knight": return new PlayKnightCommand(player);
                case "play-road-building": return new PlayRoadBuildingCommand(player);
                case "play-year-of-plenty":
                    return new PlayYearOfPlentyCommand(player,
                        ParseResource(command.FirstResource, "Year of Plenty requires two known resource types."),
                        ParseResource(command.SecondResource, "Year of Plenty requires two known resource types."));
                case "play-monopoly":
                    return new PlayMonopolyCommand(player, ParseResource(command.Resource, "Monopoly requires a known resource type."));
                case "propose-domestic-trade":
                    if (!command.TargetPlayerId.HasValue || !command.OfferedAmount.HasValue || !command.RequestedAmount.HasValue)
                        throw new ArgumentException("A domestic trade proposal requires a target and both amounts.");
                    return new ProposeDomesticTradeCommand(player, new PlayerId(command.TargetPlayerId.Value),
                        ParseResource(command.OfferedResource, "A domestic trade proposal requires known resource types."), command.OfferedAmount.Value,
                        ParseResource(command.RequestedResource, "A domestic trade proposal requires known resource types."), command.RequestedAmount.Value);
                case "propose-open-trade":
                    if (!command.OfferedAmount.HasValue || !command.RequestedAmount.HasValue)
                        throw new ArgumentException("An open trade proposal requires both amounts.");
                    return new ProposeOpenTradeCommand(player,
                        ParseResource(command.OfferedResource, "An open trade proposal requires known resource types."), command.OfferedAmount.Value,
                        ParseResource(command.RequestedResource, "An open trade proposal requires known resource types."), command.RequestedAmount.Value);
                case "close-open-trade":
                    return new CloseOpenTradeCommand(player, command.TargetPlayerId.HasValue ? new PlayerId(command.TargetPlayerId.Value) : (PlayerId?)null);
                case "respond-domestic-trade":
                    if (!command.Accept.HasValue) throw new ArgumentException("A domestic trade response requires an accept decision.");
                    return new RespondDomesticTradeCommand(player, command.Accept.Value);
                default: throw new ArgumentException($"Unknown replay command '{command.Kind}'.");
            }
        }

        internal static ResourceType ParseResource(string? resourceName, string errorMessage)
        {
            if (!Enum.TryParse(resourceName, out ResourceType resource) || !Enum.IsDefined(typeof(ResourceType), resource))
                throw new ArgumentException(errorMessage);
            return resource;
        }

        internal sealed class CommandDocument
        {
            public string Kind { get; set; } = string.Empty;
            public int PlayerId { get; set; }
            public CoordinateDocument? A { get; set; }
            public CoordinateDocument? B { get; set; }
            public CoordinateDocument? C { get; set; }
            public string? Give { get; set; }
            public string? Receive { get; set; }
            public ResourceAmountDocument[]? Resources { get; set; }
            public int? VictimId { get; set; }
            public string? FirstResource { get; set; }
            public string? SecondResource { get; set; }
            public string? Resource { get; set; }
            public int? TargetPlayerId { get; set; }
            public string? OfferedResource { get; set; }
            public int? OfferedAmount { get; set; }
            public string? RequestedResource { get; set; }
            public int? RequestedAmount { get; set; }
            public bool? Accept { get; set; }
        }

        internal sealed class ResourceAmountDocument
        {
            public string Resource { get; set; } = string.Empty;
            public int Amount { get; set; }
        }

        internal sealed class CoordinateDocument
        {
            public int Q { get; set; }
            public int R { get; set; }
            public int SecondQ { get; set; }
            public int SecondR { get; set; }
        }
    }
}
