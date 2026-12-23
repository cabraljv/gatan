using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Camitan.Content.Editor
{
    /// <summary>
    /// Builds the Diorama Visual Theme and its materials from the models exported by art/blender/build_all.py.
    /// Run from Camitan/Content/Rebuild Diorama Theme after regenerating art.
    /// </summary>
    public static class DioramaThemeBuilder
    {
        public const string ThemePath = "Packages/com.camitan.content/Themes/DioramaTheme.asset";
        private const string MaterialsFolder = "Packages/com.camitan.content/Materials";
        private const string ModelMaterialPath = MaterialsFolder + "/DioramaModel.mat";
        private const string WaterMaterialPath = MaterialsFolder + "/DioramaWater.mat";
        private const string TerrainFolder = CamitanModelPostprocessor.ModelsRoot + "Terrain/";
        private const string PiecesFolder = CamitanModelPostprocessor.ModelsRoot + "Pieces/";
        private const string DiceFolder = CamitanModelPostprocessor.AnimationsRoot + "Dice/";

        private static readonly string[] Terrains = { "Forest", "Pasture", "Fields", "Hills", "Mountains", "Desert" };
        private static readonly int[] Numbers = { 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 };

        [MenuItem("Camitan/Content/Rebuild Diorama Theme")]
        public static void Rebuild()
        {
            var modelMaterial = EnsureMaterial(ModelMaterialPath, "Camitan/ToonLit");
            var waterMaterial = EnsureMaterial(WaterMaterialPath, "Camitan/StylizedWater");

            var terrains = new List<VisualTheme.TerrainVisual>();
            foreach (var terrain in Terrains)
            {
                var variants = new List<GameObject>();
                for (var variant = 0; ; variant++)
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{TerrainFolder}Tile_{terrain}_{variant}.fbx");
                    if (model == null) break;
                    variants.Add(model);
                }
                terrains.Add(new VisualTheme.TerrainVisual { terrain = terrain, variants = variants.ToArray() });
            }

            var tokens = new List<VisualTheme.NumberTokenVisual>();
            foreach (var number in Numbers)
                tokens.Add(new VisualTheme.NumberTokenVisual { number = number, model = Piece($"NumberToken_{number}") });

            var resources = new[]
            {
                new VisualTheme.AccentColor { key = "Wood", color = new Color(0.24f, 0.52f, 0.24f) },
                new VisualTheme.AccentColor { key = "Brick", color = new Color(0.78f, 0.36f, 0.2f) },
                new VisualTheme.AccentColor { key = "Wool", color = new Color(0.62f, 0.86f, 0.42f) },
                new VisualTheme.AccentColor { key = "Grain", color = new Color(0.96f, 0.8f, 0.26f) },
                new VisualTheme.AccentColor { key = "Ore", color = new Color(0.5f, 0.56f, 0.66f) }
            };

            var theme = AssetDatabase.LoadAssetAtPath<VisualTheme>(ThemePath);
            if (theme == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
                theme = ScriptableObject.CreateInstance<VisualTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            theme.Configure(terrains.ToArray(), tokens.ToArray(), Piece("Settlement"), Piece("City"), Piece("Road"),
                Piece("Bandit"), Piece("Harbor"), modelMaterial, waterMaterial, resources);
            var throws = new List<GameObject>();
            for (var index = 0; ; index++)
            {
                var diceThrow = AssetDatabase.LoadAssetAtPath<GameObject>($"{DiceFolder}DiceThrow_{index}.fbx");
                if (diceThrow == null) break;
                throws.Add(diceThrow);
            }
            theme.ConfigureDice(Piece("DiceTray"), throws.ToArray());
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log($"Camitan: rebuilt {ThemePath}.");
        }

        private static GameObject Piece(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PiecesFolder}{name}.fbx");

        private static Material EnsureMaterial(string path, string shaderName)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException($"Shader '{shaderName}' was not found.");
            Directory.CreateDirectory(MaterialsFolder);
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path), enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
