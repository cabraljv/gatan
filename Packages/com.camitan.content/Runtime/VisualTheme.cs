#nullable enable
using System;
using UnityEngine;

namespace Camitan.Content
{
    /// <summary>
    /// Data-only map from domain concepts (by name) to visuals. Presentation modules resolve terrains,
    /// pieces, and harbor resources through it, so graybox and final art stay interchangeable.
    /// </summary>
    [CreateAssetMenu(menuName = "Camitan/Visual Theme", fileName = "VisualTheme")]
    public sealed class VisualTheme : ScriptableObject
    {
        [Serializable]
        public sealed class TerrainVisual
        {
            [Tooltip("Domain terrain name, e.g. Forest.")]
            public string terrain = string.Empty;
            public GameObject[] variants = Array.Empty<GameObject>();
        }

        [Serializable]
        public sealed class NumberTokenVisual
        {
            public int number;
            public GameObject? model;
        }

        [Serializable]
        public sealed class AccentColor
        {
            [Tooltip("Domain resource name, e.g. Lumber.")]
            public string key = string.Empty;
            public Color color = Color.white;
        }

        [Header("Terrain")]
        [SerializeField] private TerrainVisual[] terrains = Array.Empty<TerrainVisual>();
        [SerializeField] private NumberTokenVisual[] numberTokens = Array.Empty<NumberTokenVisual>();
        [SerializeField, Tooltip("Height of the tile top surface; pieces stand on it.")]
        private float tileTopHeight = 0.12f;

        [Header("Pieces and props")]
        [SerializeField] private GameObject? settlement;
        [SerializeField] private GameObject? city;
        [SerializeField] private GameObject? road;
        [SerializeField] private GameObject? bandit;
        [SerializeField] private GameObject? harbor;

        [Header("Dice")]
        [SerializeField, Tooltip("Felt tray the throws land in; its pivot is on the felt.")]
        private GameObject? diceTray;
        [SerializeField, Tooltip("Baked two-dice throws (legacy clip, Die_A/Die_B roots); every clip lands on face 1.")]
        private GameObject[] diceThrows = Array.Empty<GameObject>();

        [Header("Materials")]
        [SerializeField, Tooltip("Vertex-colored toon material; its _AccentColor tints accent faces.")]
        private Material? modelMaterial;
        [SerializeField] private Material? waterMaterial;
        [SerializeField] private float waterHeight = -0.02f;
        [SerializeField, Min(1f)] private float waterSize = 90f;

        [Header("Accent colors")]
        [SerializeField] private Color[] playerColors =
        {
            new Color(0.80f, 0.20f, 0.18f), new Color(0.18f, 0.40f, 0.80f),
            new Color(0.95f, 0.76f, 0.18f), new Color(0.26f, 0.66f, 0.38f)
        };
        [SerializeField] private Color genericHarborColor = new Color(0.95f, 0.95f, 0.92f);
        [SerializeField] private AccentColor[] resourceColors = Array.Empty<AccentColor>();

        public float TileTopHeight => tileTopHeight;
        public GameObject? Settlement => settlement;
        public GameObject? City => city;
        public GameObject? Road => road;
        public GameObject? Bandit => bandit;
        public GameObject? Harbor => harbor;
        public GameObject? DiceTray => diceTray;
        public GameObject[] DiceThrows => diceThrows;
        public Material? ModelMaterial => modelMaterial;
        public Material? WaterMaterial => waterMaterial;
        public float WaterHeight => waterHeight;
        public float WaterSize => waterSize;
        public Color GenericHarborColor => genericHarborColor;

        public GameObject[] GetTerrainVariants(string terrain)
        {
            foreach (var visual in terrains)
                if (string.Equals(visual.terrain, terrain, StringComparison.Ordinal)) return visual.variants;
            return Array.Empty<GameObject>();
        }

        public GameObject? GetNumberToken(int number)
        {
            foreach (var token in numberTokens)
                if (token.number == number) return token.model;
            return null;
        }

        public Color GetPlayerColor(int playerIndex) =>
            playerColors.Length == 0 ? Color.white : playerColors[Mathf.Abs(playerIndex) % playerColors.Length];

        public Color GetResourceColor(string resource)
        {
            foreach (var accent in resourceColors)
                if (string.Equals(accent.key, resource, StringComparison.Ordinal)) return accent.color;
            return genericHarborColor;
        }

        /// <summary>Editor/test hook used by the theme builder to populate generated content.</summary>
        public void Configure(TerrainVisual[] terrainVisuals, NumberTokenVisual[] tokens, GameObject? settlementModel,
            GameObject? cityModel, GameObject? roadModel, GameObject? banditModel, GameObject? harborModel,
            Material? model, Material? water, AccentColor[] resources)
        {
            terrains = terrainVisuals ?? throw new ArgumentNullException(nameof(terrainVisuals));
            numberTokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
            settlement = settlementModel;
            city = cityModel;
            road = roadModel;
            bandit = banditModel;
            harbor = harborModel;
            modelMaterial = model;
            waterMaterial = water;
            resourceColors = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        /// <summary>Editor/test hook used by the theme builder to populate the dice tray and throws.</summary>
        public void ConfigureDice(GameObject? tray, GameObject[] throws)
        {
            diceTray = tray;
            diceThrows = throws ?? throw new ArgumentNullException(nameof(throws));
        }
    }
}
