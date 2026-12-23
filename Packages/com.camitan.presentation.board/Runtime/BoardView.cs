#nullable enable
using System;
using Camitan.Content;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using BoardTerrain = Camitan.Game.Board.Terrain;

namespace Camitan.Presentation.Board
{
    /// <summary>
    /// Renders the immutable board definition and public pieces. With a <see cref="VisualTheme"/> it instantiates
    /// the theme's models; without one it falls back to the procedural graybox theme.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BoardView : MonoBehaviour
    {
        private static readonly BoardTerrain[] RenderedTerrains =
        {
            BoardTerrain.Forest, BoardTerrain.Pasture, BoardTerrain.Fields,
            BoardTerrain.Hills, BoardTerrain.Mountains, BoardTerrain.Desert
        };

        [SerializeField, Min(0.01f)] private float hexRadius = 1f;
        [SerializeField, Min(0f)] private float tileThickness = 0.12f;
        [SerializeField] private VisualTheme? theme;

        private ThemedBoardRenderer? themed;
        private MeshFilter? meshFilter;
        private MeshRenderer? meshRenderer;
        private Mesh? generatedMesh;
        private Material[]? generatedMaterials;
        private readonly System.Collections.Generic.List<GameObject> generatedInfrastructure = new System.Collections.Generic.List<GameObject>();
        private readonly System.Collections.Generic.List<Mesh> infrastructureMeshes = new System.Collections.Generic.List<Mesh>();
        private readonly System.Collections.Generic.List<Material> infrastructureMaterials = new System.Collections.Generic.List<Material>();
        private static readonly Color[] PlayerColors =
        {
            new Color(0.75f, 0.19f, 0.18f), new Color(0.16f, 0.37f, 0.72f),
            new Color(0.91f, 0.72f, 0.17f), new Color(0.26f, 0.62f, 0.38f)
        };

        private readonly System.Collections.Generic.Dictionary<BoardVertexId, GameObject> buildings =
            new System.Collections.Generic.Dictionary<BoardVertexId, GameObject>();
        private readonly System.Collections.Generic.Dictionary<BoardEdgeId, GameObject> roads =
            new System.Collections.Generic.Dictionary<BoardEdgeId, GameObject>();

        /// <summary>Raised after every player-view render, when all piece instances have been replaced.</summary>
        public event Action? PiecesRendered;

        /// <summary>The bandit instance of the latest render.</summary>
        public GameObject? BanditPiece { get; private set; }

        /// <summary>The village or town standing on <paramref name="vertex"/> in the latest render.</summary>
        public GameObject? BuildingAt(BoardVertexId vertex) => buildings.TryGetValue(vertex, out var piece) ? piece : null;

        public GameObject? RoadAt(BoardEdgeId edge) => roads.TryGetValue(edge, out var piece) ? piece : null;

        /// <summary>World position of a bandit standing on <paramref name="hex"/>.</summary>
        public Vector3 BanditSpot(Camitan.Foundation.Geometry.AxialCoord hex) => transform.TransformPoint(themed != null
            ? themed.BanditSpot(hex)
            : HexCenter(hex) + Vector3.up * (tileThickness + 0.38f));

        public Color PlayerColor(PlayerId player) => theme != null
            ? theme.GetPlayerColor(player.Value)
            : PlayerColors[Mathf.Abs(player.Value) % PlayerColors.Length];

        /// <summary>Extra village shown until its upgrade is presented; the next render removes it.</summary>
        public GameObject? CreateVillageStandIn(BoardVertexId vertex, PlayerId player) => themed != null
            ? themed.CreateSettlement(vertex, PlayerColor(player), false)
            : CreateSettlement(vertex, PlayerColor(player), false);

        public float HexRadius
        {
            get => hexRadius;
            set => hexRadius = Mathf.Max(0.01f, value);
        }

        public float TileThickness
        {
            get => tileThickness;
            set => tileThickness = Mathf.Max(0f, value);
        }

        /// <summary>Visual Theme used for models; null renders the graybox theme.</summary>
        public VisualTheme? Theme
        {
            get => theme;
            set => theme = value;
        }

        public void Render(BoardDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            EnsureComponents();
            ClearInfrastructure();
            ReleaseGeneratedAssets();

            if (theme != null)
            {
                themed = new ThemedBoardRenderer(transform, theme, hexRadius);
                themed.RenderTerrain(definition);
                return;
            }

            var mesh = BuildMesh(definition, hexRadius, tileThickness);
            var materials = CreateTerrainMaterials();
            meshFilter!.sharedMesh = mesh;
            meshRenderer!.sharedMaterials = materials;
            generatedMesh = mesh;
            generatedMaterials = materials;

            foreach (var hex in definition.Hexes)
            {
                if (hex.NumberToken.HasValue) CreateNumberToken(hex);
            }
        }

        /// <summary>Renders board terrain and the public pieces visible in a player-scoped session view.</summary>
        public void Render(PlayerView view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            Render(view.Board);
            foreach (var player in view.Players)
            {
                var color = PlayerColor(player.Id);
                foreach (var vertex in player.Settlements) Track(buildings, vertex, BuildPiece(vertex, color, false));
                foreach (var vertex in player.Cities) Track(buildings, vertex, BuildPiece(vertex, color, true));
                foreach (var road in player.Roads)
                    Track(roads, road, themed != null ? themed.CreateRoad(road, color) : CreateRoad(road, color));
            }
            BanditPiece = themed != null ? themed.CreateBandit(view.BanditPosition) : CreateBandit(view.BanditPosition);
            PiecesRendered?.Invoke();
        }

        private GameObject? BuildPiece(BoardVertexId vertex, Color color, bool city) =>
            themed != null ? themed.CreateSettlement(vertex, color, city) : CreateSettlement(vertex, color, city);

        private static void Track<TKey>(System.Collections.Generic.Dictionary<TKey, GameObject> pieces, TKey key, GameObject? piece)
            where TKey : notnull
        {
            if (piece != null) pieces[key] = piece;
        }

        private void EnsureComponents()
        {
            meshFilter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
        }

        private void OnDestroy()
        {
            ClearInfrastructure();
            ReleaseGeneratedAssets();
        }

        private GameObject CreateSettlement(BoardVertexId vertex, Color color, bool city)
        {
            var piece = GameObject.CreatePrimitive(city ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            piece.name = city ? "Graybox City" : "Graybox Settlement";
            piece.transform.SetParent(transform, false);
            piece.transform.position = (HexCenter(vertex.A) + HexCenter(vertex.B) + HexCenter(vertex.C)) / 3f
                + Vector3.up * (tileThickness + (city ? 0.42f : 0.27f));
            piece.transform.localScale = city ? new Vector3(0.42f, 0.55f, 0.42f) : new Vector3(0.42f, 0.28f, 0.42f);
            SetPieceMaterial(piece, color);
            return piece;
        }

        private GameObject CreateRoad(BoardEdgeId edge, Color color)
        {
            var centerA = HexCenter(edge.A);
            var centerB = HexCenter(edge.B);
            var normal = centerB - centerA;
            var along = new Vector3(-normal.z, 0f, normal.x).normalized;
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Graybox Road";
            piece.transform.SetParent(transform, false);
            piece.transform.position = (centerA + centerB) * 0.5f + Vector3.up * (tileThickness + 0.17f);
            piece.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            piece.transform.localScale = new Vector3(0.18f, 0.15f, hexRadius * 0.92f);
            SetPieceMaterial(piece, color);
            return piece;
        }

        private GameObject CreateBandit(Camitan.Foundation.Geometry.AxialCoord position)
        {
            var bandit = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bandit.name = "Graybox Bandit";
            bandit.transform.SetParent(transform, false);
            bandit.transform.position = BanditSpot(position);
            bandit.transform.localScale = new Vector3(0.38f, 0.55f, 0.38f);
            SetPieceMaterial(bandit, new Color(0.15f, 0.16f, 0.18f));
            return bandit;
        }

        /// <summary>Visual feedback uses source hexes supplied by the engine; no production rules are evaluated here.</summary>
        public void PresentProduction(GameEvent gameEvent)
        {
            if (gameEvent is ResourceProducedEvent produced)
                foreach (var source in produced.Sources) StartCoroutine(PulseProductionTile(source.Hex));
        }

        private System.Collections.IEnumerator PulseProductionTile(Camitan.Foundation.Geometry.AxialCoord hex)
        {
            var pulse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pulse.name = "Resource Tile Pulse";
            pulse.transform.SetParent(transform, false);
            pulse.transform.position = HexCenter(hex) + Vector3.up * ((themed?.SurfaceHeight ?? tileThickness) + 0.02f);
            Destroy(pulse.GetComponent<Collider>());
            var material = GrayboxMaterialFactory.Create("Resource Pulse", new Color(1f, 0.78f, 0.24f));
            pulse.GetComponent<MeshRenderer>().sharedMaterial = material;
            var elapsed = 0f;
            while (elapsed < 1.4f && pulse != null)
            {
                elapsed += Time.unscaledDeltaTime;
                var size = 0.9f + Mathf.Sin(elapsed * Mathf.PI / 1.4f) * 0.9f;
                pulse.transform.localScale = new Vector3(size, 0.012f, size);
                yield return null;
            }
            if (pulse != null) Destroy(pulse);
            Destroy(material);
        }

        private void CreateNumberToken(BoardHex hex)
        {
            var token = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            token.name = "Graybox Number Token";
            token.transform.SetParent(transform, false);
            token.transform.position = HexCenter(hex.Position) + Vector3.up * (tileThickness + 0.035f);
            token.transform.localScale = new Vector3(0.72f, 0.035f, 0.72f);
            SetPieceMaterial(token, new Color(0.91f, 0.84f, 0.67f));

            var labelObject = new GameObject("Number Label");
            labelObject.transform.SetParent(token.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var glyph = BuildNumberGlyphMesh(hex.NumberToken!.Value);
            labelObject.AddComponent<MeshFilter>().sharedMesh = glyph;
            labelObject.AddComponent<MeshRenderer>().sharedMaterial = GrayboxMaterialFactory.Create(
                "Graybox Number Glyph Material", hex.NumberToken == 6 || hex.NumberToken == 8
                    ? new Color(0.72f, 0.16f, 0.12f)
                    : new Color(0.23f, 0.19f, 0.14f));
            infrastructureMeshes.Add(glyph);
            infrastructureMaterials.Add(labelObject.GetComponent<MeshRenderer>().sharedMaterial);
        }

        private static Mesh BuildNumberGlyphMesh(int number)
        {
            var digits = number.ToString();
            var vertices = new System.Collections.Generic.List<Vector3>(digits.Length * 28);
            var triangles = new System.Collections.Generic.List<int>(digits.Length * 42);
            for (var digitIndex = 0; digitIndex < digits.Length; digitIndex++)
            {
                var digit = digits[digitIndex] - '0';
                var offset = digits.Length == 1 ? 0f : (digitIndex == 0 ? -0.25f : 0.25f);
                var segments = DigitSegments[digit];
                if (segments[0]) AddNumberSegment(vertices, triangles, offset, 0.24f, 0.34f, 0.055f);
                if (segments[1]) AddNumberSegment(vertices, triangles, offset + 0.18f, 0.12f, 0.055f, 0.22f);
                if (segments[2]) AddNumberSegment(vertices, triangles, offset + 0.18f, -0.12f, 0.055f, 0.22f);
                if (segments[3]) AddNumberSegment(vertices, triangles, offset, -0.24f, 0.34f, 0.055f);
                if (segments[4]) AddNumberSegment(vertices, triangles, offset - 0.18f, -0.12f, 0.055f, 0.22f);
                if (segments[5]) AddNumberSegment(vertices, triangles, offset - 0.18f, 0.12f, 0.055f, 0.22f);
                if (segments[6]) AddNumberSegment(vertices, triangles, offset, 0f, 0.34f, 0.055f);
            }

            return CreateMesh($"Graybox Number {number} Glyphs", vertices, triangles);
        }

        private static readonly bool[][] DigitSegments =
        {
            new[] { true, true, true, true, true, true, false },
            new[] { false, true, true, false, false, false, false },
            new[] { true, true, false, true, true, false, true },
            new[] { true, true, true, true, false, false, true },
            new[] { false, true, true, false, false, true, true },
            new[] { true, false, true, true, false, true, true },
            new[] { true, false, true, true, true, true, true },
            new[] { true, true, true, false, false, false, false },
            new[] { true, true, true, true, true, true, true },
            new[] { true, true, true, true, false, true, true }
        };

        private static void AddNumberSegment(
            System.Collections.Generic.List<Vector3> vertices,
            System.Collections.Generic.List<int> triangles,
            float centerX,
            float centerZ,
            float width,
            float depth)
        {
            var start = vertices.Count;
            var halfWidth = width * 0.5f;
            var halfDepth = depth * 0.5f;
            vertices.Add(new Vector3(centerX - halfWidth, 0.05f, centerZ - halfDepth));
            vertices.Add(new Vector3(centerX + halfWidth, 0.05f, centerZ - halfDepth));
            vertices.Add(new Vector3(centerX + halfWidth, 0.05f, centerZ + halfDepth));
            vertices.Add(new Vector3(centerX - halfWidth, 0.05f, centerZ + halfDepth));
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
        }

        private static Mesh CreateMesh(
            string name,
            System.Collections.Generic.List<Vector3> vertices,
            System.Collections.Generic.List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void SetPieceMaterial(GameObject piece, Color color)
        {
            var collider = piece.GetComponent<Collider>();
            if (collider != null) DestroyAsset(collider);
            var material = GrayboxMaterialFactory.Create(piece.name + " Material", color);
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            infrastructureMaterials.Add(material);
            generatedInfrastructure.Add(piece);
        }

        private Vector3 HexCenter(Camitan.Foundation.Geometry.AxialCoord position) =>
            new Vector3(Mathf.Sqrt(3f) * hexRadius * (position.Q + position.R * 0.5f), 0f,
                1.5f * hexRadius * position.R);

        private void ClearInfrastructure()
        {
            themed?.Clear();
            themed = null;
            foreach (var piece in generatedInfrastructure) DestroyAsset(piece);
            foreach (var mesh in infrastructureMeshes) DestroyAsset(mesh);
            foreach (var material in infrastructureMaterials) DestroyAsset(material);
            generatedInfrastructure.Clear();
            buildings.Clear();
            roads.Clear();
            BanditPiece = null;
            infrastructureMeshes.Clear();
            infrastructureMaterials.Clear();
        }

        private void ReleaseGeneratedAssets()
        {
            if (meshFilter != null && generatedMesh != null && meshFilter.sharedMesh == generatedMesh)
                meshFilter.sharedMesh = null!;
            DestroyAsset(generatedMesh);
            generatedMesh = null;

            if (meshRenderer != null) meshRenderer.sharedMaterials = Array.Empty<Material>();
            if (generatedMaterials != null)
            {
                for (var i = 0; i < generatedMaterials.Length; i++) DestroyAsset(generatedMaterials[i]);
            }
            generatedMaterials = null;
        }

        private static void DestroyAsset(UnityEngine.Object? asset)
        {
            if (asset == null) return;
            // Destroy is deferred in Play Mode; hide the object now so a same-frame re-render never shows duplicates.
            if (asset is GameObject gameObject) gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        private static Mesh BuildMesh(BoardDefinition definition, float radius, float thickness)
        {
            var vertices = new Vector3[definition.Hexes.Count * 13];
            var triangles = new int[RenderedTerrains.Length][];
            var triangleCounts = new int[RenderedTerrains.Length];
            for (var i = 0; i < triangles.Length; i++) triangles[i] = new int[definition.Hexes.Count * 54];

            var vertexIndex = 0;
            for (var hexIndex = 0; hexIndex < definition.Hexes.Count; hexIndex++)
            {
                var hex = definition.Hexes[hexIndex];
                var terrainIndex = IndexOfTerrain(hex.Terrain);
                if (terrainIndex < 0) throw new ArgumentOutOfRangeException(nameof(definition), "Board contains an unsupported terrain.");

                var centerX = Mathf.Sqrt(3f) * radius * (hex.Position.Q + hex.Position.R * 0.5f);
                var centerZ = 1.5f * radius * hex.Position.R;
                var center = vertexIndex;
                vertices[vertexIndex++] = new Vector3(centerX, thickness, centerZ);

                var topStart = vertexIndex;
                for (var corner = 0; corner < 6; corner++)
                {
                    var angle = Mathf.Deg2Rad * (30f + 60f * corner);
                    vertices[vertexIndex++] = new Vector3(centerX + radius * Mathf.Cos(angle), thickness,
                        centerZ + radius * Mathf.Sin(angle));
                }

                var bottomStart = vertexIndex;
                for (var corner = 0; corner < 6; corner++)
                {
                    var angle = Mathf.Deg2Rad * (30f + 60f * corner);
                    vertices[vertexIndex++] = new Vector3(centerX + radius * Mathf.Cos(angle), 0f,
                        centerZ + radius * Mathf.Sin(angle));
                }

                var cursor = triangleCounts[terrainIndex];
                for (var corner = 0; corner < 6; corner++)
                {
                    var next = (corner + 1) % 6;
                    triangles[terrainIndex][cursor++] = center;
                    triangles[terrainIndex][cursor++] = topStart + next;
                    triangles[terrainIndex][cursor++] = topStart + corner;

                    triangles[terrainIndex][cursor++] = topStart + corner;
                    triangles[terrainIndex][cursor++] = topStart + next;
                    triangles[terrainIndex][cursor++] = bottomStart + next;
                    triangles[terrainIndex][cursor++] = topStart + corner;
                    triangles[terrainIndex][cursor++] = bottomStart + next;
                    triangles[terrainIndex][cursor++] = bottomStart + corner;
                }
                triangleCounts[terrainIndex] = cursor;
            }

            var mesh = new Mesh { name = "Camitan Graybox Board" };
            if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.subMeshCount = RenderedTerrains.Length;
            for (var i = 0; i < triangles.Length; i++)
            {
                var used = new int[triangleCounts[i]];
                Array.Copy(triangles[i], used, used.Length);
                mesh.SetTriangles(used, i, false);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int IndexOfTerrain(BoardTerrain terrain)
        {
            for (var i = 0; i < RenderedTerrains.Length; i++)
                if (RenderedTerrains[i] == terrain) return i;
            return -1;
        }

        private static Material[] CreateTerrainMaterials()
        {
            var materials = new Material[RenderedTerrains.Length];
            for (var i = 0; i < materials.Length; i++)
            {
                materials[i] = GrayboxMaterialFactory.Create($"Graybox {RenderedTerrains[i]}", TerrainColor(RenderedTerrains[i]));
            }
            return materials;
        }

        private static Color TerrainColor(BoardTerrain terrain)
        {
            switch (terrain)
            {
                case BoardTerrain.Forest: return new Color(0.20f, 0.42f, 0.26f);
                case BoardTerrain.Pasture: return new Color(0.52f, 0.68f, 0.34f);
                case BoardTerrain.Fields: return new Color(0.82f, 0.69f, 0.34f);
                case BoardTerrain.Hills: return new Color(0.66f, 0.36f, 0.25f);
                case BoardTerrain.Mountains: return new Color(0.43f, 0.48f, 0.54f);
                case BoardTerrain.Desert: return new Color(0.83f, 0.72f, 0.49f);
                default: throw new ArgumentOutOfRangeException(nameof(terrain), terrain, null);
            }
        }
    }
}
