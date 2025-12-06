using UnityEngine;
using UnityEngine.InputSystem;

namespace Atherion.Camera
{
    /// <summary>
    /// Free-flying camera controller for viewing the swarm from above.
    /// Supports WASD movement, mouse look, and scroll wheel zoom.
    /// Uses the new Input System.
    /// </summary>
    public class FreeCameraController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Base movement speed")]
        public float MoveSpeed = 50f;

        [Tooltip("Movement speed multiplier when holding Shift")]
        public float SprintMultiplier = 3f;

        [Tooltip("Smooth movement interpolation")]
        public float MovementSmoothness = 10f;

        [Header("Rotation Settings")]
        [Tooltip("Mouse sensitivity for rotation")]
        public float MouseSensitivity = 0.1f;

        [Tooltip("Smooth rotation interpolation")]
        public float RotationSmoothness = 15f;

        [Header("Zoom Settings")]
        [Tooltip("Scroll wheel zoom speed")]
        public float ZoomSpeed = 20f;

        [Tooltip("Minimum altitude")]
        public float MinHeight = 5f;

        [Tooltip("Maximum altitude")]
        public float MaxHeight = 500f;

        [Header("Constraints")]
        [Tooltip("Minimum vertical look angle")]
        public float MinVerticalAngle = -89f;

        [Tooltip("Maximum vertical look angle")]
        public float MaxVerticalAngle = 89f;

        private Vector3 _targetPosition;
        private float _targetYaw;
        private float _targetPitch;
        private bool _isRotating;

        // Input System references
        private Mouse _mouse;
        private Keyboard _keyboard;

        private void Start()
        {
            _targetPosition = transform.position;
            Vector3 eulerAngles = transform.eulerAngles;
            _targetYaw = eulerAngles.y;
            _targetPitch = eulerAngles.x;

            // Normalize pitch to -180 to 180 range
            if (_targetPitch > 180f)
                _targetPitch -= 360f;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Get Input System devices
            _mouse = Mouse.current;
            _keyboard = Keyboard.current;
        }

        private void Update()
        {
            // Ensure devices are available
            if (_mouse == null) _mouse = Mouse.current;
            if (_keyboard == null) _keyboard = Keyboard.current;

            if (_mouse == null || _keyboard == null)
                return;

            HandleRotationInput();
            HandleMovementInput();
            HandleZoomInput();
            ApplyTransform();
        }

        private void HandleRotationInput()
        {
            // Right mouse button for rotation
            if (_mouse.rightButton.wasPressedThisFrame)
            {
                _isRotating = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (_mouse.rightButton.wasReleasedThisFrame)
            {
                _isRotating = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (_isRotating)
            {
                Vector2 mouseDelta = _mouse.delta.ReadValue();
                float mouseX = mouseDelta.x * MouseSensitivity;
                float mouseY = mouseDelta.y * MouseSensitivity;

                _targetYaw += mouseX;
                _targetPitch -= mouseY;
                _targetPitch = Mathf.Clamp(_targetPitch, MinVerticalAngle, MaxVerticalAngle);
            }
        }

        private void HandleMovementInput()
        {
            float speedMultiplier = _keyboard.leftShiftKey.isPressed ? SprintMultiplier : 1f;
            float currentSpeed = MoveSpeed * speedMultiplier;

            Vector3 inputDirection = Vector3.zero;

            // WASD movement
            if (_keyboard.wKey.isPressed) inputDirection += Vector3.forward;
            if (_keyboard.sKey.isPressed) inputDirection += Vector3.back;
            if (_keyboard.aKey.isPressed) inputDirection += Vector3.left;
            if (_keyboard.dKey.isPressed) inputDirection += Vector3.right;

            // Vertical movement
            if (_keyboard.eKey.isPressed || _keyboard.spaceKey.isPressed) inputDirection += Vector3.up;
            if (_keyboard.qKey.isPressed || _keyboard.leftCtrlKey.isPressed) inputDirection += Vector3.down;

            if (inputDirection.sqrMagnitude > 0.01f)
            {
                inputDirection.Normalize();

                // Transform direction based on camera orientation
                Quaternion rotation = Quaternion.Euler(0f, _targetYaw, 0f);
                Vector3 worldDirection = rotation * inputDirection;

                // Preserve vertical component
                if (Mathf.Abs(inputDirection.y) > 0.01f)
                {
                    worldDirection.y = inputDirection.y;
                }

                _targetPosition += worldDirection * currentSpeed * Time.deltaTime;
            }

            // Clamp height
            _targetPosition.y = Mathf.Clamp(_targetPosition.y, MinHeight, MaxHeight);
        }

        private void HandleZoomInput()
        {
            Vector2 scrollValue = _mouse.scroll.ReadValue();
            float scrollDelta = scrollValue.y / 120f; // Normalize scroll value

            if (Mathf.Abs(scrollDelta) > 0.01f)
            {
                // Move forward/backward based on scroll
                Vector3 forward = transform.forward;
                _targetPosition += forward * scrollDelta * ZoomSpeed;
                _targetPosition.y = Mathf.Clamp(_targetPosition.y, MinHeight, MaxHeight);
            }
        }

        private void ApplyTransform()
        {
            // Smooth position
            transform.position = Vector3.Lerp(
                transform.position,
                _targetPosition,
                Time.deltaTime * MovementSmoothness
            );

            // Smooth rotation
            Quaternion targetRotation = Quaternion.Euler(_targetPitch, _targetYaw, 0f);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                Time.deltaTime * RotationSmoothness
            );
        }

        /// <summary>
        /// Teleport camera to a specific position looking at a target.
        /// </summary>
        public void SetPositionAndLookAt(Vector3 position, Vector3 lookAtTarget)
        {
            _targetPosition = position;
            transform.position = position;

            Vector3 direction = (lookAtTarget - position).normalized;
            if (direction.sqrMagnitude > 0.001f)
            {
                _targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                _targetPitch = -Mathf.Asin(direction.y) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(_targetPitch, _targetYaw, 0f);
            }
        }
    }
}
