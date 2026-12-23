using System.Collections.Generic;

namespace Camitan.Presentation.UI
{
    /// <summary>EN and PT-BR defaults for the main menu, new game, and options screens.</summary>
    public static class MenuStrings
    {
        public static UiStringSet Set { get; } = new UiStringSet("Menus", English(), Portuguese());

        private static Dictionary<string, string> English() => new Dictionary<string, string>
        {
            [MenuTextKeys.MainContinue] = "Continue",
            [MenuTextKeys.MainNewGame] = "New game",
            [MenuTextKeys.MainOptions] = "Options",
            [MenuTextKeys.MainQuit] = "Quit",
            [MenuTextKeys.MainFooter] = "Version {0}",
            [MenuTextKeys.NewGameTitle] = "New game",
            [MenuTextKeys.NewGameBoard] = "Board",
            [MenuTextKeys.BoardStarter] = "Starter",
            [MenuTextKeys.BoardStarterHint] = "The classic beginner layout. Fair and easy to read.",
            [MenuTextKeys.BoardBalancedRandom] = "Balanced random",
            [MenuTextKeys.BoardBalancedRandomHint] = "A fresh island from the seed, with no hot spots.",
            [MenuTextKeys.NewGameSeed] = "Seed",
            [MenuTextKeys.NewGameSeedHint] = "Same seed, same island and dice.",
            [MenuTextKeys.NewGameVictoryPointTarget] = "Victory points to win",
            [MenuTextKeys.NewGameRivals] = "Rivals",
            [MenuTextKeys.NewGamePlayerHint] = "You play Red and take the first turn.",
            [MenuTextKeys.NewGameStart] = "Start",
            [MenuTextKeys.RivalBalanced] = "Balanced",
            [MenuTextKeys.RivalBalancedHint] = "Weighs every option and adapts to the board.",
            [MenuTextKeys.RivalBuilder] = "Builder",
            [MenuTextKeys.RivalBuilderHint] = "Expands fast with roads, villages, and towns.",
            [MenuTextKeys.RivalMerchant] = "Merchant",
            [MenuTextKeys.RivalMerchantHint] = "Trades often and hunts for good harbors.",
            [MenuTextKeys.RivalWarlord] = "Warlord",
            [MenuTextKeys.RivalWarlordHint] = "Plays guards and keeps the bandit on the leader.",
            [MenuTextKeys.OptionsTitle] = "Options",
            [MenuTextKeys.OptionsLanguage] = "Language",
            [MenuTextKeys.OptionsAnimationSpeed] = "Default animation speed",
            [MenuTextKeys.OptionsSpeedOne] = "1×",
            [MenuTextKeys.OptionsSpeedTwo] = "2×",
            [MenuTextKeys.OptionsQuality] = "Graphics quality",
            [MenuTextKeys.OptionsQualityPc] = "PC",
            [MenuTextKeys.OptionsQualityMobile] = "Mobile",
            [MenuTextKeys.OptionsActionCamera] = "Action camera",
            [MenuTextKeys.OptionsSound] = "Sound",
            [MenuTextKeys.OptionsFullscreen] = "Fullscreen"
        };

        private static Dictionary<string, string> Portuguese() => new Dictionary<string, string>
        {
            [MenuTextKeys.MainContinue] = "Continuar",
            [MenuTextKeys.MainNewGame] = "Novo jogo",
            [MenuTextKeys.MainOptions] = "Opções",
            [MenuTextKeys.MainQuit] = "Sair",
            [MenuTextKeys.MainFooter] = "Versão {0}",
            [MenuTextKeys.NewGameTitle] = "Novo jogo",
            [MenuTextKeys.NewGameBoard] = "Tabuleiro",
            [MenuTextKeys.BoardStarter] = "Inicial",
            [MenuTextKeys.BoardStarterHint] = "O mapa clássico para iniciantes. Justo e fácil de ler.",
            [MenuTextKeys.BoardBalancedRandom] = "Aleatório equilibrado",
            [MenuTextKeys.BoardBalancedRandomHint] = "Uma ilha nova a partir da semente, sem pontos quentes.",
            [MenuTextKeys.NewGameSeed] = "Semente",
            [MenuTextKeys.NewGameSeedHint] = "Mesma semente, mesma ilha e mesmos dados.",
            [MenuTextKeys.NewGameVictoryPointTarget] = "Pontos de vitória para vencer",
            [MenuTextKeys.NewGameRivals] = "Rivais",
            [MenuTextKeys.NewGamePlayerHint] = "Você joga com o Vermelho e começa a partida.",
            [MenuTextKeys.NewGameStart] = "Começar",
            [MenuTextKeys.RivalBalanced] = "Equilibrado",
            [MenuTextKeys.RivalBalancedHint] = "Pesa todas as opções e se adapta ao tabuleiro.",
            [MenuTextKeys.RivalBuilder] = "Construtor",
            [MenuTextKeys.RivalBuilderHint] = "Expande rápido com estradas, vilas e cidades.",
            [MenuTextKeys.RivalMerchant] = "Mercador",
            [MenuTextKeys.RivalMerchantHint] = "Negocia muito e procura bons portos.",
            [MenuTextKeys.RivalWarlord] = "Guerreiro",
            [MenuTextKeys.RivalWarlordHint] = "Joga guardas e mantém o bandido no líder.",
            [MenuTextKeys.OptionsTitle] = "Opções",
            [MenuTextKeys.OptionsLanguage] = "Idioma",
            [MenuTextKeys.OptionsAnimationSpeed] = "Velocidade padrão das animações",
            [MenuTextKeys.OptionsSpeedOne] = "1×",
            [MenuTextKeys.OptionsSpeedTwo] = "2×",
            [MenuTextKeys.OptionsQuality] = "Qualidade gráfica",
            [MenuTextKeys.OptionsQualityPc] = "PC",
            [MenuTextKeys.OptionsQualityMobile] = "Celular",
            [MenuTextKeys.OptionsActionCamera] = "Câmera nas ações",
            [MenuTextKeys.OptionsSound] = "Sons",
            [MenuTextKeys.OptionsFullscreen] = "Tela cheia"
        };
    }
}
