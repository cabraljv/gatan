using System;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>Keys shared by every UI feature (resources, cards, players, languages, generic buttons).</summary>
    public static class CommonTextKeys
    {
        public const string ResourceWood = "resource.wood";
        public const string ResourceBrick = "resource.brick";
        public const string ResourceWool = "resource.wool";
        public const string ResourceGrain = "resource.grain";
        public const string ResourceOre = "resource.ore";

        public const string CardGuard = "card.guard";
        public const string CardLandmark = "card.landmark";
        public const string CardRoadCrew = "card.roadCrew";
        public const string CardBountifulYear = "card.bountifulYear";
        public const string CardMonopoly = "card.monopoly";
        public const string CardGuardHint = "card.guard.hint";
        public const string CardLandmarkHint = "card.landmark.hint";
        public const string CardRoadCrewHint = "card.roadCrew.hint";
        public const string CardBountifulYearHint = "card.bountifulYear.hint";
        public const string CardMonopolyHint = "card.monopoly.hint";

        public const string PieceRoad = "piece.road";
        public const string PieceVillage = "piece.village";
        public const string PieceTown = "piece.town";
        public const string DevelopmentCard = "piece.developmentCard";

        /// <summary>Human seat display name ("You").</summary>
        public const string PlayerYou = "player.you";
        /// <summary>Bot seat display name; {0} = seat number (1-based).</summary>
        public const string PlayerBot = "player.bot";
        /// <summary>Generic seat display name; {0} = seat number (1-based).</summary>
        public const string PlayerSeat = "player.name";
        public const string PlayerColorRed = "player.color.red";
        public const string PlayerColorBlue = "player.color.blue";
        public const string PlayerColorYellow = "player.color.yellow";
        public const string PlayerColorGreen = "player.color.green";

        public const string LongestRoad = "badge.longestRoad";
        public const string LargestGuard = "badge.largestGuard";
        public const string VictoryPoints = "common.victoryPoints";
        /// <summary>Short VP label; {0} = points.</summary>
        /// <summary>Unit under a big number.</summary>
        public const string VictoryPointsUnit = "victoryPoints.unit";
        public const string VictoryPointsShort = "common.victoryPointsShort";

        public const string LanguageEnglish = "language.english";
        public const string LanguagePortuguese = "language.portuguese";
        public const string LanguageEnglishName = "language.english.name";
        public const string LanguagePortugueseName = "language.portuguese.name";

        public const string CameraEveryone = "camera.everyone";
        public const string CameraOwn = "camera.own";
        public const string CameraOff = "camera.off";

        public const string Back = "common.back";
        public const string Confirm = "common.confirm";
        public const string Cancel = "common.cancel";
        public const string Close = "common.close";
        public const string On = "common.on";
        public const string Off = "common.off";

        public static string ForResource(ResourceType resource)
        {
            switch (resource)
            {
                case ResourceType.Wood: return ResourceWood;
                case ResourceType.Brick: return ResourceBrick;
                case ResourceType.Wool: return ResourceWool;
                case ResourceType.Grain: return ResourceGrain;
                case ResourceType.Ore: return ResourceOre;
                default: throw new ArgumentOutOfRangeException(nameof(resource), resource, null);
            }
        }

        public static string ForCamera(ActionCameraMode mode) => mode switch
        {
            ActionCameraMode.Everyone => CameraEveryone,
            ActionCameraMode.OwnActions => CameraOwn,
            _ => CameraOff
        };

        public static string ForCard(DevelopmentCardType card)
        {
            switch (card)
            {
                case DevelopmentCardType.Knight: return CardGuard;
                case DevelopmentCardType.VictoryPoint: return CardLandmark;
                case DevelopmentCardType.RoadBuilding: return CardRoadCrew;
                case DevelopmentCardType.YearOfPlenty: return CardBountifulYear;
                case DevelopmentCardType.Monopoly: return CardMonopoly;
                default: throw new ArgumentOutOfRangeException(nameof(card), card, null);
            }
        }

        public static string HintForCard(DevelopmentCardType card) => ForCard(card) + ".hint";

        /// <summary>USS class carrying the resource icon (see Theme/CamitanTheme.uss), e.g. "icon--wood".</summary>
        public static string IconClass(ResourceType resource) => "icon--" + resource.ToString().ToLowerInvariant();
    }
}
