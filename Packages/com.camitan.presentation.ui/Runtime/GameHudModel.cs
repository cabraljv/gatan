using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using Camitan.Session;

namespace Camitan.Presentation.UI
{
    /// <summary>A read-only presentation projection built exclusively from the session's scoped view and legal commands.</summary>
    public sealed class GameHudModel
    {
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
            Opponents = Array.AsReadOnly(view.Players.Where(player => player.Id != view.Viewer).ToArray());
            Resources = view.OwnResources;
            BankCards = view.BankCards;
            LegalCommands = Array.AsReadOnly(commands.ToArray());
            LegalSettlementTargets = Array.AsReadOnly(commands.OfType<PlaceSetupSettlementCommand>().Select(command => command.Vertex).ToArray());
            LegalRoadTargets = Array.AsReadOnly(commands.OfType<PlaceSetupRoadCommand>().Select(command => command.Edge).ToArray());
            LegalBuildSettlementTargets = Array.AsReadOnly(commands.OfType<BuildSettlementCommand>().Select(command => command.Vertex).ToArray());
            LegalBuildRoadTargets = Array.AsReadOnly(commands.OfType<BuildRoadCommand>().Select(command => command.Edge).ToArray());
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
            LegalDomesticTradeResponses = Array.AsReadOnly(commands.OfType<RespondDomesticTradeCommand>().ToArray());
            LegalBanditTargets = Array.AsReadOnly(LegalBanditMoves.Select(command => command.Target).Distinct().ToArray());
        }

        public PlayerId Viewer { get; }
        public GamePhase Phase { get; }
        public PlayerId CurrentPlayer { get; }
        public PlayerId ActivePlayer { get; }
        public int SetupRound { get; }
        public int SetupSeatIndex { get; }
        public PlayerId? Winner { get; }
        public int VictoryPoints { get; }
        public bool IsGameOver { get; }
        public IReadOnlyList<PublicPlayerView> Opponents { get; }
        public IReadOnlyDictionary<ResourceType, int> Resources { get; }
        public IReadOnlyDictionary<ResourceType, int> BankCards { get; }
        public IReadOnlyList<GameCommand> LegalCommands { get; }
        public IReadOnlyList<BoardVertexId> LegalSettlementTargets { get; }
        public IReadOnlyList<BoardEdgeId> LegalRoadTargets { get; }
        public IReadOnlyList<BoardVertexId> LegalBuildSettlementTargets { get; }
        public IReadOnlyList<BoardEdgeId> LegalBuildRoadTargets { get; }
        public bool CanRoll { get; }
        public bool CanEndTurn { get; }
        public bool CanBuyDevelopmentCard { get; }
        public bool CanUpgradeCity { get; }
        public IReadOnlyList<MaritimeTradeCommand> LegalTrades { get; }
        public IReadOnlyList<DiscardResourcesCommand> LegalDiscards { get; }
        public IReadOnlyList<MoveBanditCommand> LegalBanditMoves { get; }
        public IReadOnlyList<PlayKnightCommand> LegalKnights { get; }
        public IReadOnlyList<PlayRoadBuildingCommand> LegalRoadBuildingCards { get; }
        public IReadOnlyList<PlayYearOfPlentyCommand> LegalYearOfPlentyCards { get; }
        public IReadOnlyList<PlayMonopolyCommand> LegalMonopolyCards { get; }
        public IReadOnlyList<ProposeDomesticTradeCommand> LegalDomesticTradeProposals { get; }
        public IReadOnlyList<RespondDomesticTradeCommand> LegalDomesticTradeResponses { get; }
        public IReadOnlyList<Camitan.Foundation.Geometry.AxialCoord> LegalBanditTargets { get; }

        public static GameHudModel Create(PlayerView view, IReadOnlyList<GameCommand> legalCommands)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (legalCommands == null) throw new ArgumentNullException(nameof(legalCommands));
            return new GameHudModel(view, legalCommands);
        }
    }
}
