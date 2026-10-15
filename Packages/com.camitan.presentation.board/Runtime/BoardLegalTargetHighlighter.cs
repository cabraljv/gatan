#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Foundation.Geometry;
using Camitan.Game.Board;
using Camitan.Game.Rules;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>Draws typed legal hex, settlement and road targets supplied by the game/session layer.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardLegalTargetHighlighter : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float hexRadius = 1f;
        [SerializeField, Min(0f)] private float surfaceHeight = 0.14f;
        [SerializeField, Min(0.01f)] private float markerRadius = 0.15f;
        [SerializeField, Min(0.01f)] private float roadWidth = 0.15f;

        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<GameObject> markerObjects = new List<GameObject>();

        public int LegalHexCount { get; private set; }
        public int LegalVertexCount { get; private set; }
        public int LegalEdgeCount { get; private set; }

        public void SetLegalCommands(BoardDefinition definition, IReadOnlyList<GameCommand> commands)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            var vertices = new HashSet<BoardVertexId>();
            var edges = new HashSet<BoardEdgeId>();
            foreach (var command in commands)
            {
                if (command is PlaceSetupSettlementCommand settlement) vertices.Add(settlement.Vertex);
                else if (command is PlaceSetupRoadCommand road) edges.Add(road.Edge);
            }

            SetTargets(definition, Array.Empty<AxialCoord>(), vertices, edges);
        }

        public void SetTargets(
            BoardDefinition definition,
            IEnumerable<AxialCoord> hexes,
            IEnumerable<BoardVertexId> vertices,
            IEnumerable<BoardEdgeId> edges)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (hexes == null) throw new ArgumentNullException(nameof(hexes));
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            if (edges == null) throw new ArgumentNullException(nameof(edges));

            ClearMarkers();
            var topology = BoardTopology.Derive(definition.Layout);
            var legalHexes = hexes.Distinct().Where(definition.Layout.Contains).OrderBy(position => position).ToArray();
            var legalVertices = vertices.Distinct().Where(topology.Vertices.Contains).OrderBy(vertex => vertex).ToArray();
            var legalEdges = edges.Distinct().Where(edge => topology.Edges.Any(candidate => candidate.Id == edge)).OrderBy(edge => edge).ToArray();

            LegalHexCount = legalHexes.Length;
            LegalVertexCount = legalVertices.Length;
            LegalEdgeCount = legalEdges.Length;
            if (legalHexes.Length > 0) CreateMarkers("Legal hexes", BuildHexMarkers(legalHexes), new Color(0.25f, 0.9f, 0.48f));
            if (legalVertices.Length > 0) CreateMarkers("Legal settlements", BuildVertexMarkers(legalVertices), new Color(1f, 0.78f, 0.18f));
            if (legalEdges.Length > 0) CreateMarkers("Legal roads", BuildEdgeMarkers(legalEdges), new Color(0.24f, 0.8f, 1f));
        }

        public void Clear()
        {
            ClearMarkers();
            LegalHexCount = 0;
            LegalVertexCount = 0;
            LegalEdgeCount = 0;
        }

        private Mesh BuildHexMarkers(IReadOnlyList<AxialCoord> targets)
        {
            var vertices = new List<Vector3>(targets.Count * 7);
            var triangles = new List<int>(targets.Count * 18);
            foreach (var target in targets)
            {
                var center = HexCenter(target, surfaceHeight + 0.025f);
                AddDisc(vertices, triangles, center, hexRadius * 0.62f, 6);
            }
            return CreateMesh("Legal hex targets", vertices, triangles);
        }

        private Mesh BuildVertexMarkers(IReadOnlyList<BoardVertexId> targets)
        {
            var vertices = new List<Vector3>(targets.Count * 11);
            var triangles = new List<int>(targets.Count * 30);
            foreach (var target in targets) AddDisc(vertices, triangles, VertexCenter(target), markerRadius, 10);
            return CreateMesh("Legal vertex targets", vertices, triangles);
        }

        private Mesh BuildEdgeMarkers(IReadOnlyList<BoardEdgeId> targets)
        {
            var vertices = new List<Vector3>(targets.Count * 4);
            var triangles = new List<int>(targets.Count * 6);
            foreach (var target in targets)
            {
                var first = HexCenter(target.A, surfaceHeight + 0.03f);
                var second = HexCenter(target.B, surfaceHeight + 0.03f);
                var direction = (second - first).normalized;
                var midpoint = (first + second) * 0.5f;
                var along = new Vector3(-direction.z, 0f, direction.x) * (hexRadius * 0.48f);
                var across = direction * (roadWidth * 0.5f);
                var start = vertices.Count;
                vertices.Add(midpoint - along - across);
                vertices.Add(midpoint + along - across);
                vertices.Add(midpoint + along + across);
                vertices.Add(midpoint - along + across);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }
            return CreateMesh("Legal edge targets", vertices, triangles);
        }

        private void CreateMarkers(string objectName, Mesh mesh, Color color)
        {
            var marker = new GameObject(objectName);
            marker.transform.SetParent(transform, false);
            marker.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = GrayboxMaterialFactory.Create(objectName + " Material", color);
            marker.AddComponent<MeshRenderer>().sharedMaterial = material;
            meshes.Add(mesh);
            materials.Add(material);
            markerObjects.Add(marker);
        }

        private static Mesh CreateMesh(string meshName, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = meshName };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Vector3 VertexCenter(BoardVertexId vertex)
        {
            var a = HexCenter(vertex.A, surfaceHeight + 0.04f);
            var b = HexCenter(vertex.B, surfaceHeight + 0.04f);
            var c = HexCenter(vertex.C, surfaceHeight + 0.04f);
            return (a + b + c) / 3f;
        }

        private Vector3 HexCenter(AxialCoord position, float y) =>
            new Vector3(Mathf.Sqrt(3f) * hexRadius * (position.Q + position.R * 0.5f), y, 1.5f * hexRadius * position.R);

        private static void AddDisc(List<Vector3> vertices, List<int> triangles, Vector3 center, float radius, int segments)
        {
            var centerIndex = vertices.Count;
            vertices.Add(center);
            for (var i = 0; i < segments; i++)
            {
                var angle = Mathf.Deg2Rad * (30f + 360f * i / segments);
                vertices.Add(center + new Vector3(radius * Mathf.Cos(angle), 0f, radius * Mathf.Sin(angle)));
            }
            for (var i = 0; i < segments; i++)
            {
                triangles.Add(centerIndex);
                triangles.Add(centerIndex + 1 + (i + 1) % segments);
                triangles.Add(centerIndex + 1 + i);
            }
        }

        private void ClearMarkers()
        {
            foreach (var marker in markerObjects) DestroyGenerated(marker);
            foreach (var mesh in meshes) DestroyGenerated(mesh);
            foreach (var material in materials) DestroyGenerated(material);
            markerObjects.Clear();
            meshes.Clear();
            materials.Clear();
        }

        private void OnDestroy() => ClearMarkers();

        private static void DestroyGenerated(UnityEngine.Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
