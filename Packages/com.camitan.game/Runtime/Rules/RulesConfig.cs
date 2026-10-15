using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Camitan.Game.Board;

namespace Camitan.Game.Rules
{
    public sealed class ResourceCost
    {
        private readonly ReadOnlyDictionary<ResourceType, int> _amounts;

        public ResourceCost(params (ResourceType Resource, int Amount)[] amounts)
        {
            if (amounts == null) throw new ArgumentNullException(nameof(amounts));
            var dictionary = new Dictionary<ResourceType, int>();
            foreach (var (resource, amount) in amounts)
            {
                if (!Enum.IsDefined(typeof(ResourceType), resource)) throw new ArgumentOutOfRangeException(nameof(amounts));
                if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amounts));
                dictionary.TryGetValue(resource, out var existing);
                dictionary[resource] = existing + amount;
            }
            _amounts = new ReadOnlyDictionary<ResourceType, int>(dictionary);
        }

        public IReadOnlyDictionary<ResourceType, int> Amounts => _amounts;
        public int this[ResourceType resource] => _amounts.TryGetValue(resource, out var amount) ? amount : 0;
    }

    public sealed class RulesConfig
    {
        private static readonly IReadOnlyDictionary<DevelopmentCardType, int> DefaultDeck = new ReadOnlyDictionary<DevelopmentCardType, int>(
            new Dictionary<DevelopmentCardType, int>
            {
                [DevelopmentCardType.Knight] = 14,
                [DevelopmentCardType.VictoryPoint] = 5,
                [DevelopmentCardType.RoadBuilding] = 2,
                [DevelopmentCardType.YearOfPlenty] = 2,
                [DevelopmentCardType.Monopoly] = 2
            });

        public static RulesConfig Default { get; } = new RulesConfig();

        public RulesConfig(
            int bankCardsPerResource = 19,
            int discardThreshold = 7,
            ResourceCost? roadCost = null,
            ResourceCost? settlementCost = null,
            ResourceCost? cityCost = null,
            ResourceCost? developmentCardCost = null,
            int roadPieceSupply = 15,
            int settlementPieceSupply = 5,
            int cityPieceSupply = 4,
            IReadOnlyDictionary<DevelopmentCardType, int>? developmentCardCounts = null,
            int victoryPointTarget = 10,
            int longestRoadMinimum = 5,
            int largestArmyMinimumKnights = 3,
            int specialCardVictoryPoints = 2)
        {
            if (bankCardsPerResource < 0) throw new ArgumentOutOfRangeException(nameof(bankCardsPerResource));
            if (discardThreshold < 0) throw new ArgumentOutOfRangeException(nameof(discardThreshold));
            if (roadPieceSupply < 0) throw new ArgumentOutOfRangeException(nameof(roadPieceSupply));
            if (settlementPieceSupply < 0) throw new ArgumentOutOfRangeException(nameof(settlementPieceSupply));
            if (cityPieceSupply < 0) throw new ArgumentOutOfRangeException(nameof(cityPieceSupply));
            if (victoryPointTarget < 1) throw new ArgumentOutOfRangeException(nameof(victoryPointTarget));
            if (longestRoadMinimum < 1) throw new ArgumentOutOfRangeException(nameof(longestRoadMinimum));
            if (largestArmyMinimumKnights < 1) throw new ArgumentOutOfRangeException(nameof(largestArmyMinimumKnights));
            if (specialCardVictoryPoints < 0) throw new ArgumentOutOfRangeException(nameof(specialCardVictoryPoints));

            BankCardsPerResource = bankCardsPerResource;
            DiscardThreshold = discardThreshold;
            RoadCost = roadCost ?? new ResourceCost((ResourceType.Wood, 1), (ResourceType.Brick, 1));
            SettlementCost = settlementCost ?? new ResourceCost((ResourceType.Wood, 1), (ResourceType.Brick, 1),
                (ResourceType.Wool, 1), (ResourceType.Grain, 1));
            CityCost = cityCost ?? new ResourceCost((ResourceType.Ore, 3), (ResourceType.Grain, 2));
            DevelopmentCardCost = developmentCardCost ?? new ResourceCost((ResourceType.Ore, 1),
                (ResourceType.Wool, 1), (ResourceType.Grain, 1));
            RoadPieceSupply = roadPieceSupply;
            SettlementPieceSupply = settlementPieceSupply;
            CityPieceSupply = cityPieceSupply;
            VictoryPointTarget = victoryPointTarget;
            LongestRoadMinimum = longestRoadMinimum;
            LargestArmyMinimumKnights = largestArmyMinimumKnights;
            SpecialCardVictoryPoints = specialCardVictoryPoints;
            DevelopmentCardCounts = NormalizeDeck(developmentCardCounts);
        }

        public int BankCardsPerResource { get; }
        public int DiscardThreshold { get; }
        public ResourceCost RoadCost { get; }
        public ResourceCost SettlementCost { get; }
        public ResourceCost CityCost { get; }
        public ResourceCost DevelopmentCardCost { get; }
        public int RoadPieceSupply { get; }
        public int SettlementPieceSupply { get; }
        public int CityPieceSupply { get; }
        public IReadOnlyDictionary<DevelopmentCardType, int> DevelopmentCardCounts { get; }
        public int VictoryPointTarget { get; }
        public int LongestRoadMinimum { get; }
        public int LargestArmyMinimumKnights { get; }
        public int SpecialCardVictoryPoints { get; }

        private static IReadOnlyDictionary<DevelopmentCardType, int> NormalizeDeck(IReadOnlyDictionary<DevelopmentCardType, int>? counts)
        {
            var normalized = DefaultDeck.ToDictionary(pair => pair.Key, pair => pair.Value);
            if (counts != null)
            {
                foreach (var pair in counts)
                {
                    if (!Enum.IsDefined(typeof(DevelopmentCardType), pair.Key)) throw new ArgumentOutOfRangeException(nameof(counts));
                    if (pair.Value < 0) throw new ArgumentOutOfRangeException(nameof(counts));
                    normalized[pair.Key] = pair.Value;
                }
            }
            return new ReadOnlyDictionary<DevelopmentCardType, int>(normalized);
        }
    }
}
