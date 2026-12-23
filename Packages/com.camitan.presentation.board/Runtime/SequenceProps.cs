#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>
    /// Scaffold, dust, and confetti of one action sequence. Small vertex-colored cubes share the theme's model material;
    /// positions are ballistic functions of time, so they can be sampled at any moment and need no particle system.
    /// </summary>
    internal sealed class SequenceProps : IDisposable
    {
        private static readonly Color Wood = new Color(0.62f, 0.42f, 0.24f);
        private static readonly Color Dust = new Color(0.93f, 0.88f, 0.78f);
        private static readonly Color[] Party = { new Color(1f, 0.8f, 0.18f), new Color(1f, 0.43f, 0.6f), Color.white };
        private readonly GameObject root;
        private readonly List<Bit> bits = new List<Bit>();
        private readonly List<Transform> scaffold = new List<Transform>();
        private readonly Dictionary<Color, Mesh> meshes = new Dictionary<Color, Mesh>();
        private readonly Material? material;
        private readonly Material? ownedMaterial;
        private readonly ActionSequenceView.Stage stage;
        private uint random = 2463534242u;

        internal SequenceProps(Transform parent, Material? modelMaterial, Vector3 spot, Quaternion rotation, Color player, ActionSequenceView.Stage stage)
        {
            this.stage = stage;
            ownedMaterial = modelMaterial == null ? GrayboxMaterialFactory.Create("Sequence Props", Color.white) : null;
            material = modelMaterial != null ? modelMaterial : ownedMaterial;
            root = new GameObject("Action Sequence Props");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(spot, rotation);
            var road = stage.Kind == ActionSequenceView.StageKind.Road;
            var bandit = stage.Kind == ActionSequenceView.StageKind.Bandit;
            if (!road && !bandit) BuildScaffold(stage.Kind == ActionSequenceView.StageKind.Town ? 1.35f : 1f);
            for (var strike = 0; strike < stage.Strikes.Length; strike++)
            {
                if (bandit && strike < stage.Strikes.Length - 1) continue;
                AddDust(stage.Strikes[strike], road ? (strike + 0.5f) / stage.Strikes.Length - 0.5f : 0f, road ? 7 : 16);
            }
            if (!bandit) AddConfetti(stage.DoneTime, player, road ? 16 : 40);
        }

        internal void Sample(float time)
        {
            var up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.45f, 0.05f, time)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stage.DoneTime - 0.15f, stage.DoneTime + 0.05f, time)));
            foreach (var beam in scaffold)
            {
                beam.gameObject.SetActive(up > 0.01f);
                beam.parent.localScale = new Vector3(1f, Mathf.Max(0.001f, up), 1f);
            }
            foreach (var bit in bits)
            {
                var age = time - bit.Start;
                var alive = age >= 0f && age < bit.Life;
                bit.Transform.gameObject.SetActive(alive);
                if (!alive) continue;
                var progress = age / bit.Life;
                bit.Transform.localPosition = bit.Origin + bit.Velocity * age * (1f - bit.Drag * progress) + Vector3.down * (0.5f * bit.Gravity * age * age);
                bit.Transform.localRotation = Quaternion.Euler(bit.Spin * age);
                bit.Transform.localScale = bit.Size * (bit.Gravity > 0f ? Mathf.Clamp01((1f - progress) * 4f) : Mathf.Sin(Mathf.Sqrt(progress) * Mathf.PI));
            }
        }

        public void Dispose()
        {
            Destroy(root);
            foreach (var mesh in meshes.Values) Destroy(mesh);
            if (ownedMaterial != null) Destroy(ownedMaterial);
        }

        private void BuildScaffold(float scale)
        {
            var frame = new GameObject("Scaffold").transform;
            frame.SetParent(root.transform, false);
            var side = 0.21f * scale;
            var height = 0.4f * scale;
            for (var x = -1; x <= 1; x += 2)
                for (var z = -1; z <= 1; z += 2)
                    Beam(frame, new Vector3(x * side, height * 0.5f, z * side), new Vector3(0.018f, height, 0.018f));
            for (var level = 1; level <= 2; level++)
            {
                var y = height * level * 0.42f;
                Beam(frame, new Vector3(0f, y, side), new Vector3(side * 2.2f, 0.014f, 0.036f));
                Beam(frame, new Vector3(0f, y, -side), new Vector3(side * 2.2f, 0.014f, 0.036f));
                Beam(frame, new Vector3(side, y + 0.014f, 0f), new Vector3(0.036f, 0.014f, side * 2.2f));
                Beam(frame, new Vector3(-side, y + 0.014f, 0f), new Vector3(0.036f, 0.014f, side * 2.2f));
            }
        }

        private void Beam(Transform frame, Vector3 position, Vector3 size)
        {
            var beam = Cube(frame, "Beam", Wood);
            beam.localPosition = position;
            beam.localScale = size;
            scaffold.Add(beam);
        }

        private void AddDust(float start, float along, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var angle = (index + Next()) / count * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0.35f + Next() * 0.4f, Mathf.Sin(angle));
                bits.Add(new Bit(Cube(root.transform, "Dust", Dust), start, 0.5f + Next() * 0.2f, new Vector3(along, 0.03f, 0f) + direction * 0.1f,
                    direction * (0.4f + Next() * 0.35f), 0f, 0.55f, new Vector3(Next(), Next(), Next()) * 300f, Vector3.one * (0.022f + Next() * 0.03f)));
            }
        }

        private void AddConfetti(float start, Color player, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var angle = Next() * Mathf.PI * 2f;
                var spread = 0.25f + Next() * 0.75f;
                var color = index % 2 == 0 ? player : Party[index / 2 % Party.Length];
                bits.Add(new Bit(Cube(root.transform, "Confetti", color), start + Next() * 0.08f, 0.8f + Next() * 0.35f, new Vector3(0f, 0.25f, 0f),
                    new Vector3(Mathf.Cos(angle) * spread, 1.5f + Next() * 1.1f, Mathf.Sin(angle) * spread), 4.2f, 0f,
                    new Vector3(Next(), Next(), Next()) * 900f, new Vector3(0.036f, 0.006f, 0.024f)));
            }
        }

        private Transform Cube(Transform parent, string name, Color color)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = MeshOf(color);
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            item.SetActive(false);
            return item.transform;
        }

        private Mesh MeshOf(Color color)
        {
            if (meshes.TryGetValue(color, out var cached)) return cached;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var tangent = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                var other = Vector3.Cross(normal, tangent);
                var first = vertices.Count;
                vertices.Add((normal - tangent - other) * 0.5f);
                vertices.Add((normal + tangent - other) * 0.5f);
                vertices.Add((normal + tangent + other) * 0.5f);
                vertices.Add((normal - tangent + other) * 0.5f);
                for (var corner = 0; corner < 4; corner++) normals.Add(normal);
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var colors = new Color[vertices.Count];
            for (var index = 0; index < colors.Length; index++) colors[index] = color;
            var mesh = new Mesh { name = "Sequence Cube" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            meshes.Add(color, mesh);
            return mesh;
        }

        /// <summary>Presentation-only scatter; the same sequence always looks the same.</summary>
        private float Next()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return (random & 0xffffff) / (float)0x1000000;
        }

        private static void Destroy(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        private readonly struct Bit
        {
            public Bit(Transform transform, float start, float life, Vector3 origin, Vector3 velocity, float gravity, float drag, Vector3 spin, Vector3 size)
            {
                Transform = transform;
                Start = start;
                Life = life;
                Origin = origin;
                Velocity = velocity;
                Gravity = gravity;
                Drag = drag;
                Spin = spin;
                Size = size;
            }

            public Transform Transform { get; }
            public float Start { get; }
            public float Life { get; }
            public Vector3 Origin { get; }
            public Vector3 Velocity { get; }
            public float Gravity { get; }
            public float Drag { get; }
            public Vector3 Spin { get; }
            public Vector3 Size { get; }
        }
    }
}
