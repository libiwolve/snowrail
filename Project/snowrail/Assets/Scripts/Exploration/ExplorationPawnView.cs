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
        public bool IsMovingFor(ExplorationSystem system) =>
            isActiveAndEnabled && _system == system && _moveRoutine != null;

        /// <summary>
        /// World anchor for map-side result feedback. UI converts this using the
        /// exploration camera, then applies its upper-right screen-space offset.
        /// Reading this does not settle an event or grant any rewards.
        /// </summary>
        public Vector3 FeedbackAnchorWorldPosition => transform.position + Vector3.up * 0.8f;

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
            _moveRoutine = StartCoroutine(SmoothMove(from, to));
        }

        private IEnumerator SmoothMove(string from, string nodeId)
        {
            if (_system == null || !_system.TryGetNodePosition(nodeId, out var target)) yield break;
            var street = ExpeditionContextSlot.Station?.Streets?.WorldPath(from, nodeId);
            if (street != null)
            {
                for (int i = 1; i < street.Length; i++)
                {
                    Vector3 a = street[i - 1] + _groundOffset, b = street[i] + _groundOffset;
                    float time = 0, duration = Mathf.Max(.12f, _moveDuration);
                    while (time < duration)
                    {
                        time += Time.deltaTime;
                        float t = Mathf.Clamp01(time / duration);
                        var p = Vector3.Lerp(a, b, t);
                        p.y += Mathf.Sin(t * Mathf.PI) * Mathf.Min(_hopHeight, .18f);
                        transform.position = p;
                        yield return null;
                    }
                }
                transform.position = target + _groundOffset;
                _moveRoutine = null;
                _system.NotifyPawnArrived(nodeId);
                yield break;
            }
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
