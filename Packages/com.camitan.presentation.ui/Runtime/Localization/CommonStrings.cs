using System.Collections.Generic;

namespace Camitan.Presentation.UI
{
    /// <summary>EN and PT-BR defaults for <see cref="CommonTextKeys"/>; terms follow .docs/glossary.md.</summary>
    public static class CommonStrings
    {
        public static UiStringSet Set { get; } = new UiStringSet("Common", English(), Portuguese());

        private static Dictionary<string, string> English() => new Dictionary<string, string>
        {
            [CommonTextKeys.ResourceWood] = "Wood",
            [CommonTextKeys.ResourceBrick] = "Brick",
            [CommonTextKeys.ResourceWool] = "Wool",
            [CommonTextKeys.ResourceGrain] = "Grain",
            [CommonTextKeys.ResourceOre] = "Ore",
            [CommonTextKeys.CardGuard] = "Guard",
            [CommonTextKeys.CardLandmark] = "Landmark",
            [CommonTextKeys.CardRoadCrew] = "Road crew",
            [CommonTextKeys.CardBountifulYear] = "Bountiful year",
            [CommonTextKeys.CardMonopoly] = "Monopoly",
            [CommonTextKeys.CardGuardHint] = "Move the bandit and steal one card. Counts toward the largest guard.",
            [CommonTextKeys.CardLandmarkHint] = "Worth 1 hidden victory point.",
            [CommonTextKeys.CardRoadCrewHint] = "Build 2 roads for free.",
            [CommonTextKeys.CardBountifulYearHint] = "Take any 2 resources from the bank.",
            [CommonTextKeys.CardMonopolyHint] = "Every player gives you all their cards of one resource.",
            [CommonTextKeys.PieceRoad] = "Road",
            [CommonTextKeys.PieceVillage] = "Village",
            [CommonTextKeys.PieceTown] = "Town",
            [CommonTextKeys.DevelopmentCard] = "Development card",
            [CommonTextKeys.PlayerYou] = "You",
            [CommonTextKeys.PlayerBot] = "{0}",
            [CommonTextKeys.PlayerSeat] = "Player {0}",
            [CommonTextKeys.PlayerColorRed] = "Red",
            [CommonTextKeys.PlayerColorBlue] = "Blue",
            [CommonTextKeys.PlayerColorYellow] = "Yellow",
            [CommonTextKeys.PlayerColorGreen] = "Green",
            [CommonTextKeys.LongestRoad] = "Longest road",
            [CommonTextKeys.LargestGuard] = "Largest guard",
            [CommonTextKeys.VictoryPoints] = "Victory points",
            [CommonTextKeys.VictoryPointsUnit] = "VP",
            [CommonTextKeys.VictoryPointsShort] = "{0} VP",
            [CommonTextKeys.LanguageEnglish] = "EN",
            [CommonTextKeys.LanguagePortuguese] = "PT",
            [CommonTextKeys.LanguageEnglishName] = "English",
            [CommonTextKeys.LanguagePortugueseName] = "Português (Brasil)",
            [CommonTextKeys.Back] = "Back",
            [CommonTextKeys.Confirm] = "Confirm",
            [CommonTextKeys.Cancel] = "Cancel",
            [CommonTextKeys.Close] = "Close",
            [CommonTextKeys.On] = "On",
            [CommonTextKeys.Off] = "Off"
        };

        private static Dictionary<string, string> Portuguese() => new Dictionary<string, string>
        {
            [CommonTextKeys.ResourceWood] = "Madeira",
            [CommonTextKeys.ResourceBrick] = "Tijolo",
            [CommonTextKeys.ResourceWool] = "Lã",
            [CommonTextKeys.ResourceGrain] = "Trigo",
            [CommonTextKeys.ResourceOre] = "Minério",
            [CommonTextKeys.CardGuard] = "Guarda",
            [CommonTextKeys.CardLandmark] = "Monumento",
            [CommonTextKeys.CardRoadCrew] = "Construtores",
            [CommonTextKeys.CardBountifulYear] = "Ano farto",
            [CommonTextKeys.CardMonopoly] = "Monopólio",
            [CommonTextKeys.CardGuardHint] = "Mova o bandido e roube uma carta. Conta para a maior guarda.",
            [CommonTextKeys.CardLandmarkHint] = "Vale 1 ponto de vitória oculto.",
            [CommonTextKeys.CardRoadCrewHint] = "Construa 2 estradas de graça.",
            [CommonTextKeys.CardBountifulYearHint] = "Pegue 2 recursos quaisquer do banco.",
            [CommonTextKeys.CardMonopolyHint] = "Todos os jogadores lhe entregam todas as cartas de um recurso.",
            [CommonTextKeys.PieceRoad] = "Estrada",
            [CommonTextKeys.PieceVillage] = "Vila",
            [CommonTextKeys.PieceTown] = "Cidade",
            [CommonTextKeys.DevelopmentCard] = "Carta de desenvolvimento",
            [CommonTextKeys.PlayerYou] = "Você",
            [CommonTextKeys.PlayerBot] = "{0}",
            [CommonTextKeys.PlayerSeat] = "Jogador {0}",
            [CommonTextKeys.PlayerColorRed] = "Vermelho",
            [CommonTextKeys.PlayerColorBlue] = "Azul",
            [CommonTextKeys.PlayerColorYellow] = "Amarelo",
            [CommonTextKeys.PlayerColorGreen] = "Verde",
            [CommonTextKeys.LongestRoad] = "Maior estrada",
            [CommonTextKeys.LargestGuard] = "Maior guarda",
            [CommonTextKeys.VictoryPoints] = "Pontos de vitória",
            [CommonTextKeys.VictoryPointsUnit] = "PV",
            [CommonTextKeys.VictoryPointsShort] = "{0} PV",
            [CommonTextKeys.LanguageEnglish] = "EN",
            [CommonTextKeys.LanguagePortuguese] = "PT",
            [CommonTextKeys.LanguageEnglishName] = "English",
            [CommonTextKeys.LanguagePortugueseName] = "Português (Brasil)",
            [CommonTextKeys.Back] = "Voltar",
            [CommonTextKeys.Confirm] = "Confirmar",
            [CommonTextKeys.Cancel] = "Cancelar",
            [CommonTextKeys.Close] = "Fechar",
            [CommonTextKeys.On] = "Ligado",
            [CommonTextKeys.Off] = "Desligado"
        };
    }
}
