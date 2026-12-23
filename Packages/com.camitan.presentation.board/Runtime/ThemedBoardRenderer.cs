#nullable enable
using System;
using System.Collections.Generic;
using Camitan.Content;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>Instantiates Visual Theme models for a board; owns everything it creates.</summary>
    internal sealed class ThemedBoardRenderer
    {
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");

        private readonly Transform parent;
        private readonly VisualTheme theme;
        private readonly float hexRadius;
        private readonly List<GameObject> instances = new List<GameObject>();
        private readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();
        private readonly Dictionary<Color, Material> accentMaterials = new Dictionary<Color, Material>();
        private readonly HashSet<AxialCoord> tokenHexes = new HashSet<AxialCoord>();
        private const float TokenHeight = 0.047f;

        internal ThemedBoardRenderer(Transform parent, VisualTheme theme, float hexRadius)
        {
            this.parent = parent;
            this.theme = theme;
            this.hexRadius = hexRadius;
        }

        internal float SurfaceHeight => theme.TileTopHeight;

        internal void RenderTerrain(BoardDefinition definition)
        {
            foreach (var hex in definition.Hexes)
            {
                var variants = theme.GetTerrainVariants(hex.Terrain.ToString());
                if (variants.Length == 0) continue;
                var hash = Hash(hex.Position);
                Spawn(variants[hash % variants.Length], "Tile " + hex.Terrain, HexCenter(hex.Position),
                    Quaternion.Euler(0f, 60f * ((hash / 7) % 6), 0f), null);
                if (hex.NumberToken.HasValue)
                {
                    var token = theme.GetNumberToken(hex.NumberToken.Value);
                    if (token != null)
                    {
                        tokenHexes.Add(hex.Position);
                        Spawn(token, "Number Token " + hex.NumberToken.Value,
                            HexCenter(hex.Position) + Vector3.up * SurfaceHeight, Quaternion.identity, null);
                    }
                }
            }

            foreach (var harbor in definition.Harbors) CreateHarbor(definition, harbor);
            CreateSea();
        }

        internal GameObject? CreateSettlement(BoardVertexId vertex, Color color, bool city)
        {
            var model = city ? theme.City : theme.Settlement;
            if (model == null) return null;
            var position = (HexCenter(vertex.A) + HexCenter(vertex.B) + HexCenter(vertex.C)) / 3f + Vector3.up * SurfaceHeight;
            // Doors face -Z, toward the default camera; a small per-vertex twist keeps rows from looking stamped.
            var twist = (Hash(vertex.A) + Hash(vertex.B) + Hash(vertex.C)) % 3 * 12f - 12f;
            return Spawn(model, city ? "City" : "Settlement", position, Quaternion.Euler(0f, 180f + twist, 0f), color);
        }

        internal GameObject? CreateRoad(BoardEdgeId edge, Color color)
        {
            if (theme.Road == null) return null;
            var centerA = HexCenter(edge.A);
            var centerB = HexCenter(edge.B);
            var normal = centerB - centerA;
            var along = new Vector3(-normal.z, 0f, normal.x).normalized;
            return Spawn(theme.Road, "Road", (centerA + centerB) * 0.5f + Vector3.up * SurfaceHeight,
                YawFromRight(along), color);
        }

        internal GameObject? CreateBandit(AxialCoord position)
        {
            if (theme.Bandit == null) return null;
            return Spawn(theme.Bandit, "Bandit", BanditSpot(position),
                Quaternion.Euler(0f, 180f, 0f), null);
        }

        /// <summary>The bandit stands on the number token when the hex has one, covering it like the physical piece.</summary>
        internal Vector3 BanditSpot(AxialCoord position) =>
            HexCenter(position) + Vector3.up * (SurfaceHeight + (tokenHexes.Contains(position) ? TokenHeight : 0f));

        internal void Clear()
        {
            foreach (var instance in instances) DestroyObject(instance);
            foreach (var asset in ownedAssets) DestroyObject(asset);
            instances.Clear();
            ownedAssets.Clear();
            accentMaterials.Clear();
            tokenHexes.Clear();
        }

        private void CreateHarbor(BoardDefinition definition, HarborDefinition harbor)
        {
            if (theme.Harbor == null) return;
            var landIsA = definition.Layout.Contains(harbor.Slot.A);
            var land = HexCenter(landIsA ? harbor.Slot.A : harbor.Slot.B);
            var sea = HexCenter(landIsA ? harbor.Slot.B : harbor.Slot.A);
            var outward = (sea - land).normalized;
            var coast = (land + sea) * 0.5f;
            var color = harbor.Resource.HasValue ? theme.GetResourceColor(harbor.Resource.Value.ToString()) : theme.GenericHarborColor;
            Spawn(theme.Harbor, "Harbor", coast, YawFromRight(outward), color);
        }

        private void CreateSea()
        {
            if (theme.WaterMaterial == null) return;
            var half = theme.WaterSize * 0.5f;
            var mesh = new Mesh { name = "Camitan Sea" };
            mesh.SetVertices(new[]
            {
                new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half),
                new Vector3(half, 0f, half), new Vector3(half, 0f, -half)
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedAssets.Add(mesh);
            var sea = new GameObject("Sea");
            sea.transform.SetParent(parent, false);
            sea.transform.localPosition = new Vector3(0f, theme.WaterHeight, 0f);
            sea.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sea.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = theme.WaterMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            instances.Add(sea);
        }

        private GameObject Spawn(GameObject model, string name, Vector3 localPosition, Quaternion localRotation, Color? accent)
        {
            var instance = UnityEngine.Object.Instantiate(model, parent, false);
            instance.name = name;
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = localRotation;
            var material = accent.HasValue ? AccentMaterial(accent.Value) : theme.ModelMaterial;
            if (material != null)
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = material;
            instances.Add(instance);
            return instance;
        }

        private Material? AccentMaterial(Color color)
        {
            if (theme.ModelMaterial == null) return null;
            if (accentMaterials.TryGetValue(color, out var cached)) return cached;
            var material = new Material(theme.ModelMaterial) { name = theme.ModelMaterial.name + " Accent" };
            material.SetColor(AccentColorId, color);
            accentMaterials.Add(color, material);
            ownedAssets.Add(material);
            return material;
        }

        private Vector3 HexCenter(AxialCoord position) =>
            new Vector3(Mathf.Sqrt(3f) * hexRadius * (position.Q + position.R * 0.5f), 0f, 1.5f * hexRadius * position.R);

        /// <summary>Turns local +X toward a horizontal direction around the vertical axis only, so opposite directions never flip a model.</summary>
        private static Quaternion YawFromRight(Vector3 direction) =>
            Quaternion.Euler(0f, -Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg, 0f);

        /// <summary>Stable, platform-independent hash used to pick tile variants and rotations.</summary>
        private static int Hash(AxialCoord position)
        {
            unchecked
            {
                var value = (uint)(position.Q * 73856093) ^ (uint)(position.R * 19349663);
                value ^= value >> 13;
                value *= 0x5bd1e995;
                value ^= value >> 15;
                return (int)(value & 0x7fffffff);
            }
        }

        private static void DestroyObject(UnityEngine.Object? item)
        {
            if (item == null) return;
            // Destroy is deferred in Play Mode; hide the object now so a same-frame re-render never shows duplicates.
            if (item is GameObject gameObject) gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
