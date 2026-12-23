#nullable enable
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>The HUD's few one-shot motions. They only touch scale, rotate, and opacity, and always end on the USS value.</summary>
    internal static class HudMotion
    {
        /// <summary>Quick swell: something changed here.</summary>
        public static void Punch(VisualElement element, float amount = 0.28f, int milliseconds = 320) =>
            Play(element, milliseconds, (target, time) => SetScale(target, 1f + amount * Mathf.Sin(time * Mathf.PI) * (1f - time * 0.4f)));

        /// <summary>Head shake: it is this cat's turn.</summary>
        public static void Wobble(VisualElement element) =>
            Play(element, 620, (target, time) =>
                target.style.rotate = new Rotate(Angle.Degrees(Mathf.Sin(time * Mathf.PI * 4f) * 9f * (1f - time))));

        /// <summary>Appears with a small overshoot.</summary>
        public static void Pop(VisualElement element, int milliseconds = 260) =>
            Play(element, milliseconds, (target, time) => SetScale(target, Mathf.LerpUnclamped(0.7f, 1f, OutBack(time))));

        public static float OutBack(float time)
        {
            const float overshoot = 1.9f;
            var shifted = time - 1f;
            return 1f + (overshoot + 1f) * shifted * shifted * shifted + overshoot * shifted * shifted;
        }

        private static void SetScale(VisualElement element, float scale) => element.style.scale = new Scale(new Vector2(scale, scale));

        private static void Play(VisualElement element, int milliseconds, Action<VisualElement, float> step)
        {
            if (element.panel == null) return;
            element.experimental.animation.Start(0f, 1f, milliseconds, (target, time) =>
            {
                if (time < 1f)
                {
                    step(target, time);
                    return;
                }
                target.style.scale = StyleKeyword.Null;
                target.style.rotate = StyleKeyword.Null;
            }).Ease(value => value);
        }
    }
}
