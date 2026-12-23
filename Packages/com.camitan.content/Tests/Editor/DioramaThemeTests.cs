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
            Assert.That(bounds.extents.z, Is.EqualTo(0.9975f).Within(0.002f), "Pointy-top: corners lie on the Z axis.");
            Assert.That(bounds.extents.x, Is.EqualTo(0.9975f * Mathf.Sqrt(3f) / 2f).Within(0.002f));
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

        [Test]
        public void DiceThrowsAndTrayAreAssigned()
        {
            var theme = LoadTheme();
            Assert.That(theme.DiceTray, Is.Not.Null);
            Assert.That(theme.DiceThrows, Has.Length.GreaterThanOrEqualTo(4));
            foreach (var throwModel in theme.DiceThrows)
            {
                var animation = throwModel.GetComponent<Animation>();
                Assert.That(animation, Is.Not.Null, throwModel.name);
                Assert.That(animation.clip.legacy, Is.True, "Throws are sampled by presentation, not an Animator.");
                foreach (var die in new[] { "Die_A", "Die_B" })
                    Assert.That(throwModel.transform.Find($"{die}/{die}_Mesh")?.GetComponent<MeshFilter>(), Is.Not.Null);
            }
        }

        [Test]
        public void DiceThrowsComeToRestFlatOnTheTrayWithFaceOneUp()
        {
            foreach (var throwModel in LoadTheme().DiceThrows)
            {
                var instance = Object.Instantiate(throwModel);
                try
                {
                    var clip = instance.GetComponent<Animation>().clip;
                    clip.SampleAnimation(instance, clip.length);
                    foreach (var die in new[] { "Die_A", "Die_B" })
                    {
                        var mesh = instance.transform.Find($"{die}/{die}_Mesh");
                        Assert.That(mesh.position.y, Is.EqualTo(0.1f).Within(0.001f), "Dice rest on the felt at y = 0.");
                        var red = RedPipCenter(mesh);
                        Assert.That(red.y - mesh.position.y, Is.GreaterThan(0.09f), $"{throwModel.name} {die} lands on 1.");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        private static Vector3 RedPipCenter(Transform mesh)
        {
            var data = mesh.GetComponent<MeshFilter>().sharedMesh;
            var vertices = data.vertices;
            var colors = data.colors;
            var red = Enumerable.Range(0, vertices.Length).Where(i => colors[i].r > 0.5f && colors[i].g < 0.3f).ToArray();
            Assert.That(red, Is.Not.Empty, "Face 1 has a red pip.");
            return red.Aggregate(Vector3.zero, (sum, i) => sum + mesh.TransformPoint(vertices[i])) / red.Length;
        }

        private static Mesh MeshOf(GameObject model) => model.GetComponentInChildren<MeshFilter>()?.sharedMesh;
    }
}
