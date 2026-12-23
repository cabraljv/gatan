#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>A read-only presentation projection built exclusively from the session's scoped view and legal commands.</summary>
    public sealed class GameHudModel
    {
        private static readonly ResourceType[] ResourceOrder = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        private static readonly DevelopmentCardType[] CardOrder = (DevelopmentCardType[])Enum.GetValues(typeof(DevelopmentCardType));
        private readonly Dictionary<ResourceType, int> _maritimeRatios;

        private GameHudModel(PlayerView view, IReadOnlyList<GameCommand> commands)
        {
            Viewer = view.Viewer;
            Phase = view.Phase;
            CurrentPlayer = view.CurrentPlayerId;
            ActivePlayer = view.ActivePlayerId;
            SetupRound = view.SetupRound;
            SetupSeatIndex = view.SetupSeatIndex;
            Winner = view.Winner;
            VictoryPoints = view.VictoryPoints;
            IsGameOver = view.Phase == GamePhase.GameOver || view.Winner.HasValue;
            Rules = view.Rules;
            VictoryPointTarget = view.Rules.VictoryPointTarget;
            Players = view.Players;
            Opponents = Array.AsReadOnly(view.Players.Where(player => player.Id != view.Viewer).ToArray());
            Standings = Array.AsReadOnly(view.Players
                .Select((player, seat) => (player, seat))
                .OrderByDescending(entry => entry.player.PublicVictoryPoints)
                .ThenBy(entry => entry.seat)
                .Select(entry => entry.player).ToArray());
            LongestRoadHolder = view.LongestRoadHolder;
            LargestGuardHolder = view.LargestArmyHolder;
            PendingDomesticTrade = view.PendingDomesticTrade;
            PendingOpenTrade = view.PendingOpenTrade;
            BanditPosition = view.BanditPosition;
            Resources = view.OwnResources;
            BankCards = view.BankCards;
            HandSize = view.OwnResources.Values.Sum();
            LegalCommands = Array.AsReadOnly(commands.ToArray());
            LegalSettlementTargets = Array.AsReadOnly(commands.OfType<PlaceSetupSettlementCommand>().Select(command => command.Vertex).ToArray());
            LegalRoadTargets = Array.AsReadOnly(commands.OfType<PlaceSetupRoadCommand>().Select(command => command.Edge).ToArray());
            LegalBuildSettlementTargets = Array.AsReadOnly(commands.OfType<BuildSettlementCommand>().Select(command => command.Vertex).ToArray());
            LegalBuildRoadTargets = Array.AsReadOnly(commands.OfType<BuildRoadCommand>().Select(command => command.Edge).ToArray());
            LegalTownTargets = Array.AsReadOnly(commands.OfType<UpgradeSettlementToCityCommand>().Select(command => command.Vertex).ToArray());
            CanRoll = commands.OfType<RollDiceCommand>().Any();
            CanEndTurn = commands.OfType<EndTurnCommand>().Any();
            CanBuyDevelopmentCard = commands.OfType<BuyDevelopmentCardCommand>().Any();
            CanUpgradeCity = commands.OfType<UpgradeSettlementToCityCommand>().Any();
            LegalTrades = Array.AsReadOnly(commands.OfType<MaritimeTradeCommand>().ToArray());
            LegalDiscards = Array.AsReadOnly(commands.OfType<DiscardResourcesCommand>().ToArray());
            LegalBanditMoves = Array.AsReadOnly(commands.OfType<MoveBanditCommand>().ToArray());
            LegalKnights = Array.AsReadOnly(commands.OfType<PlayKnightCommand>().ToArray());
            LegalRoadBuildingCards = Array.AsReadOnly(commands.OfType<PlayRoadBuildingCommand>().ToArray());
            LegalYearOfPlentyCards = Array.AsReadOnly(commands.OfType<PlayYearOfPlentyCommand>().ToArray());
            LegalMonopolyCards = Array.AsReadOnly(commands.OfType<PlayMonopolyCommand>().ToArray());
            LegalDomesticTradeProposals = Array.AsReadOnly(commands.OfType<ProposeDomesticTradeCommand>().ToArray());
            LegalOpenTradeProposals = Array.AsReadOnly(commands.OfType<ProposeOpenTradeCommand>().ToArray());
            LegalOpenTradeClosings = Array.AsReadOnly(commands.OfType<CloseOpenTradeCommand>().ToArray());
            LegalDomesticTradeResponses = Array.AsReadOnly(commands.OfType<RespondDomesticTradeCommand>().ToArray());
            LegalBanditTargets = Array.AsReadOnly(LegalBanditMoves.Select(command => command.Target).Distinct().ToArray());
            RequiredDiscard = LegalDiscards.Count == 0 ? 0 : LegalDiscards[0].Resources.Values.Sum();
            CanTrade = LegalTrades.Count > 0 || LegalDomesticTradeProposals.Count > 0;
            BuildOptions = Array.AsReadOnly(new[]
            {
                BuildOption(HudBuildKind.Road, view.Rules.RoadCost, LegalBuildRoadTargets.Count > 0),
                BuildOption(HudBuildKind.Village, view.Rules.SettlementCost, LegalBuildSettlementTargets.Count > 0),
                BuildOption(HudBuildKind.Town, view.Rules.CityCost, CanUpgradeCity),
                BuildOption(HudBuildKind.DevelopmentCard, view.Rules.DevelopmentCardCost, CanBuyDevelopmentCard)
            });
            DevelopmentCards = Array.AsReadOnly(CardOrder
                .Select(type => new HudDevelopmentCard(type, Count(view.OwnDevelopmentCards, type), Count(view.OwnNewDevelopmentCards, type), CanPlay(type)))
                .Where(card => card.Count > 0)
                .ToArray());
            _maritimeRatios = ComputeMaritimeRatios(view);
        }

        public PlayerId Viewer { get; }
        public GamePhase Phase { get; }
        public PlayerId CurrentPlayer { get; }
        public PlayerId ActivePlayer { get; }
        public int SetupRound { get; }
        public int SetupSeatIndex { get; }
        public PlayerId? Winner { get; }
        /// <summary>The viewer's own victory points, including hidden landmarks.</summary>
        public int VictoryPoints { get; }
        public int VictoryPointTarget { get; }
        public bool IsGameOver { get; }
        public RulesConfig Rules { get; }
        /// <summary>Every seat in seat order, including the viewer.</summary>
        public IReadOnlyList<PublicPlayerView> Players { get; }
        public IReadOnlyList<PublicPlayerView> Opponents { get; }
        /// <summary>Seats ordered by public victory points (descending), ties by seat order.</summary>
        public IReadOnlyList<PublicPlayerView> Standings { get; }
        public PlayerId? LongestRoadHolder { get; }
        public PlayerId? LargestGuardHolder { get; }
        public DomesticTradeOffer? PendingDomesticTrade { get; }
        public OpenTradeOffer? PendingOpenTrade { get; }
        public AxialCoord BanditPosition { get; }
        public IReadOnlyDictionary<ResourceType, int> Resources { get; }
        public IReadOnlyDictionary<ResourceType, int> BankCards { get; }
        public int HandSize { get; }
        public IReadOnlyList<GameCommand> LegalCommands { get; }
        public IReadOnlyList<BoardVertexId> LegalSettlementTargets { get; }
        public IReadOnlyList<BoardEdgeId> LegalRoadTargets { get; }
        public IReadOnlyList<BoardVertexId> LegalBuildSettlementTargets { get; }
        public IReadOnlyList<BoardEdgeId> LegalBuildRoadTargets { get; }
        public IReadOnlyList<BoardVertexId> LegalTownTargets { get; }
        public bool CanRoll { get; }
        public bool CanEndTurn { get; }
        public bool CanBuyDevelopmentCard { get; }
        public bool CanUpgradeCity { get; }
        public bool CanTrade { get; }
        public int RequiredDiscard { get; }
        public IReadOnlyList<HudBuildOption> BuildOptions { get; }
        public IReadOnlyList<HudDevelopmentCard> DevelopmentCards { get; }
        public IReadOnlyList<MaritimeTradeCommand> LegalTrades { get; }
        public IReadOnlyList<DiscardResourcesCommand> LegalDiscards { get; }
        public IReadOnlyList<MoveBanditCommand> LegalBanditMoves { get; }
        public IReadOnlyList<PlayKnightCommand> LegalKnights { get; }
        public IReadOnlyList<PlayRoadBuildingCommand> LegalRoadBuildingCards { get; }
        public IReadOnlyList<PlayYearOfPlentyCommand> LegalYearOfPlentyCards { get; }
        public IReadOnlyList<PlayMonopolyCommand> LegalMonopolyCards { get; }
        public IReadOnlyList<ProposeDomesticTradeCommand> LegalDomesticTradeProposals { get; }
        public IReadOnlyList<RespondDomesticTradeCommand> LegalDomesticTradeResponses { get; }
        public IReadOnlyList<ProposeOpenTradeCommand> LegalOpenTradeProposals { get; }
        /// <summary>Ways to settle the viewer's own offer to everyone: one per rival who accepted, and withdrawing it.</summary>
        public IReadOnlyList<CloseOpenTradeCommand> LegalOpenTradeClosings { get; }
        public IReadOnlyList<AxialCoord> LegalBanditTargets { get; }

        public static GameHudModel Create(PlayerView view, IReadOnlyList<GameCommand> legalCommands)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (legalCommands == null) throw new ArgumentNullException(nameof(legalCommands));
            return new GameHudModel(view, legalCommands);
        }

        /// <summary>The viewer's resource count (0 when absent).</summary>
        public int ResourceCount(ResourceType resource) => Resources.TryGetValue(resource, out var amount) ? amount : 0;

        public HudBuildOption BuildOption(HudBuildKind kind) => BuildOptions.First(option => option.Kind == kind);

        /// <summary>Cards the viewer must give the bank for one card of another resource (4, 3 with a generic harbor, 2 with a matching harbor).</summary>
        public int MaritimeRatio(ResourceType give) => _maritimeRatios[give];

        /// <summary>Commands whose targets the board should highlight for <paramref name="mode"/>.</summary>
        public IReadOnlyList<GameCommand> HighlightsFor(HudBuildMode mode) => HudHighlights.Select(LegalCommands, Phase, mode);

        public PublicPlayerView? Player(PlayerId player) => Players.FirstOrDefault(entry => entry.Id == player);

        private HudBuildOption BuildOption(HudBuildKind kind, ResourceCost cost, bool isLegal)
        {
            var amounts = ResourceOrder.Where(resource => cost[resource] > 0).ToDictionary(resource => resource, resource => cost[resource]);
            var affordable = amounts.All(pair => ResourceCount(pair.Key) >= pair.Value);
            return new HudBuildOption(kind, new System.Collections.ObjectModel.ReadOnlyDictionary<ResourceType, int>(amounts), affordable, isLegal);
        }

        private bool CanPlay(DevelopmentCardType type)
        {
            switch (type)
            {
                case DevelopmentCardType.Knight: return LegalKnights.Count > 0;
                case DevelopmentCardType.RoadBuilding: return LegalRoadBuildingCards.Count > 0;
                case DevelopmentCardType.YearOfPlenty: return LegalYearOfPlentyCards.Count > 0;
                case DevelopmentCardType.Monopoly: return LegalMonopolyCards.Count > 0;
                default: return false;
            }
        }

        private static int Count(IReadOnlyDictionary<DevelopmentCardType, int>? cards, DevelopmentCardType type) =>
            cards != null && cards.TryGetValue(type, out var count) ? count : 0;

        private static Dictionary<ResourceType, int> ComputeMaritimeRatios(PlayerView view)
        {
            var ratios = ResourceOrder.ToDictionary(resource => resource, _ => 4);
            var own = view.Players.FirstOrDefault(player => player.Id == view.Viewer);
            if (own == null) return ratios;
            var buildings = own.Settlements.Concat(own.Cities).ToArray();
            foreach (var harbor in view.Board.Harbors)
            {
                var slot = harbor.Slot;
                var owned = buildings.Any(vertex => Touches(vertex, slot.A) && Touches(vertex, slot.B));
                if (!owned) continue;
                if (harbor.Type == HarborType.Specific && harbor.Resource.HasValue)
                    ratios[harbor.Resource.Value] = Math.Min(ratios[harbor.Resource.Value], 2);
                else if (harbor.Type == HarborType.Generic)
                    foreach (var resource in ResourceOrder) ratios[resource] = Math.Min(ratios[resource], 3);
            }
            return ratios;
        }

        private static bool Touches(BoardVertexId vertex, AxialCoord hex) => vertex.A == hex || vertex.B == hex || vertex.C == hex;
    }
}
