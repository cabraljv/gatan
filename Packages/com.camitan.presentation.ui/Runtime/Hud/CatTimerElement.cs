#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>Turn clock drawn along the outline of a seat's cat head; it unwinds clockwise and turns red at the end.</summary>
    public sealed class CatTimerElement : VisualElement
    {
        public const float FullSeconds = 60f;
        private const float WarningSeconds = 15f;
        // Same outline and view box as art/ui/patada (148 x 140 units, origin at 14, 10), starting at the forehead.
        private static readonly Vector2[] Outline =
        {
            new Vector2(74, 35), new Vector2(86, 35), new Vector2(114, 18), new Vector2(115, 63), new Vector2(124, 78), new Vector2(99, 121),
            new Vector2(49, 121), new Vector2(24, 78), new Vector2(33, 63), new Vector2(34, 18), new Vector2(62, 35), new Vector2(74, 35)
        };
        private static readonly Color Calm = new Color32(255, 203, 46, 255);
        private static readonly Color Urgent = new Color32(255, 70, 70, 255);
        private static readonly Color Track = new Color32(30, 21, 51, 255);
        private float _value = FullSeconds;

        public CatTimerElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Seconds left, from <see cref="FullSeconds"/> down to 0.</summary>
        public float Value
        {
            get => _value;
            set
            {
                var clamped = Mathf.Clamp(value, 0f, FullSeconds);
                if (Mathf.Approximately(clamped, _value)) return;
                _value = clamped;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var unit = contentRect.width / 148f;
            if (unit <= 0f) return;
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;
            Stroke(painter, unit, 1f, Track, 10f);
            if (_value > 0f)
                Stroke(painter, unit, _value / FullSeconds, Color.Lerp(Urgent, Calm, _value / WarningSeconds), 6f);
        }

        private static void Stroke(Painter2D painter, float unit, float fraction, Color color, float width)
        {
            var total = 0f;
            for (var index = 1; index < Outline.Length; index++) total += Vector2.Distance(Outline[index - 1], Outline[index]);
            var remaining = total * fraction;
            painter.strokeColor = color;
            painter.lineWidth = width * unit;
            painter.BeginPath();
            painter.MoveTo(Outline[0] * unit);
            for (var index = 1; index < Outline.Length && remaining > 0f; index++)
            {
                var length = Vector2.Distance(Outline[index - 1], Outline[index]);
                painter.LineTo(Vector2.Lerp(Outline[index - 1], Outline[index], Mathf.Min(1f, remaining / length)) * unit);
                remaining -= length;
            }
            painter.Stroke();
        }
    }
}
