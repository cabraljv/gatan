using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Camitan.Session
{
    internal static class GameSessionSave
    {
        private const int CurrentSchemaVersion = 2;
        private const int MinimumSchemaVersion = 1;
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Include,
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        };

        internal static Result<string> Serialize(MatchSetup setup, IReadOnlyList<PlayerId> seatOrder, IReadOnlyList<GameCommand> commands)
        {
            try
            {
                var generatorId = GetGeneratorId(setup.BoardGenerator);
                var document = new SaveDocument
                {
                    SchemaVersion = CurrentSchemaVersion,
                    Setup = new SetupDocument
                    {
                        Seed = setup.Seed,
                        Rules = ToDocument(setup.RulesConfig),
                        Players = setup.Players.Select(player => player.Value).ToArray(),
                        SeatOrder = seatOrder.Select(player => player.Value).ToArray(),
                        BoardGenerator = generatorId,
                        HexPositions = setup.BoardLayout.HexPositions.Select(ToDocument).ToArray(),
                        HarborSlots = setup.BoardLayout.HarborSlots.Select(ToDocument).ToArray()
                    },
                    Commands = commands.Select(ToDocument).ToArray()
                };
                return Result<string>.Success(JsonConvert.SerializeObject(document, JsonSettings));
            }
            catch (NotSupportedException exception)
            {
                return Result<string>.Failure(exception.Message);
            }
        }

        internal static Result<LocalGameSession> Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Result<LocalGameSession>.Failure("A save document is required.");
            try
            {
                var document = JsonConvert.DeserializeObject<SaveDocument>(json, JsonSettings);
                if (document == null) return Result<LocalGameSession>.Failure("The save document is empty.");
                if (document.SchemaVersion < MinimumSchemaVersion || document.SchemaVersion > CurrentSchemaVersion)
                    return Result<LocalGameSession>.Failure($"Unsupported save schema version {document.SchemaVersion}.");
                if (document.Setup == null || document.Commands == null)
                    return Result<LocalGameSession>.Failure("The save header and command log are required.");

                var setupData = document.Setup;
                if (setupData.Rules == null) return Result<LocalGameSession>.Failure("The save rules configuration is required.");
                var layout = new BoardLayout(
                    setupData.HexPositions.Select(FromDocument),
                    setupData.HarborSlots.Select(FromEdgeDocument));
                var generator = CreateGenerator(setupData.BoardGenerator);
                var setup = new MatchSetup(
                    setupData.Seed,
                    FromDocument(setupData.Rules),
                    layout,
                    generator,
                    setupData.Players.Select(value => new PlayerId(value)),
                    setupData.SeatOrder.Select(value => new PlayerId(value)));
                var session = new LocalGameSession(setup);
                for (var index = 0; index < document.Commands.Length; index++)
                {
                    var command = FromDocument(document.Commands[index]);
                    var result = session.SubmitCommand(command);
                    if (result.IsFailure)
                        return Result<LocalGameSession>.Failure($"Replay command {index} was rejected: {result.Error}");
                }
                return Result<LocalGameSession>.Success(session);
            }
            catch (Exception exception)
            {
                return Result<LocalGameSession>.Failure($"The save document is invalid: {exception.Message}");
            }
        }

        private static string GetGeneratorId(IBoardGenerator generator)
        {
            if (generator is StarterBoardGenerator) return "starter";
            if (generator is BalancedRandomBoardGenerator) return "balanced-random";
            throw new NotSupportedException("Saving is not supported for this board generator; add a stable board generator identifier first.");
        }

        private static IBoardGenerator CreateGenerator(string generatorId)
        {
            switch (generatorId)
            {
                case "starter": return new StarterBoardGenerator();
                case "balanced-random": return new BalancedRandomBoardGenerator();
                default: throw new ArgumentException($"Unknown board generator '{generatorId}'.", nameof(generatorId));
            }
        }

        private static RulesDocument ToDocument(RulesConfig rules) => new RulesDocument
        {
            BankCardsPerResource = rules.BankCardsPerResource,
            DiscardThreshold = rules.DiscardThreshold,
            RoadCost = ToDocument(rules.RoadCost),
            SettlementCost = ToDocument(rules.SettlementCost),
            CityCost = ToDocument(rules.CityCost),
            DevelopmentCardCost = ToDocument(rules.DevelopmentCardCost),
            RoadPieceSupply = rules.RoadPieceSupply,
            SettlementPieceSupply = rules.SettlementPieceSupply,
            CityPieceSupply = rules.CityPieceSupply,
            DevelopmentCardCounts = rules.DevelopmentCardCounts.OrderBy(pair => pair.Key)
                .Select(pair => new CardAmountDocument { Card = pair.Key.ToString(), Amount = pair.Value }).ToArray(),
            VictoryPointTarget = rules.VictoryPointTarget,
            LongestRoadMinimum = rules.LongestRoadMinimum,
            LargestArmyMinimumKnights = rules.LargestArmyMinimumKnights,
            SpecialCardVictoryPoints = rules.SpecialCardVictoryPoints
        };

        private static ResourceAmountDocument[] ToDocument(ResourceCost cost) => cost.Amounts.OrderBy(pair => pair.Key)
            .Select(pair => new ResourceAmountDocument { Resource = pair.Key.ToString(), Amount = pair.Value }).ToArray();

        /// <summary>Restores rules; fields absent from older schema versions fall back to <see cref="RulesConfig.Default"/>.</summary>
        private static RulesConfig FromDocument(RulesDocument rules)
        {
            var defaults = RulesConfig.Default;
            return new RulesConfig(
                rules.BankCardsPerResource,
                rules.DiscardThreshold ?? defaults.DiscardThreshold,
                FromCostDocument(rules.RoadCost),
                FromCostDocument(rules.SettlementCost),
                FromCostDocument(rules.CityCost),
                FromCostDocument(rules.DevelopmentCardCost),
                rules.RoadPieceSupply ?? defaults.RoadPieceSupply,
                rules.SettlementPieceSupply ?? defaults.SettlementPieceSupply,
                rules.CityPieceSupply ?? defaults.CityPieceSupply,
                FromDeckDocument(rules.DevelopmentCardCounts),
                rules.VictoryPointTarget ?? defaults.VictoryPointTarget,
                rules.LongestRoadMinimum ?? defaults.LongestRoadMinimum,
                rules.LargestArmyMinimumKnights ?? defaults.LargestArmyMinimumKnights,
                rules.SpecialCardVictoryPoints ?? defaults.SpecialCardVictoryPoints);
        }

        private static ResourceCost? FromCostDocument(ResourceAmountDocument[]? cost)
        {
            if (cost == null) return null;
            return new ResourceCost(cost.Select(item =>
            {
                if (item == null) throw new ArgumentException("A rules cost entry cannot be null.");
                return (ParseResource(item.Resource, "A rules cost requires known resource types."), item.Amount);
            }).ToArray());
        }

        private static IReadOnlyDictionary<DevelopmentCardType, int>? FromDeckDocument(CardAmountDocument[]? deck)
        {
            if (deck == null) return null;
            var counts = new Dictionary<DevelopmentCardType, int>();
            foreach (var item in deck)
            {
                if (item == null) throw new ArgumentException("A development card count entry cannot be null.");
                if (!Enum.TryParse(item.Card, out DevelopmentCardType card) || !Enum.IsDefined(typeof(DevelopmentCardType), card))
                    throw new ArgumentException("The development card counts require known card types.");
                counts[card] = item.Amount;
            }
            return counts;
        }

        private static CoordinateDocument ToDocument(AxialCoord coordinate) => new CoordinateDocument { Q = coordinate.Q, R = coordinate.R };
        private static CoordinateDocument ToDocument(BoardEdgeId edge) => new CoordinateDocument { Q = edge.A.Q, R = edge.A.R, SecondQ = edge.B.Q, SecondR = edge.B.R };
        private static AxialCoord FromDocument(CoordinateDocument coordinate) => new AxialCoord(coordinate.Q, coordinate.R);
        private static BoardEdgeId FromEdgeDocument(CoordinateDocument edge) => new BoardEdgeId(new AxialCoord(edge.Q, edge.R), new AxialCoord(edge.SecondQ, edge.SecondR));

        private static CommandDocument ToDocument(GameCommand command)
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

        private static GameCommand FromDocument(CommandDocument command)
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
                case "respond-domestic-trade":
                    if (!command.Accept.HasValue) throw new ArgumentException("A domestic trade response requires an accept decision.");
                    return new RespondDomesticTradeCommand(player, command.Accept.Value);
                default: throw new ArgumentException($"Unknown replay command '{command.Kind}'.");
            }
        }

        private static ResourceType ParseResource(string? resourceName, string errorMessage)
        {
            if (!Enum.TryParse(resourceName, out ResourceType resource) || !Enum.IsDefined(typeof(ResourceType), resource))
                throw new ArgumentException(errorMessage);
            return resource;
        }

        private sealed class SaveDocument
        {
            public int SchemaVersion { get; set; }
            public SetupDocument? Setup { get; set; }
            public CommandDocument[]? Commands { get; set; }
        }

        private sealed class SetupDocument
        {
            public ulong Seed { get; set; }
            public RulesDocument? Rules { get; set; }
            public int[] Players { get; set; } = Array.Empty<int>();
            public int[] SeatOrder { get; set; } = Array.Empty<int>();
            public string BoardGenerator { get; set; } = string.Empty;
            public CoordinateDocument[] HexPositions { get; set; } = Array.Empty<CoordinateDocument>();
            public CoordinateDocument[] HarborSlots { get; set; } = Array.Empty<CoordinateDocument>();
        }

        /// <summary>Schema 1 stored only <see cref="BankCardsPerResource"/>; every other field is nullable for backward compatibility.</summary>
        private sealed class RulesDocument
        {
            public int BankCardsPerResource { get; set; }
            public int? DiscardThreshold { get; set; }
            public ResourceAmountDocument[]? RoadCost { get; set; }
            public ResourceAmountDocument[]? SettlementCost { get; set; }
            public ResourceAmountDocument[]? CityCost { get; set; }
            public ResourceAmountDocument[]? DevelopmentCardCost { get; set; }
            public int? RoadPieceSupply { get; set; }
            public int? SettlementPieceSupply { get; set; }
            public int? CityPieceSupply { get; set; }
            public CardAmountDocument[]? DevelopmentCardCounts { get; set; }
            public int? VictoryPointTarget { get; set; }
            public int? LongestRoadMinimum { get; set; }
            public int? LargestArmyMinimumKnights { get; set; }
            public int? SpecialCardVictoryPoints { get; set; }
        }

        private sealed class CardAmountDocument
        {
            public string Card { get; set; } = string.Empty;
            public int Amount { get; set; }
        }

        private sealed class CommandDocument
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

        private sealed class ResourceAmountDocument
        {
            public string Resource { get; set; } = string.Empty;
            public int Amount { get; set; }
        }

        private sealed class CoordinateDocument
        {
            public int Q { get; set; }
            public int R { get; set; }
            public int SecondQ { get; set; }
            public int SecondR { get; set; }
        }
    }
}
