namespace Camitan.Presentation.UI
{
    /// <summary>
    /// In-match HUD keys in the "Camitan UI" table. Resources, cards, pieces, player names, badges, VP and generic
    /// buttons are shared and live in <see cref="CommonTextKeys"/>. Defaults: <see cref="HudStrings"/>.
    /// </summary>
    public static class GameHudTextKeys
    {
        // Prompt banner
        /// <summary>{0} = setup round (1-based).</summary>
        public const string PromptSetupVillage = "hud.prompt.setupVillage";
        /// <summary>{0} = setup round (1-based).</summary>
        public const string PromptSetupRoad = "hud.prompt.setupRoad";
        public const string PromptRoll = "hud.prompt.roll";
        public const string PromptMain = "hud.prompt.main";
        public const string PromptBuildRoad = "hud.prompt.buildRoad";
        public const string PromptBuildVillage = "hud.prompt.buildVillage";
        public const string PromptUpgradeTown = "hud.prompt.upgradeTown";
        public const string PromptRoadCrew = "hud.prompt.roadCrew";
        public const string PromptMoveBandit = "hud.prompt.moveBandit";
        public const string PromptChooseVictim = "hud.prompt.chooseVictim";
        /// <summary>{0} = cards to discard.</summary>
        public const string PromptDiscard = "hud.prompt.discard";
        /// <summary>{0} = proposer name.</summary>
        public const string PromptTradeOffer = "hud.prompt.tradeOffer";
        /// <summary>{0} = player being waited for.</summary>
        public const string PromptWaiting = "hud.prompt.waiting";
        /// <summary>{0} = winner name.</summary>
        public const string PromptGameOver = "hud.prompt.gameOver";

        // Action area and controls
        public const string ActionRoll = "hud.action.roll";
        public const string ActionEndTurn = "hud.action.endTurn";
        public const string ActionBuyCard = "hud.action.buyCard";
        public const string ActionTrade = "hud.action.trade";
        public const string ActionMenu = "hud.action.menu";
        public const string ActionPlay = "hud.action.play";
        public const string TooltipBuildRoad = "hud.tooltip.buildRoad";
        public const string TooltipBuildVillage = "hud.tooltip.buildVillage";
        public const string TooltipUpgradeTown = "hud.tooltip.upgradeTown";
        public const string TooltipBuyCard = "hud.tooltip.buyCard";
        public const string TooltipAnimationPause = "hud.tooltip.animationPause";
        public const string TooltipAnimationResume = "hud.tooltip.animationResume";
        public const string TooltipSpeedOne = "hud.tooltip.speedOne";
        public const string TooltipSpeedTwo = "hud.tooltip.speedTwo";
        public const string TooltipSkip = "hud.tooltip.skip";
        public const string TooltipHandSize = "hud.tooltip.handSize";
        public const string TooltipDevelopmentCards = "hud.tooltip.developmentCards";
        public const string TooltipGuardsPlayed = "hud.tooltip.guardsPlayed";
        public const string TooltipRoadLength = "hud.tooltip.roadLength";

        // Hand, dice, log
        public const string DevelopmentCardsTitle = "hud.hand.developmentCards";
        /// <summary>{0} = cards bought this turn (playable next turn).</summary>
        public const string DevelopmentCardNew = "hud.hand.newCard";
        public const string LogTitle = "hud.log.title";
        public const string LogEmpty = "hud.log.empty";

        /// <summary>Button over a close-up: finish this action and return to the board.</summary>
        public const string ActionSkipShot = "hud.action.skipShot";
        public const string TooltipCamera = "hud.tooltip.camera";
        public const string TooltipFullscreen = "hud.tooltip.fullscreen";
        public const string TooltipZoomIn = "hud.tooltip.zoomIn";
        public const string TooltipZoomOut = "hud.tooltip.zoomOut";
        /// <summary>{0} = whose actions the camera shows.</summary>
        public const string MessageCamera = "hud.message.camera";

        /// <summary>Shown on the paw pad while another seat plays.</summary>
        public const string ActionWait = "hud.action.wait";
        /// <summary>Shown on the paw pad while the board waits for the human to pick a target.</summary>
        public const string ActionChoose = "hud.action.choose";
        /// <summary>Label of the held development cards pile.</summary>
        public const string ActionCards = "hud.action.cards";

        // Trade modal
        public const string TradeWith = "hud.trade.with";
        public const string PromptOpenTradeWait = "hud.prompt.openTradeWait";
        public const string PromptOpenTradeChoose = "hud.prompt.openTradeChoose";
        public const string TradeEveryone = "hud.trade.everyone";
        public const string TradeProposeEveryone = "hud.trade.proposeEveryone";
        public const string OpenTradeThinking = "hud.openTrade.thinking";
        public const string OpenTradeDeclined = "hud.openTrade.declined";
        public const string OpenTradeChoose = "hud.openTrade.choose";
        public const string OpenTradeWithdraw = "hud.openTrade.withdraw";
        public const string LogOpenTradeProposed = "hud.log.openTradeProposed";
        public const string LogOpenTradeDone = "hud.log.openTradeDone";
        public const string LogOpenTradeNobody = "hud.log.openTradeNobody";
        public const string LogOpenTradeWithdrawn = "hud.log.openTradeWithdrawn";
        public const string TradeBank = "hud.trade.bank";
        /// <summary>{0} = rival name.</summary>
        public const string TradeProposeTo = "hud.trade.proposeTo";
        public const string TradeBankConfirm = "hud.trade.bankConfirm";
        /// <summary>{0} given amount, {1} given resource, {2} received amount, {3} received resource.</summary>
        public const string TradeSummary = "hud.trade.summary";
        public const string TradeNoDomestic = "hud.trade.noDomestic";
        public const string TradeGive = "hud.trade.give";
        public const string TradeGet = "hud.trade.get";

