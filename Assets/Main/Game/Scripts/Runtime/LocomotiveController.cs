using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    public sealed class LocomotiveController : MonoBehaviour
    {
        [SerializeField] private TrackLayout track;
        [SerializeField, Min(0f)] private float maxSpeed = 12f;
        [SerializeField, Min(0f)] private float acceleration = 6f;
        [SerializeField, Min(0f)] private float friction = 2f;
        [SerializeField] private float heightOffset = 0.6f;
        [SerializeField, Min(0f)] private float turnSharpness = 12f;

        private float _distance;
        private float _speed;

        public float Distance => _distance;
        public float Speed => _speed;

        private void Start()
        {
            if (track == null)
            {
                Debug.LogError("LocomotiveController needs a TrackLayout reference.", this);
                enabled = false;
                return;
            }

            track.Evaluate(_distance, out var position, out var rotation);
            transform.SetPositionAndRotation(position + Vector3.up * heightOffset, rotation);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float input = ReadThrottle();

            float target = input * maxSpeed;
            float rate = Mathf.Approximately(input, 0f) ? friction : acceleration;
            _speed = Mathf.MoveTowards(_speed, target, rate * dt);

            _distance = track.Path.Wrap(_distance + _speed * dt);

            track.Evaluate(_distance, out var position, out var rotation);
            float blend = 1f - Mathf.Exp(-turnSharpness * dt);
            transform.SetPositionAndRotation(
                position + Vector3.up * heightOffset,
                Quaternion.Slerp(transform.rotation, rotation, blend));
        }

        private static float ReadThrottle()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return 0f;

            float input = 0f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input -= 1f;
            return input;
        }
    }
}
