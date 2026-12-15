using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    /// <summary>
    /// Fixed-angle isometric camera. Follows its target until the player pans
    /// (middle mouse drag or arrow keys); F snaps back. Mouse wheel zooms.
    /// </summary>
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Range(10f, 89f)] private float pitch = 35f;
        [SerializeField] private float yaw = 45f;
        [SerializeField, Min(1f)] private float distance = 30f;
        [SerializeField, Min(0f)] private float smooth = 5f;
        [SerializeField] private bool orthographic = true;
        [SerializeField, Min(1f)] private float orthographicSize = 12f;

        [Header("Player control")]
        [SerializeField] private bool allowPanAndZoom;
        [SerializeField, Min(1f)] private float minSize = 8f;
        [SerializeField, Min(1f)] private float maxSize = 40f;
        [SerializeField, Min(0f)] private float zoomStep = 1.5f;
        [SerializeField, Min(0f)] private float keyPanSpeed = 30f;
        [SerializeField] private Rect bounds = new Rect(-20f, -20f, 160f, 124f);

        private Camera _camera;
        private Vector3 _focus;
        private bool _following = true;

        public bool Following => _following;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            ApplyView();
            if (target != null) _focus = target.position;
            transform.position = _focus - transform.forward * distance;
        }

        public bool PlayerControl
        {
            get => allowPanAndZoom;
            set => allowPanAndZoom = value;
        }

        public void SetFollow(bool follow) => _following = follow;

        public void SetBounds(Rect rect) => bounds = rect;

        /// <summary>Jumps straight to the target, e.g. after a restart.</summary>
        public void Snap()
        {
            ApplyView();
            if (target != null) _focus = target.position;
            _following = true;
            transform.position = _focus - transform.forward * distance;
        }

        private void LateUpdate()
        {
            if (allowPanAndZoom) ReadPlayerInput();
            else if (target == null) return;

            if (_following && target != null) _focus = target.position;
            if (allowPanAndZoom) _focus = ClampToBounds(_focus);

            ApplyView();
            float blend = 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, _focus - transform.forward * distance, blend);
        }

        private void ReadPlayerInput()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f && !UIInput.PointerOverUI())
                    orthographicSize = Mathf.Clamp(orthographicSize - Mathf.Sign(scroll) * zoomStep, minSize, maxSize);

                if (mouse.middleButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        float worldPerPixel = 2f * orthographicSize / Mathf.Max(1, Screen.height);
                        PanBy(-delta * worldPerPixel);
                    }
                }
            }

            if (keyboard != null)
            {
                Vector2 dir = Vector2.zero;
                if (keyboard.leftArrowKey.isPressed) dir.x -= 1f;
                if (keyboard.rightArrowKey.isPressed) dir.x += 1f;
                if (keyboard.upArrowKey.isPressed) dir.y += 1f;
                if (keyboard.downArrowKey.isPressed) dir.y -= 1f;
                if (dir != Vector2.zero) PanBy(dir.normalized * keyPanSpeed * (orthographicSize / 15f) * Time.unscaledDeltaTime);

                if (keyboard.fKey.wasPressedThisFrame) _following = true;
            }
        }

        /// <summary>Screen-space pan: x is right on screen, y is up on screen, projected onto the ground.</summary>
        private void PanBy(Vector2 screenDelta)
        {
            Vector3 right = transform.right;
            right.y = 0f;
            Vector3 up = transform.up;
            up.y = 0f;
            float upScale = 1f / Mathf.Max(0.2f, Mathf.Sin(pitch * Mathf.Deg2Rad));

            _focus += right.normalized * screenDelta.x + up.normalized * (screenDelta.y * upScale);
            _following = false;
        }

        private Vector3 ClampToBounds(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, bounds.xMin, bounds.xMax);
            p.z = Mathf.Clamp(p.z, bounds.yMin, bounds.yMax);
            return p;
        }

        private void ApplyView()
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            if (_camera == null) return;
            _camera.orthographic = orthographic;
            if (orthographic) _camera.orthographicSize = orthographicSize;
        }
    }
}
