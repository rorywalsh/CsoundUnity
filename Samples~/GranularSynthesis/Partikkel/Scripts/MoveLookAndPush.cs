using UnityEngine;

namespace Csound.Unity.Samples.GranularSynthesis.Partikkel
{
    /// <summary>Handles first-person movement and lets the player push or drag parameter cubes.</summary>
    public class MoveLookAndPush : MonoBehaviour
    {
        #region Fields
        [SerializeField, Tooltip("Mouse sensitivity for looking around.")] float _mouseSpeed = 3;
        [SerializeField, Tooltip("Player movement speed.")] float _speed = 50;
        [Tooltip("The push power of the player towards the rigidbodies")]
        [SerializeField] float _pushPower = 2f;

        private CharacterController _controller;
        private float _startY;
        private Vector2 _rotation = Vector2.zero;
        private Rigidbody _grabbedCube;
        private Vector3 _grabOffset;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
        private static bool _inputWarningShown = false;
#endif
        #endregion

        #region Unity Messages
        void Start()
        {
            _controller = GetComponent<CharacterController>();
            _startY = transform.position.y;
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            if (Application.isFocused) Cursor.lockState = CursorLockMode.Locked;
#endif
        }

        void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            if (!Application.isFocused || Input.GetKeyDown(KeyCode.Escape))
            {
                ReleaseCursor();
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                _grabbedCube = null;
                if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
                return;
            }

            _rotation.y += Input.GetAxis("Mouse X");
            _rotation.x += -Input.GetAxis("Mouse Y");

            transform.eulerAngles = (Vector2)_rotation * _mouseSpeed;

            var x = Input.GetAxis("Horizontal");
            var z = Input.GetAxis("Vertical");
            var move = transform.right * x + transform.forward * z;
            move.y = 0.0f;
            _controller.Move(move * _speed * Time.deltaTime);
            // clamp the movement on the y axis
            transform.position = new Vector3(transform.position.x, _startY, transform.position.z);

            if (!Input.GetMouseButton(0)) _grabbedCube = null;
            if (Input.GetMouseButtonDown(0))
            {
                _grabbedCube = FindCubeToGrab();
                if (_grabbedCube) _grabOffset = transform.InverseTransformPoint(_grabbedCube.position);
            }
#else
            if (!_inputWarningShown)
            {
                _inputWarningShown = true;
                Debug.LogWarning("[CsoundUnity Samples] MoveLookAndPush requires the Legacy Input Manager. Disable Input System Package (New) in Project Settings > Player to enable interaction.");
            }
#endif
        }

        void FixedUpdate()
        {
            if (!_grabbedCube || Cursor.lockState != CursorLockMode.Locked) return;

            var offset = transform.TransformPoint(_grabOffset) - _grabbedCube.position;
            offset.y = 0f;
            var targetVelocity = Vector3.ClampMagnitude(offset * 8f, 15f);
            var velocity = _grabbedCube.GetPointVelocity(_grabbedCube.worldCenterOfMass);
            _grabbedCube.AddForce(targetVelocity - velocity, ForceMode.VelocityChange);
        }

        void OnGUI()
        {
            if (Cursor.lockState == CursorLockMode.Locked && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(Screen.width / 2f - 2f, Screen.height / 2f - 2f, 4f, 4f), Texture2D.whiteTexture);
        }

        void OnDisable()
        {
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            ReleaseCursor();
#endif
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body = hit.collider.attachedRigidbody;
            // do nothing if there's no rigidbody
            if (body == null || body.isKinematic || body == _grabbedCube) return;
            // this could be superfluous, discards the cases where the player pushes the objects downwards
            if (hit.moveDirection.y < -0.1f) return;

            // Calculate push direction from move direction,
            // only push objects to the sides, never up and down
            var pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            // Apply the push
            // use a point slightly above the center of the object as the hit position
            body.AddForceAtPosition(pushDir * _speed * _pushPower, new Vector3(0, 0.5f, 0));
        }
        #endregion

        private Rigidbody FindCubeToGrab()
        {
            var ray = new Ray(transform.position, transform.forward);
            var reach = 12f;
            if (Physics.Raycast(ray, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody && hit.rigidbody.TryGetComponent<ParameterSetter>(out _))
                    return hit.rigidbody;

                reach = hit.distance;
            }

            if (Physics.SphereCast(ray, 0.3f, out hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.rigidbody && hit.rigidbody.TryGetComponent<ParameterSetter>(out _))
                return hit.rigidbody;

            return null;
        }

        private void ReleaseCursor()
        {
            _grabbedCube = null;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
