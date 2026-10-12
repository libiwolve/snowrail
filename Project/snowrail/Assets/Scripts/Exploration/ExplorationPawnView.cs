using System.Collections;
using UnityEngine;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExplorationPawnView : MonoBehaviour
    {
        [SerializeField] private float _moveDuration = 0.35f;
        private ExplorationSystem _system;
        private Coroutine _moveRoutine;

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
                transform.position = position + Vector3.up * 0.65f;
        }

        private void MoveToNode(string from, string to)
        {
            if (_moveRoutine != null) StopCoroutine(_moveRoutine);
            _moveRoutine = StartCoroutine(SmoothMove(to));
        }

        private IEnumerator SmoothMove(string nodeId)
        {
            if (_system == null || !_system.TryGetNodePosition(nodeId, out var target)) yield break;
            target += Vector3.up * 0.65f;
            Vector3 start = transform.position;
            float elapsed = 0f;
            while (elapsed < _moveDuration)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(start, target, Mathf.Clamp01(elapsed / _moveDuration));
                yield return null;
            }
            transform.position = target;
            _moveRoutine = null;
        }
    }
}
