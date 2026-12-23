#nullable enable
using System;
using Camitan.Content;
using Camitan.Game.Rules;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>
    /// Plays the Visual Theme's baked dice throws into a tray beside the board when a <see cref="DiceRolledEvent"/>
    /// starts, following the animation queue's progress (1x, 2x, pause, skip). The dice stay at rest until the next roll.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DiceThrowView : MonoBehaviour
    {
        private const string TrayName = "Dice Tray";
        private static readonly string[] DieMeshPaths = { "Die_A/Die_A_Mesh", "Die_B/Die_B_Mesh" };

        [SerializeField] private VisualTheme? theme;
        [SerializeField, Tooltip("Tray pivot (on the felt) in board space, beside the island and in view of the default camera.")]
        private Vector3 trayPosition = new Vector3(6.1f, 0.05f, -0.35f);
        [SerializeField, Tooltip("Tray yaw in degrees; dice are thrown along the tray's local +X, -90 throws away from the camera.")]
        private float trayYaw = -90f;
        [SerializeField, Min(0.1f), Tooltip("Uniform scale of tray and throws; dice are 0.2 units wide at 1.")]
        private float trayScale = 1.4f;

        private BoardEventAnimationQueue? queue;
        private Transform? tray;
        private GameObject? currentThrow;
        private AnimationClip? clip;
        private DiceRolledEvent? rolling;
        private readonly Quaternion[] resultRotations = new Quaternion[2];
        private int nextThrow;
        private bool shown = true;

        /// <summary>Visual Theme providing the tray and throws; without them the view does nothing (graybox).</summary>
        public VisualTheme? Theme
        {
            get => theme;
            set => theme = value;
        }

        private bool HasDice => theme != null && theme.DiceTray != null && theme.DiceThrows.Length > 0;

        /// <summary>
        /// Mesh-local normal of a die face in the generated throws (art/blender/dice/dice.py, imported with axis
        /// conversion): 1 = -Z, 6 = +Z, 2 = -Y, 5 = +Y, 3 = +X, 4 = -X. Every clip ends with face 1 up.
        /// </summary>
        public static Vector3 FaceNormal(int value) => value switch
        {
            1 => Vector3.back,
            6 => Vector3.forward,
            2 => Vector3.down,
            5 => Vector3.up,
            3 => Vector3.right,
            4 => Vector3.left,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Die faces are 1 to 6.")
        };

        /// <summary>The die mesh (0 = first die, 1 = second) of the current throw, or null before the first roll.</summary>
        public Transform? DieMesh(int index) => currentThrow == null ? null : currentThrow.transform.Find(DieMeshPaths[index]);

        /// <summary>
        /// Follows the queue's dice events and stretches them to the longest throw. Without its own theme the view
        /// uses the theme of a <see cref="BoardView"/> on the same GameObject.
        /// </summary>
        public void Bind(BoardEventAnimationQueue animationQueue)
        {
            if (animationQueue == null) throw new ArgumentNullException(nameof(animationQueue));
            Unbind();
            if (theme == null && TryGetComponent<BoardView>(out var board)) theme = board.Theme;
            queue = animationQueue;
            queue.AnimationStarted += OnAnimationStarted;
            queue.AnimationCompleted += OnAnimationCompleted;
            if (!HasDice) return;
            var longest = 0f;
            foreach (var diceThrow in theme!.DiceThrows) longest = Mathf.Max(longest, ClipOf(diceThrow).length);
            queue.DiceEventDurationSeconds = longest;
            EnsureTray();
        }

        /// <summary>Shows or hides tray and dice, for screens that present only the island.</summary>
        public void SetVisible(bool visible)
        {
            shown = visible;
            if (tray != null) tray.gameObject.SetActive(visible);
        }

        /// <summary>Takes the dice off the tray, for example when a new match starts.</summary>
        public void Clear()
        {
            DestroyObject(currentThrow);
            currentThrow = null;
            clip = null;
            rolling = null;
        }

        /// <summary>Poses the dice at the queue's current progress; called every frame and by tests.</summary>
        public void Sample()
        {
            if (rolling != null && queue != null && ReferenceEquals(queue.CurrentEvent, rolling))
                SampleAt(queue.CurrentEventElapsedSeconds);
        }

        private void LateUpdate() => Sample();

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (queue == null) return;
            queue.AnimationStarted -= OnAnimationStarted;
            queue.AnimationCompleted -= OnAnimationCompleted;
            queue = null;
        }

        private void OnAnimationStarted(GameEvent gameEvent)
        {
            if (!(gameEvent is DiceRolledEvent roll) || !HasDice) return;
            EnsureTray();
            DestroyObject(currentThrow);
            var throws = theme!.DiceThrows;
            currentThrow = Instantiate(throws[nextThrow++ % throws.Length], tray, false);
            currentThrow.name = "Dice Throw";
            var animation = currentThrow.GetComponent<Animation>();
            clip = animation.clip;
            // Sampled manually so queue speed, pause and skip drive the throw; never let it play on its own.
            animation.playAutomatically = false;
            animation.Stop();
            animation.enabled = false;
            ApplyMaterial(currentThrow);
            for (var die = 0; die < resultRotations.Length; die++)
                resultRotations[die] = Quaternion.FromToRotation(FaceNormal(roll.Dice[die]), FaceNormal(1));
            rolling = roll;
            SampleAt(0f);
        }

        private void OnAnimationCompleted(GameEvent gameEvent)
        {
            if (!ReferenceEquals(gameEvent, rolling) || clip == null) return;
            SampleAt(clip.length);
            rolling = null;
        }

        private void SampleAt(float seconds)
        {
            if (currentThrow == null || clip == null) return;
            clip.SampleAnimation(currentThrow, Mathf.Clamp(seconds, 0f, clip.length));
            // The clip keys the mesh children too; the result is a rotation of the mesh under its animated root.
            for (var die = 0; die < DieMeshPaths.Length; die++)
            {
                var mesh = DieMesh(die);
                if (mesh != null) mesh.localRotation = resultRotations[die];
            }
        }

        private void EnsureTray()
        {
            if (tray != null) return;
            tray = new GameObject(TrayName).transform;
            tray.SetParent(transform, false);
            tray.localPosition = trayPosition;
            tray.localRotation = Quaternion.Euler(0f, trayYaw, 0f);
            tray.localScale = Vector3.one * trayScale;
            var model = Instantiate(theme!.DiceTray!, tray, false);
            model.name = "Tray";
            ApplyMaterial(model);
            tray.gameObject.SetActive(shown);
        }

        private void ApplyMaterial(GameObject model)
        {
            if (theme!.ModelMaterial == null) return;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = theme.ModelMaterial;
        }

        private static AnimationClip ClipOf(GameObject diceThrow)
        {
            var animation = diceThrow.GetComponent<Animation>();
            if (animation == null || animation.clip == null)
                throw new InvalidOperationException($"Dice throw '{diceThrow.name}' has no baked clip.");
            return animation.clip;
        }

        private static void DestroyObject(GameObject? instance)
        {
            if (instance == null) return;
            instance.SetActive(false);
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }
    }
}
