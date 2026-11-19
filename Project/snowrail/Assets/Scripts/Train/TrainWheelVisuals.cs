using UnityEngine;

namespace Snowrail.TrainVisuals
{
    /// <summary>Rolls visual wheel pivots from actual travel, including reversed cars.</summary>
    public sealed class TrainWheelVisuals : MonoBehaviour
    {
        [SerializeField] private Transform[] _wheels = new Transform[0];
        [SerializeField, Min(0.01f)] private float _rollingRadius = 0.455f;
        private Vector3 _previousPosition;
        private Vector3 _previousForward;
        private float _angle;

        public float TravelMeters { get; private set; }
        public float AngleDegrees => _angle;
        public int WheelCount => _wheels.Length;

        public void Configure(Transform[] wheels, float radius)
        {
            _wheels = wheels;
            _rollingRadius = Mathf.Max(0.01f, radius);
        }

        private void OnEnable()
        {
            _previousPosition = transform.position;
            _previousForward = transform.forward;
        }

        private void LateUpdate()
        {
            Vector3 movement = transform.position - _previousPosition;
            Vector3 forward = (_previousForward + transform.forward).normalized;
            _previousPosition = transform.position;
            _previousForward = transform.forward;
            // A scene load or teleport should not produce a spurious wheel revolution.
            if (movement.sqrMagnitude > 25f || movement.sqrMagnitude < 0.00000001f) return;
            float distance = Vector3.Dot(movement, forward);
            TravelMeters += distance;
            _angle = Mathf.Repeat(_angle + distance / _rollingRadius * Mathf.Rad2Deg, 360f);
            var rotation = Quaternion.AngleAxis(_angle, Vector3.right);
            foreach (var wheel in _wheels)
                if (wheel != null) wheel.localRotation = rotation;
        }
    }
}
