#nullable enable
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>Applies board-relative pan, orbit and zoom without depending on game rules.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform? cameraTransform;
        [SerializeField] private Vector3 focusPoint;
        [SerializeField, Range(20f, 80f)] private float pitch = 52f;
        [SerializeField] private float yaw = 0f;
        [SerializeField, Min(0.1f)] private float distance = 11.5f;
        [SerializeField, Min(0.1f)] private float minimumDistance = 4.5f;
        [SerializeField, Min(0.1f)] private float maximumDistance = 32f;
        [SerializeField, Min(0.01f)] private float panUnitsPerInput = 0.045f;
        [SerializeField, Min(0.001f)] private float orbitDegreesPerInput = 0.18f;
        [SerializeField, Min(0.001f)] private float zoomSensitivity = 0.0015f;

        public Vector3 FocusPoint => focusPoint;
        public float Pitch => pitch;
        public float Yaw => yaw;
        public float Distance => distance;

        private float defaultPitch;
        private float defaultYaw;
        private float defaultDistance;
        private bool defaultsCaptured;
        private bool shotActive;
        private Pose shot;
        private Pose blendFrom;
        private float blend = 1f;
        private float blendSeconds = 1f;

        /// <summary>True while a scripted shot is on screen or the camera still travels back to the player's view.</summary>
        public bool IsInShot => shotActive || blend < 1f;

        private Pose PlayerView => new Pose(focusPoint, distance, pitch, yaw);

        /// <summary>
        /// Travels to a scripted close-up without touching the player's own pan, orbit, and zoom;
        /// <see cref="EndShot"/> travels back to them.
        /// </summary>
        public void PlayShot(Vector3 focus, float shotDistance, float shotPitch, float yawOffset, float seconds)
        {
            CaptureDefaults();
            BeginBlend(seconds);
            shot = new Pose(focus, shotDistance, shotPitch, yaw + yawOffset);
            shotActive = true;
        }

        public void EndShot(float seconds)
        {
            if (!shotActive) return;
            BeginBlend(seconds);
            shotActive = false;
        }

        private void BeginBlend(float seconds)
        {
            blendFrom = Displayed();
            blend = 0f;
            blendSeconds = Mathf.Max(0.01f, seconds);
        }

        private Pose Displayed()
        {
            var target = shotActive ? shot : PlayerView;
            return blend >= 1f ? target : Pose.Lerp(blendFrom, target, blend * blend * (3f - 2f * blend));
        }

        private void Awake()
        {
            if (cameraTransform == null) cameraTransform = GetComponentInChildren<Camera>()?.transform;
            ClampSettings();
            CaptureDefaults();
        }

        /// <summary>
        /// Returns to the configured starting pitch and yaw at <paramref name="focus"/>; <paramref name="distanceScale"/>
        /// backs the camera away to leave room for screen UI.
        /// </summary>
        public void ResetView(Vector3 focus, float distanceScale = 1f)
        {
            CaptureDefaults();
            pitch = defaultPitch;
            yaw = defaultYaw;
            distance = defaultDistance * distanceScale;
            focusPoint = focus;
            ClampSettings();
            UpdateCameraTransform();
        }

        private void CaptureDefaults()
        {
            if (defaultsCaptured) return;
            defaultPitch = pitch;
            defaultYaw = yaw;
            defaultDistance = distance;
            defaultsCaptured = true;
        }

        private void LateUpdate()
        {
            blend = Mathf.Min(1f, blend + Time.unscaledDeltaTime / blendSeconds);
            UpdateCameraTransform();
        }

        public void Focus(Vector3 point)
        {
            CaptureDefaults();
            focusPoint = point;
            UpdateCameraTransform();
        }

        /// <summary>Moves the board focus in its horizontal camera plane. Delta is a pointer displacement.</summary>
        public void Pan(Vector2 delta)
        {
            CaptureDefaults();
            var heading = Quaternion.Euler(0f, yaw, 0f);
            var right = heading * Vector3.right;
            var forward = heading * Vector3.forward;
            focusPoint += (-right * delta.x - forward * delta.y) * panUnitsPerInput;
            UpdateCameraTransform();
        }

        public void Orbit(Vector2 delta)
        {
            CaptureDefaults();
            yaw = Mathf.Repeat(yaw + delta.x * orbitDegreesPerInput, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * orbitDegreesPerInput, 25f, 75f);
            UpdateCameraTransform();
        }

        /// <summary>Positive input zooms in, negative input zooms out.</summary>
        public void Zoom(float input)
        {
            CaptureDefaults();
            ClampSettings();
            distance = Mathf.Clamp(distance * Mathf.Exp(-input * zoomSensitivity), minimumDistance, maximumDistance);
            UpdateCameraTransform();
        }

        private void ClampSettings()
        {
            minimumDistance = Mathf.Max(0.1f, minimumDistance);
            maximumDistance = Mathf.Max(minimumDistance, maximumDistance);
            distance = Mathf.Clamp(distance, minimumDistance, maximumDistance);
        }

        private void UpdateCameraTransform()
        {
            if (cameraTransform == null) return;
            var view = Displayed();
            var rotation = Quaternion.Euler(view.Pitch, view.Yaw, 0f);
            cameraTransform.position = view.Focus + rotation * new Vector3(0f, 0f, -view.Distance);
            cameraTransform.rotation = rotation;
        }

        private readonly struct Pose
        {
            public Pose(Vector3 focus, float distance, float pitch, float yaw)
            {
                Focus = focus;
                Distance = distance;
                Pitch = pitch;
                Yaw = yaw;
            }

            public Vector3 Focus { get; }
            public float Distance { get; }
            public float Pitch { get; }
            public float Yaw { get; }

            public static Pose Lerp(Pose from, Pose to, float time) => new Pose(Vector3.Lerp(from.Focus, to.Focus, time),
                Mathf.Lerp(from.Distance, to.Distance, time), Mathf.Lerp(from.Pitch, to.Pitch, time), Mathf.LerpAngle(from.Yaw, to.Yaw, time));
        }
    }
}
