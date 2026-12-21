// SPDX-License-Identifier: MIT

using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Moves the listener through the arena. Hold the right mouse button to look around.</summary>
    public sealed class SpellFlyCamera : MonoBehaviour
    {
        private bool _looking;
        private float _pitch;
        private float _yaw;

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null) { ReleaseMouse(); return; }
            var beginLook = mouse.rightButton.wasPressedThisFrame;
            var holdLook = mouse.rightButton.isPressed;
            var delta = mouse.delta.ReadValue() * 0.15f;
            var direction = new Vector3(Axis(keys.dKey.isPressed, keys.aKey.isPressed),
                Axis(keys.eKey.isPressed, keys.qKey.isPressed), Axis(keys.wKey.isPressed, keys.sKey.isPressed));
            var fast = keys.shiftKey.isPressed;
#else
            var beginLook = Input.GetMouseButtonDown(1);
            var holdLook = Input.GetMouseButton(1);
            var delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f;
            var direction = new Vector3(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)),
                Axis(Input.GetKey(KeyCode.E), Input.GetKey(KeyCode.Q)), Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)));
            var fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            if (beginLook)
            {
                _yaw = transform.eulerAngles.y;
                _pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
                _looking = true;
                Cursor.lockState = CursorLockMode.Locked;
            }
            if (_looking && (!holdLook || Cursor.lockState != CursorLockMode.Locked)) ReleaseMouse();
            if (_looking)
            {
                _yaw += delta.x;
                _pitch = Mathf.Clamp(_pitch - delta.y, -85f, 85f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
            var movement = transform.right * direction.x + Vector3.up * direction.y + transform.forward * direction.z;
            transform.position += Vector3.ClampMagnitude(movement, 1f) * ((fast ? 14f : 5f) * Time.unscaledDeltaTime);
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseMouse();
        }

        private void OnDisable() => ReleaseMouse();

        private void ReleaseMouse()
        {
            if (!_looking) return;
            _looking = false;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
