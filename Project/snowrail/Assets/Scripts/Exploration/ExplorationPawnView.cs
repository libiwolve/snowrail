using System.Collections;
using UnityEngine;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExplorationPawnView : MonoBehaviour
    {
        [SerializeField] private float _moveDuration = 0.35f;
        // Where the pawn stands relative to the node position. The default keeps
        // P0 behaviour (hovering above the disc centre); art scenes offset the
        // pawn to the front rim so it stays clear of landmark geometry.
        [SerializeField] private Vector3 _groundOffset = new Vector3(0f, 0.65f, 0f);
        [Tooltip("跳棋式跳动高度（米）；0 = 直线滑行")]
        [SerializeField] private float _hopHeight = 0.45f;
        private ExplorationSystem _system;
        private Coroutine _moveRoutine;

        public Vector3 GroundOffset
        {
            get => _groundOffset;
            set => _groundOffset = value;
        }

        private void Start()
        {
            _system = Snowrail.Core.Services.Exploration as ExplorationSystem;
            if (_system == null) return;
            _system.ExpeditionEntered += SnapToNode;
            _system.NodeMoved += MoveToNode;
            SnapToNode(_system.CurrentNodeId);
        }

        private void OnDestroy()
        {
            if (_system == null) return;
            _system.ExpeditionEntered -= SnapToNode;
            _system.NodeMoved -= MoveToNode;
        }

        private void SnapToNode(string nodeId)
        {
            if (_system != null && _system.TryGetNodePosition(nodeId, out var position))
                transform.position = position + _groundOffset;
        }

        private void MoveToNode(string from, string to)
        {
            if (_moveRoutine != null) StopCoroutine(_moveRoutine);
            _moveRoutine = StartCoroutine(SmoothMove(to));
        }

        private IEnumerator SmoothMove(string nodeId)
        {
            if (_system == null || !_system.TryGetNodePosition(nodeId, out var target)) yield break;
            target += _groundOffset;
            Vector3 start = transform.position;
            float elapsed = 0f;
            while (elapsed < _moveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _moveDuration);
                Vector3 flat = Vector3.Lerp(start, target, t);
                if (_hopHeight > 0.001f) flat.y += Mathf.Sin(t * Mathf.PI) * _hopHeight;
                transform.position = flat;
                yield return null;
            }
            transform.position = target;
            _moveRoutine = null;
            if (_system != null)
                _system.NotifyPawnArrived(nodeId);
        }
    }
}