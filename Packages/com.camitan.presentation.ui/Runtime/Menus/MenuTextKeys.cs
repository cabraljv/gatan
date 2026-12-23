using System;

namespace Camitan.Presentation.UI
{
    /// <summary>Localization keys owned by the main menu, new game, and options screens.</summary>
    public static class MenuTextKeys
    {
        public const string MainContinue = "menu.main.continue";
        public const string MainNewGame = "menu.main.newGame";
        public const string MainOptions = "menu.main.options";
        public const string MainQuit = "menu.main.quit";
        /// <summary>Footer line; {0} = application version.</summary>
        public const string MainFooter = "menu.main.footer";

        public const string NewGameTitle = "menu.newGame.title";
        public const string NewGameBoard = "menu.newGame.board";
        public const string BoardStarter = "menu.newGame.board.starter";
        public const string BoardStarterHint = "menu.newGame.board.starter.hint";
        public const string BoardBalancedRandom = "menu.newGame.board.balancedRandom";
        public const string BoardBalancedRandomHint = "menu.newGame.board.balancedRandom.hint";
        public const string NewGameSeed = "menu.newGame.seed";
        public const string NewGameSeedHint = "menu.newGame.seed.hint";
        public const string NewGameVictoryPointTarget = "menu.newGame.victoryPointTarget";
        public const string NewGameRivals = "menu.newGame.rivals";
        public const string NewGamePlayerHint = "menu.newGame.playerHint";
        public const string NewGameStart = "menu.newGame.start";

        public const string RivalBalanced = "menu.rival.balanced";
        public const string RivalBalancedHint = "menu.rival.balanced.hint";
        public const string RivalBuilder = "menu.rival.builder";
        public const string RivalBuilderHint = "menu.rival.builder.hint";
        public const string RivalMerchant = "menu.rival.merchant";
        public const string RivalMerchantHint = "menu.rival.merchant.hint";
        public const string RivalWarlord = "menu.rival.warlord";
        public const string RivalWarlordHint = "menu.rival.warlord.hint";

        public const string OptionsTitle = "menu.options.title";
        public const string OptionsLanguage = "menu.options.language";
        public const string OptionsAnimationSpeed = "menu.options.animationSpeed";
        public const string OptionsSpeedOne = "menu.options.animationSpeed.one";
        public const string OptionsSpeedTwo = "menu.options.animationSpeed.two";
        public const string OptionsQuality = "menu.options.quality";
        public const string OptionsQualityPc = "menu.options.quality.pc";
        public const string OptionsQualityMobile = "menu.options.quality.mobile";
        public const string OptionsActionCamera = "menu.options.actionCamera";
        public const string OptionsSound = "menu.options.sound";
        public const string OptionsFullscreen = "menu.options.fullscreen";

        public static string ForBoard(BoardKind board) => board switch
        {
            BoardKind.Starter => BoardStarter,
            BoardKind.BalancedRandom => BoardBalancedRandom,
            _ => throw new ArgumentOutOfRangeException(nameof(board), board, null)
        };

        public static string HintForBoard(BoardKind board) => ForBoard(board) + ".hint";

        public static string ForRival(RivalStyle style) => style switch
        {
            RivalStyle.Balanced => RivalBalanced,
            RivalStyle.Builder => RivalBuilder,
            RivalStyle.Merchant => RivalMerchant,
            RivalStyle.Warlord => RivalWarlord,
            _ => throw new ArgumentOutOfRangeException(nameof(style), style, null)
        };

        public static string HintForRival(RivalStyle style) => ForRival(style) + ".hint";
    }
}
