#nullable enable
using System.Linq;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>The top-center banner text: what the human should do now.</summary>
    public static class HudPrompt
    {
        public static HudText For(GameHudModel model, HudBuildMode mode, HudSeats seats, bool choosingVictim = false)
        {
            if (model.IsGameOver)
                return model.Winner.HasValue
                    ? new HudText(GameHudTextKeys.PromptGameOver, seats.NameOf(model.Winner.Value))
                    : new HudText(GameHudTextKeys.PromptGameOver, string.Empty);
            if (model.LegalCommands.Count == 0)
            {
                var waitingFor = model.Phase == GamePhase.AwaitingTradeResponse && model.PendingDomesticTrade != null
                    ? model.PendingDomesticTrade.Target
                    : model.CurrentPlayer;
                return new HudText(GameHudTextKeys.PromptWaiting, seats.NameOf(waitingFor));
            }
            if (model.LegalSettlementTargets.Count > 0) return new HudText(GameHudTextKeys.PromptSetupVillage, model.SetupRound + 1);
            if (model.LegalRoadTargets.Count > 0) return new HudText(GameHudTextKeys.PromptSetupRoad, model.SetupRound + 1);
            if (model.LegalDiscards.Count > 0) return new HudText(GameHudTextKeys.PromptDiscard, model.RequiredDiscard);
            if (model.LegalBanditMoves.Count > 0)
                return new HudText(choosingVictim ? GameHudTextKeys.PromptChooseVictim : GameHudTextKeys.PromptMoveBandit);
            if (model.LegalOpenTradeClosings.Count > 0)
                return new HudText(model.Phase == GamePhase.ChoosingTradePartner ? GameHudTextKeys.PromptOpenTradeChoose : GameHudTextKeys.PromptOpenTradeWait);
            if (model.LegalDomesticTradeResponses.Count > 0 && model.PendingDomesticTrade != null)
                return new HudText(GameHudTextKeys.PromptTradeOffer, seats.NameOf(model.PendingDomesticTrade.Proposer));
            if (model.Phase == GamePhase.PlayingRoadBuilding) return new HudText(GameHudTextKeys.PromptRoadCrew);
            if (model.CanRoll) return new HudText(GameHudTextKeys.PromptRoll);
            switch (mode)
            {
                case HudBuildMode.Road: return new HudText(GameHudTextKeys.PromptBuildRoad);
                case HudBuildMode.Village: return new HudText(GameHudTextKeys.PromptBuildVillage);
                case HudBuildMode.Town: return new HudText(GameHudTextKeys.PromptUpgradeTown);
                default: return new HudText(GameHudTextKeys.PromptMain);
            }
        }
    }
}
