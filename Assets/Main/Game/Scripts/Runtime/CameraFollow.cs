using UnityEngine;

namespace Game.Runtime
{
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Range(10f, 89f)] private float pitch = 35f;
        [SerializeField] private float yaw = 45f;
        [SerializeField, Min(1f)] private float distance = 30f;
        [SerializeField, Min(0f)] private float smooth = 5f;
        [SerializeField] private bool orthographic = true;
        [SerializeField, Min(1f)] private float orthographicSize = 12f;

        private Camera _camera;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            ApplyView();
            if (target != null) transform.position = DesiredPosition();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            ApplyView();
            float blend = 1f - Mathf.Exp(-smooth * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, DesiredPosition(), blend);
        }

        private void ApplyView()
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            if (_camera == null) return;
            _camera.orthographic = orthographic;
            if (orthographic) _camera.orthographicSize = orthographicSize;
        }

        private Vector3 DesiredPosition()
        {
            return target.position - transform.forward * distance;
        }
    }
}
