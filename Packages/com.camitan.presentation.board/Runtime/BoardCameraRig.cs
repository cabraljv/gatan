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

        private void Awake()
        {
            if (cameraTransform == null) cameraTransform = GetComponentInChildren<Camera>()?.transform;
            ClampSettings();
            CaptureDefaults();
        }

        /// <summary>Returns pitch, yaw, distance, and focus to the configured starting view.</summary>
        public void ResetView(Vector3 focus)
        {
            CaptureDefaults();
            pitch = defaultPitch;
            yaw = defaultYaw;
            distance = defaultDistance;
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

        private void LateUpdate() => UpdateCameraTransform();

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
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            cameraTransform.position = focusPoint + rotation * new Vector3(0f, 0f, -distance);
            cameraTransform.rotation = rotation;
        }
    }
}
