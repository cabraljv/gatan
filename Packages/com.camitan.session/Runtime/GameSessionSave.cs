using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using static Camitan.Session.GameCommandCodec;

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
                        Rules = ToRulesDocument(setup.RulesConfig),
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
                    FromRulesDocument(setupData.Rules),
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

        private static RulesDocument ToRulesDocument(RulesConfig rules) => new RulesDocument
        {
            BankCardsPerResource = rules.BankCardsPerResource,
            DiscardThreshold = rules.DiscardThreshold,
            RoadCost = ToCostDocument(rules.RoadCost),
            SettlementCost = ToCostDocument(rules.SettlementCost),
            CityCost = ToCostDocument(rules.CityCost),
            DevelopmentCardCost = ToCostDocument(rules.DevelopmentCardCost),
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

        private static ResourceAmountDocument[] ToCostDocument(ResourceCost cost) => cost.Amounts.OrderBy(pair => pair.Key)
            .Select(pair => new ResourceAmountDocument { Resource = pair.Key.ToString(), Amount = pair.Value }).ToArray();

        /// <summary>Restores rules; fields absent from older schema versions fall back to <see cref="RulesConfig.Default"/>.</summary>
        private static RulesConfig FromRulesDocument(RulesDocument rules)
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
    }
}
