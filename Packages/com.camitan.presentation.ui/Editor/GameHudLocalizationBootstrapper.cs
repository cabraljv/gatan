using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Rules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Camitan.Presentation.UI.Editor
{
    /// <summary>Creates or updates the project's EN and PT-BR string tables required by the match HUD.</summary>
    public static class GameHudLocalizationBootstrapper
    {
        private const string AssetDirectory = "Assets/Camitan/Localization/UI";
        private const string SettingsPath = "Assets/Camitan/Localization/LocalizationSettings.asset";

        [MenuItem("Camitan/Localization/Install UI Tables")]
        public static void InstallUiTables()
        {
            EnsureDirectory("Assets/Camitan");
            EnsureDirectory("Assets/Camitan/Localization");
            EnsureDirectory(AssetDirectory);
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)
            {
                settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                    settings.name = "Camitan Localization Settings";
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                }
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            var english = FindOrCreateLocale("en", "Assets/Camitan/Localization/en.asset");
            var portuguese = FindOrCreateLocale("pt-BR", "Assets/Camitan/Localization/pt-BR.asset");
            var collection = LocalizationEditorSettings.GetStringTableCollection("Camitan UI")
                ?? LocalizationEditorSettings.CreateStringTableCollection("Camitan UI", AssetDirectory, new List<Locale> { english, portuguese });
            EnsureTable(collection, english, EnglishEntries());
            EnsureTable(collection, portuguese, PortugueseEntries());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Locale FindOrCreateLocale(string code, string path)
        {
            var existing = LocalizationEditorSettings.GetLocales().FirstOrDefault(locale => locale.Identifier.Code == code);
            if (existing != null) return existing;
            var locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, path);
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        private static void EnsureTable(StringTableCollection collection, Locale locale, IReadOnlyDictionary<string, string> entries)
        {
            var table = collection.GetTable(locale.Identifier) as StringTable
                ?? collection.AddNewTable(locale.Identifier) as StringTable;
            foreach (var pair in entries)
            {
                var entry = table!.GetEntry(pair.Key);
                if (entry == null) table.AddEntry(pair.Key, pair.Value);
                else entry.Value = pair.Value;
            }
            EditorUtility.SetDirty(table!);
            EditorUtility.SetDirty(table!.SharedData);
        }

        private static void EnsureDirectory(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureDirectory(parent);
            AssetDatabase.CreateFolder(parent!, name);
        }

        private static IReadOnlyDictionary<string, string> EnglishEntries() => new Dictionary<string, string>
        {
            [GameHudTextKeys.Turn] = "Player {0}'s turn",
            [GameHudTextKeys.Resources] = "Resources",
            [GameHudTextKeys.Opponents] = "Opponents",
            [GameHudTextKeys.PhaseSetup] = "Settlement and road setup",
            [GameHudTextKeys.PhaseAwaitingRoll] = "Roll the dice",
            [GameHudTextKeys.PhaseMain] = "Main phase",
            [GameHudTextKeys.PhaseGameOver] = "Match complete",
            [GameHudTextKeys.StatusYourTurn] = "Choose a legal action or select a highlighted board target.",
            [GameHudTextKeys.StatusWaiting] = "Waiting for the active player.",
            [GameHudTextKeys.StatusSelectSettlement] = "Select a highlighted vertex on the board.",
            [GameHudTextKeys.StatusSelectRoad] = "Select a highlighted edge on the board.",
            [GameHudTextKeys.StatusActionRejected] = "That action is no longer available.",
            [GameHudTextKeys.StatusFinished] = "The match is over.",
            [GameHudTextKeys.ActionRoll] = "Roll dice",
            [GameHudTextKeys.ActionEndTurn] = "End turn",
            [GameHudTextKeys.ActionSetupSettlement] = "Place settlement",
            [GameHudTextKeys.ActionSetupRoad] = "Place road",
            [GameHudTextKeys.ActionBuildSettlement] = "Build settlement",
            [GameHudTextKeys.ActionBuildRoad] = "Build road",
            [GameHudTextKeys.ActionUpgradeCity] = "Upgrade to city",
            [GameHudTextKeys.ActionBuyDevelopment] = "Buy development card",
            [GameHudTextKeys.ActionTrade] = "Trade",
            [GameHudTextKeys.ActionDiscard] = "Discard: {0}",
            [GameHudTextKeys.ActionMoveBandit] = "Move bandit",
            [GameHudTextKeys.ActionPlayKnight] = "Play Knight",
            [GameHudTextKeys.ActionPlayRoadBuilding] = "Play Road Building",
            [GameHudTextKeys.ActionPlayYearOfPlenty] = "Play Year of Plenty: {0} + {1}",
            [GameHudTextKeys.ActionPlayMonopoly] = "Play Monopoly: {0}",
            [GameHudTextKeys.ActionDomesticTradeOffer] = "Offer {1} {0} for {3} {2} to Player {4}",
            [GameHudTextKeys.ActionAcceptTrade] = "Accept trade",
            [GameHudTextKeys.ActionRejectTrade] = "Reject trade",
            [GameHudTextKeys.StatusSelectHex] = "Select a highlighted hex for the bandit.",
            [GameHudTextKeys.StatusSelectVictim] = "Choose a player to steal from.",
            [GameHudTextKeys.PlayerName] = "Player {0}",
            [GameHudTextKeys.BanditHex] = "Hex {0}, {1}",
            [GameHudTextKeys.ResourceCount] = "{0} × {1}",
            [GameHudTextKeys.ActionStealFrom] = "Steal from Player {0}",
            [GameHudTextKeys.ResourceExchange] = "{0} → {1}",
            [GameHudTextKeys.PauseTitle] = "Paused",
            [GameHudTextKeys.Pause] = "Pause",
            [GameHudTextKeys.Resume] = "Resume match",
            [GameHudTextKeys.Save] = "Save match",
            [GameHudTextKeys.ResourceWood] = "Wood",
            [GameHudTextKeys.ResourceBrick] = "Brick",
            [GameHudTextKeys.ResourceWool] = "Wool",
            [GameHudTextKeys.ResourceGrain] = "Grain",
            [GameHudTextKeys.ResourceOre] = "Ore",
            [GameHudTextKeys.OpponentName] = "Player {0}",
            [GameHudTextKeys.OpponentCards] = "{0} cards",
            [GameHudTextKeys.TradeFormat] = "{0} → {1}",
            [GameHudTextKeys.ResultWinner] = "Player {0} wins!",
            [GameHudTextKeys.ResultVictoryPoints] = "Victory points: {0}",
            [GameHudTextKeys.ResourceFormat] = "Resource",
            [GameHudTextKeys.English] = "EN",
            [GameHudTextKeys.Portuguese] = "PT",
            [GameHudTextKeys.AnimationTitle] = "Event animations",
            [GameHudTextKeys.AnimationPauseToggle] = "Pause / resume",
            [GameHudTextKeys.AnimationSpeedOne] = "1×",
            [GameHudTextKeys.AnimationSpeedTwo] = "2×",
            [GameHudTextKeys.AnimationSkipAll] = "Skip animations"
        };

        private static IReadOnlyDictionary<string, string> PortugueseEntries() => new Dictionary<string, string>
        {
            [GameHudTextKeys.Turn] = "Turno do jogador {0}",
            [GameHudTextKeys.Resources] = "Recursos",
            [GameHudTextKeys.Opponents] = "Oponentes",
            [GameHudTextKeys.PhaseSetup] = "Preparação de assentamentos e estradas",
            [GameHudTextKeys.PhaseAwaitingRoll] = "Role os dados",
            [GameHudTextKeys.PhaseMain] = "Fase principal",
            [GameHudTextKeys.PhaseGameOver] = "Partida concluída",
            [GameHudTextKeys.StatusYourTurn] = "Escolha uma ação legal ou selecione um alvo destacado no tabuleiro.",
            [GameHudTextKeys.StatusWaiting] = "Aguardando o jogador da vez.",
            [GameHudTextKeys.StatusSelectSettlement] = "Selecione um vértice destacado no tabuleiro.",
            [GameHudTextKeys.StatusSelectRoad] = "Selecione uma aresta destacada no tabuleiro.",
            [GameHudTextKeys.StatusActionRejected] = "Essa ação não está mais disponível.",
            [GameHudTextKeys.StatusFinished] = "A partida terminou.",
            [GameHudTextKeys.ActionRoll] = "Rolar dados",
            [GameHudTextKeys.ActionEndTurn] = "Encerrar turno",
            [GameHudTextKeys.ActionSetupSettlement] = "Colocar assentamento",
            [GameHudTextKeys.ActionSetupRoad] = "Colocar estrada",
            [GameHudTextKeys.ActionBuildSettlement] = "Construir assentamento",
            [GameHudTextKeys.ActionBuildRoad] = "Construir estrada",
            [GameHudTextKeys.ActionUpgradeCity] = "Melhorar para cidade",
            [GameHudTextKeys.ActionBuyDevelopment] = "Comprar carta de desenvolvimento",
            [GameHudTextKeys.ActionTrade] = "Trocar",
            [GameHudTextKeys.ActionDiscard] = "Descartar: {0}",
            [GameHudTextKeys.ActionMoveBandit] = "Mover o bandido",
            [GameHudTextKeys.ActionPlayKnight] = "Jogar Cavaleiro",
            [GameHudTextKeys.ActionPlayRoadBuilding] = "Jogar Construção de estradas",
            [GameHudTextKeys.ActionPlayYearOfPlenty] = "Jogar Ano de abundância: {0} + {1}",
            [GameHudTextKeys.ActionPlayMonopoly] = "Jogar Monopólio: {0}",
            [GameHudTextKeys.ActionDomesticTradeOffer] = "Oferecer {1} {0} por {3} {2} ao jogador {4}",
            [GameHudTextKeys.ActionAcceptTrade] = "Aceitar troca",
            [GameHudTextKeys.ActionRejectTrade] = "Recusar troca",
            [GameHudTextKeys.StatusSelectHex] = "Selecione um hexágono destacado para o bandido.",
            [GameHudTextKeys.StatusSelectVictim] = "Escolha um jogador para roubar.",
            [GameHudTextKeys.PlayerName] = "Jogador {0}",
            [GameHudTextKeys.BanditHex] = "Hexágono {0}, {1}",
            [GameHudTextKeys.ResourceCount] = "{0} × {1}",
            [GameHudTextKeys.ActionStealFrom] = "Roubar do jogador {0}",
            [GameHudTextKeys.ResourceExchange] = "{0} → {1}",
            [GameHudTextKeys.PauseTitle] = "Pausado",
            [GameHudTextKeys.Pause] = "Pausar",
            [GameHudTextKeys.Resume] = "Retomar partida",
            [GameHudTextKeys.Save] = "Salvar partida",
            [GameHudTextKeys.ResourceWood] = "Madeira",
            [GameHudTextKeys.ResourceBrick] = "Barro",
            [GameHudTextKeys.ResourceWool] = "Lã",
            [GameHudTextKeys.ResourceGrain] = "Trigo",
            [GameHudTextKeys.ResourceOre] = "Minério",
            [GameHudTextKeys.OpponentName] = "Jogador {0}",
            [GameHudTextKeys.OpponentCards] = "{0} cartas",
            [GameHudTextKeys.TradeFormat] = "{0} → {1}",
            [GameHudTextKeys.ResultWinner] = "O jogador {0} venceu!",
            [GameHudTextKeys.ResultVictoryPoints] = "Pontos de vitória: {0}",
            [GameHudTextKeys.ResourceFormat] = "Recurso",
            [GameHudTextKeys.English] = "EN",
            [GameHudTextKeys.Portuguese] = "PT",
            [GameHudTextKeys.AnimationTitle] = "Animações de eventos",
            [GameHudTextKeys.AnimationPauseToggle] = "Pausar / retomar",
            [GameHudTextKeys.AnimationSpeedOne] = "1×",
            [GameHudTextKeys.AnimationSpeedTwo] = "2×",
            [GameHudTextKeys.AnimationSkipAll] = "Pular animações"
        };
    }
}
