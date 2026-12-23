#nullable enable
using UnityEngine;
using UnityEngine.InputSystem;

namespace Camitan.Presentation.Board
{
    /// <summary>Maps semantic desktop and touch actions to the board camera rig.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoardCameraRig))]
    public sealed class BoardCameraInput : MonoBehaviour
    {
        private InputActionMap? actions;
        private InputAction? panHold;
        private InputAction? panDelta;
        private InputAction? orbitHold;
        private InputAction? orbitDelta;
        private InputAction? zoom;
        private BoardCameraRig? rig;
        private Vector2 previousTouchOne;
        private Vector2 previousTouchTwo;
        private bool hasTouchPair;

        public const string ActionMapName = "BoardCamera";

        private void Awake() => rig = GetComponent<BoardCameraRig>();

        private void OnEnable()
        {
            actions = new InputActionMap(ActionMapName);
            panHold = actions.AddAction("PanHold", InputActionType.Button);
            panHold.AddBinding("<Mouse>/rightButton");
            panHold.AddBinding("<Touchscreen>/primaryTouch/press");

            panDelta = actions.AddAction("PanDelta", InputActionType.Value, expectedControlLayout: "Vector2");
            panDelta.AddBinding("<Mouse>/delta");
            panDelta.AddBinding("<Touchscreen>/primaryTouch/delta");

            orbitHold = actions.AddAction("OrbitHold", InputActionType.Button);
            orbitHold.AddBinding("<Mouse>/middleButton");
            orbitDelta = actions.AddAction("OrbitDelta", InputActionType.Value, expectedControlLayout: "Vector2");
            orbitDelta.AddBinding("<Mouse>/delta");

            zoom = actions.AddAction("Zoom", InputActionType.Value, expectedControlLayout: "Axis");
            zoom.AddBinding("<Mouse>/scroll/y");

            actions.Enable();
        }

        private void Update()
        {
            if (rig == null || actions == null || rig.IsInShot) return;
            if (panHold!.IsPressed() && !HasTouchPair()) rig.Pan(panDelta!.ReadValue<Vector2>());
            if (orbitHold!.IsPressed()) rig.Orbit(orbitDelta!.ReadValue<Vector2>());

            var scroll = zoom!.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.01f) rig.Zoom(scroll);
            ApplyTouchPinchZoom();
        }

        private void ApplyTouchPinchZoom()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen == null || touchscreen.touches.Count < 2) return;
            var first = touchscreen.touches[0];
            var second = touchscreen.touches[1];
            if (!first.press.isPressed || !second.press.isPressed)
            {
                hasTouchPair = false;
                return;
            }

            var firstPosition = first.position.ReadValue();
            var secondPosition = second.position.ReadValue();
            if (hasTouchPair)
            {
                var previousDistance = Vector2.Distance(previousTouchOne, previousTouchTwo);
                var currentDistance = Vector2.Distance(firstPosition, secondPosition);
                var pinchDelta = currentDistance - previousDistance;
                if (Mathf.Abs(pinchDelta) > 0.01f) rig!.Zoom(pinchDelta);
            }
            previousTouchOne = firstPosition;
            previousTouchTwo = secondPosition;
            hasTouchPair = true;
        }

        private static bool HasTouchPair()
        {
            var touchscreen = Touchscreen.current;
            return touchscreen != null && touchscreen.touches.Count >= 2
                && touchscreen.touches[0].press.isPressed && touchscreen.touches[1].press.isPressed;
        }

        private void OnDisable()
        {
            actions?.Disable();
            actions?.Dispose();
            actions = null;
            panHold = null;
            panDelta = null;
            orbitHold = null;
            orbitDelta = null;
            zoom = null;
            hasTouchPair = false;
        }
    }
}