        // Decision modals
        public const string DiscardTitle = "hud.discard.title";
        /// <summary>{0} = selected, {1} = required.</summary>
        public const string DiscardProgress = "hud.discard.progress";
        public const string VictimTitle = "hud.victim.title";
        /// <summary>{0} = cards in hand.</summary>
        public const string VictimHand = "hud.victim.hand";
        public const string BountifulYearChoose = "hud.bountifulYear.choose";
        public const string MonopolyChoose = "hud.monopoly.choose";
        public const string IncomingReceive = "hud.incoming.receive";
        public const string IncomingGive = "hud.incoming.give";
        public const string IncomingAccept = "hud.incoming.accept";
        public const string IncomingDecline = "hud.incoming.decline";

        // Game over and pause
        /// <summary>{0} = winner name.</summary>
        public const string GameOverWinner = "hud.gameOver.winner";
        public const string GameOverStandings = "hud.gameOver.standings";
        public const string GameOverPlayAgain = "hud.gameOver.playAgain";
        public const string MainMenu = "hud.menu.mainMenu";
        public const string PauseTitle = "hud.pause.title";
        public const string PauseResume = "hud.pause.resume";
        public const string PauseSave = "hud.pause.save";
        public const string PauseOptions = "hud.pause.options";
        public const string PauseQuit = "hud.pause.quit";
        public const string PauseTitleOnline = "hud.pause.titleOnline";
        public const string LeaveMatch = "hud.pause.leaveMatch";
        public const string GameOverFindAnother = "hud.gameOver.findAnother";
        public const string OnlineReconnecting = "hud.online.reconnecting";
        public const string OnlineSeatAway = "hud.online.seatAway";
        public const string OnlineSeatBack = "hud.online.seatBack";
        public const string OnlineSeatLeft = "hud.online.seatLeft";
        public const string MessageSaved = "hud.message.saved";
        public const string MessageSaveFailed = "hud.message.saveFailed";
        public const string MessageActionRejected = "hud.message.actionRejected";

        // Game log lines; {0} is always the acting player's name unless noted.
        /// <summary>{0} amount, {1} resource name.</summary>
        public const string LogAmount = "hud.log.amount";
        public const string LogSetupVillage = "hud.log.setupVillage";
        public const string LogSetupRoad = "hud.log.setupRoad";
        /// <summary>{1} = resource list.</summary>
        public const string LogStartingResources = "hud.log.startingResources";
        /// <summary>{0} = first player.</summary>
        public const string LogSetupComplete = "hud.log.setupComplete";
        /// <summary>{1} total, {2} first die, {3} second die.</summary>
        public const string LogDiceRolled = "hud.log.diceRolled";
        /// <summary>{1} = resource list.</summary>
        public const string LogProduced = "hud.log.produced";
        public const string LogRoadBuilt = "hud.log.roadBuilt";
        public const string LogVillageBuilt = "hud.log.villageBuilt";
        public const string LogTownBuilt = "hud.log.townBuilt";
        public const string LogCardBought = "hud.log.cardBought";
        /// <summary>{1} = card name (only shown for the human's own purchases).</summary>
        public const string LogCardBoughtOwn = "hud.log.cardBoughtOwn";
        /// <summary>{1} = card name.</summary>
        public const string LogCardPlayed = "hud.log.cardPlayed";
        /// <summary>{1} ratio, {2} given resource, {3} received resource.</summary>
        public const string LogMaritimeTrade = "hud.log.maritimeTrade";
        /// <summary>{1} = resource list.</summary>
        public const string LogDiscarded = "hud.log.discarded";
        public const string LogBanditMoved = "hud.log.banditMoved";
        /// <summary>{1} = victim.</summary>
        public const string LogStole = "hud.log.stole";
        /// <summary>{1} = victim, {2} = resource (only when the human is involved).</summary>
        public const string LogStoleResource = "hud.log.stoleResource";
        /// <summary>{1} = resource list.</summary>
        public const string LogBountifulYear = "hud.log.bountifulYear";
        /// <summary>{1} amount, {2} resource.</summary>
        public const string LogMonopoly = "hud.log.monopoly";
        /// <summary>{1} = roads placed.</summary>
        public const string LogRoadCrewFinished = "hud.log.roadCrewFinished";
        /// <summary>{1} offered amount, {2} offered resource, {3} target, {4} requested amount, {5} requested resource.</summary>
        public const string LogTradeProposed = "hud.log.tradeProposed";
        /// <summary>{0} = responding player.</summary>
        public const string LogTradeAccepted = "hud.log.tradeAccepted";
        /// <summary>{0} = responding player.</summary>
        public const string LogTradeDeclined = "hud.log.tradeDeclined";
        /// <summary>{0} = player whose turn starts.</summary>
        public const string LogTurnStarted = "hud.log.turnStarted";
        /// <summary>{1} = victory points.</summary>
        public const string LogWon = "hud.log.won";
        public const string LogLongestRoadGained = "hud.log.longestRoadGained";
        public const string LogLargestGuardGained = "hud.log.largestGuardGained";
        public const string LogLongestRoadLost = "hud.log.longestRoadLost";
        public const string LogLargestGuardLost = "hud.log.largestGuardLost";
    }
}
