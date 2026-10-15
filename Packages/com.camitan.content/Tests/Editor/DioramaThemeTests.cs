using System.Linq;
using Camitan.Content.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Camitan.Content.Tests
{
    public sealed class DioramaThemeTests
    {
        private static VisualTheme LoadTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<VisualTheme>(DioramaThemeBuilder.ThemePath);
            Assert.That(theme, Is.Not.Null, "Run Camitan/Content/Rebuild Diorama Theme after generating art.");
            return theme;
        }

        [TestCase("Forest")]
        [TestCase("Pasture")]
        [TestCase("Fields")]
        [TestCase("Hills")]
        [TestCase("Mountains")]
        [TestCase("Desert")]
        public void EveryTerrainHasGeneratedVariants(string terrain)
        {
            var variants = LoadTheme().GetTerrainVariants(terrain);
            Assert.That(variants, Has.Length.GreaterThanOrEqualTo(3));
            Assert.That(variants.All(variant => variant != null && MeshOf(variant) != null), Is.True);
        }

        [Test]
        public void EveryNumberTokenAndPieceIsAssigned()
        {
            var theme = LoadTheme();
            foreach (var number in new[] { 2, 3, 4, 5, 6, 8, 9, 10, 11, 12 })
                Assert.That(theme.GetNumberToken(number), Is.Not.Null, $"Number token {number}");
            Assert.That(new[] { theme.Settlement, theme.City, theme.Road, theme.Bandit, theme.Harbor }, Has.None.Null);
            Assert.That(theme.ModelMaterial!.shader.name, Is.EqualTo("Camitan/ToonLit"));
            Assert.That(theme.WaterMaterial!.shader.name, Is.EqualTo("Camitan/StylizedWater"));
        }

        [Test]
        public void TerrainTilesArePointyTopHexesWithTheirTopAtTheThemeSurface()
        {
            var theme = LoadTheme();
            var bounds = MeshOf(theme.GetTerrainVariants("Desert")[0])!.bounds;
            Assert.That(bounds.extents.z, Is.EqualTo(0.975f).Within(0.01f), "Pointy-top: corners lie on the Z axis.");
            Assert.That(bounds.extents.x, Is.EqualTo(0.975f * Mathf.Sqrt(3f) / 2f).Within(0.01f));
            Assert.That(theme.TileTopHeight, Is.EqualTo(0.12f).Within(0.0001f));
        }

        [Test]
        public void ModelsCarryVertexColorsAndAccentMasks()
        {
            var theme = LoadTheme();
            var settlement = MeshOf(theme.Settlement!)!;
            Assert.That(settlement.colors32, Has.Length.EqualTo(settlement.vertexCount));
            Assert.That(settlement.colors32.Any(color => color.a < 128), Is.True, "Roofs are player-tinted accent faces.");
            Assert.That(settlement.colors32.Any(color => color.a > 128), Is.True);
            var road = MeshOf(theme.Road!)!;
            Assert.That(road.bounds.extents.x, Is.GreaterThan(road.bounds.extents.z * 3f), "Roads run along local +X.");
        }

        [Test]
        public void HarborPierPointsAlongPositiveX()
        {
            var bounds = MeshOf(LoadTheme().Harbor!)!.bounds;
            Assert.That(bounds.center.x, Is.GreaterThan(0.1f));
        }

        private static Mesh MeshOf(GameObject model) => model.GetComponentInChildren<MeshFilter>()?.sharedMesh;
    }
}
