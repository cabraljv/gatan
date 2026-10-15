namespace Camitan.Presentation.UI
{
    /// <summary>Stable keys required by the Unity Localization collection named "Camitan UI".</summary>
    public static class GameHudTextKeys
    {
        public const string Turn = "hud.turn";
        public const string Resources = "hud.resources";
        public const string Opponents = "hud.opponents";
        public const string PhaseSetup = "phase.setup";
        public const string PhaseAwaitingRoll = "phase.awaitingRoll";
        public const string PhaseMain = "phase.main";
        public const string PhaseGameOver = "phase.gameOver";
        public const string StatusYourTurn = "status.yourTurn";
        public const string StatusWaiting = "status.waiting";
        public const string StatusSelectSettlement = "status.selectSettlement";
        public const string StatusSelectRoad = "status.selectRoad";
        public const string StatusActionRejected = "status.actionRejected";
        public const string StatusFinished = "status.finished";
        public const string ActionRoll = "action.roll";
        public const string ActionEndTurn = "action.endTurn";
        public const string ActionSetupSettlement = "action.setupSettlement";
        public const string ActionSetupRoad = "action.setupRoad";
        public const string ActionBuildSettlement = "action.buildSettlement";
        public const string ActionBuildRoad = "action.buildRoad";
        public const string ActionUpgradeCity = "action.upgradeCity";
        public const string ActionBuyDevelopment = "action.buyDevelopment";
        public const string ActionTrade = "action.trade";
        public const string ActionDiscard = "action.discard";
        public const string ActionMoveBandit = "action.moveBandit";
        public const string ActionPlayKnight = "action.playKnight";
        public const string ActionPlayRoadBuilding = "action.playRoadBuilding";
        public const string ActionPlayYearOfPlenty = "action.playYearOfPlenty";
        public const string ActionPlayMonopoly = "action.playMonopoly";
        public const string ActionDomesticTradeOffer = "action.domesticTradeOffer";
        public const string ActionAcceptTrade = "action.acceptTrade";
        public const string ActionRejectTrade = "action.rejectTrade";
        public const string StatusSelectHex = "status.selectHex";
        public const string StatusSelectVictim = "status.selectVictim";
        public const string PlayerName = CommonTextKeys.PlayerSeat;
        public const string BanditHex = "bandit.hex";
        public const string ResourceExchange = "resource.exchange";
        public const string ResourceCount = "resource.count";
        public const string ActionStealFrom = "action.stealFrom";
        public const string PauseTitle = "menu.pauseTitle";
        public const string Pause = "menu.pause";
        public const string Resume = "menu.resume";
        public const string Save = "menu.save";
        public const string ResourceWood = CommonTextKeys.ResourceWood;
        public const string ResourceBrick = CommonTextKeys.ResourceBrick;
        public const string ResourceWool = CommonTextKeys.ResourceWool;
        public const string ResourceGrain = CommonTextKeys.ResourceGrain;
        public const string ResourceOre = CommonTextKeys.ResourceOre;
        public const string OpponentName = "player.opponentName";
        public const string OpponentCards = "player.cardCount";
        public const string TradeFormat = "trade.format";
        public const string ResultWinner = "result.winner";
        public const string ResultVictoryPoints = "result.victoryPoints";
        public const string ResourceFormat = "resource.format";
        public const string English = CommonTextKeys.LanguageEnglish;
        public const string Portuguese = CommonTextKeys.LanguagePortuguese;
        public const string AnimationTitle = "animation.title";
        public const string AnimationPauseToggle = "animation.pauseToggle";
        public const string AnimationSpeedOne = "animation.speedOne";
        public const string AnimationSpeedTwo = "animation.speedTwo";
        public const string AnimationSkipAll = "animation.skipAll";

        public static string ForResource(Game.Board.ResourceType resource)
        {
            switch (resource)
            {
                case Camitan.Game.Board.ResourceType.Wood: return ResourceWood;
                case Camitan.Game.Board.ResourceType.Brick: return ResourceBrick;
                case Camitan.Game.Board.ResourceType.Wool: return ResourceWool;
                case Camitan.Game.Board.ResourceType.Grain: return ResourceGrain;
                case Camitan.Game.Board.ResourceType.Ore: return ResourceOre;
                default: return ResourceFormat;
            }
        }
    }
}
