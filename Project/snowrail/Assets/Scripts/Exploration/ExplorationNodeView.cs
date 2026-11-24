using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExplorationNodeView : MonoBehaviour
    {
        [SerializeField] private string _nodeId;
        [SerializeField] private Renderer _renderer;
        [SerializeField] private Color _normalColor = new Color(0.75f, 0.82f, 0.9f);
        [SerializeField] private Color _startColor = new Color(0.35f, 0.85f, 0.55f);
        [SerializeField] private Color _goalColor = new Color(1f, 0.7f, 0.2f);
        [SerializeField] private Color _currentColor = new Color(0.2f, 0.65f, 1f);
        // Art scenes disable tinting so landmark materials keep their authored look.
        [SerializeField] private bool _useTint = true;

        private Color _baseColor;
        private Transform _hoverMarker;
        private Vector3 _markerScale;
        private Collider _clickCollider;
        private int _hoverFrame = -1;
        private bool _pressPending;
        private Vector3 _pressPosition;
        [SerializeField, Range(0f, .25f)] private float _hoverEnlargement = .12f;

        public string NodeId => _nodeId;

        public void SetTintEnabled(bool value) => _useTint = value;

        // Only the existing ground disc responds; buildings and their materials
        // keep their authored appearance and the click volume never grows.
        public void BindHoverMarker(Transform marker)
        {
            ResetHover();
            _hoverMarker = marker;
            if (marker != null) _markerScale = marker.localScale;
            _clickCollider = GetComponent<Collider>();
        }

        private void OnMouseOver() => _hoverFrame = Time.frameCount;
        private void OnMouseExit() => _hoverFrame = -1;

        private void LateUpdate()
        {
            if (_hoverMarker == null) return;
            var system = Services.Exploration as ExplorationSystem;
            bool hover = _hoverFrame == Time.frameCount && _clickCollider != null && _clickCollider.enabled &&
                system != null && system.IsExploring && !system.IsMoving && system.Graph != null &&
                system.CurrentNodeId != _nodeId && system.Graph.IsAdjacent(system.CurrentNodeId, _nodeId) &&
                (Services.Events == null || !Services.Events.InChain) && !PointerOverUI();
            var target = _markerScale * (hover ? 1f + _hoverEnlargement : 1f);
            _hoverMarker.localScale = Vector3.Lerp(_hoverMarker.localScale, target,
                1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));
        }

        private static bool PointerOverUI() => UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        private void ResetHover()
        {
            _hoverFrame = -1;
            if (_hoverMarker != null) _hoverMarker.localScale = _markerScale;
        }
        private void OnDisable() { _pressPending = false; ResetHover(); }
        private void OnApplicationFocus(bool focused) { if (!focused) { _pressPending = false; ResetHover(); } }

        public void Configure(string id, bool isStart, bool isGoal)
        {
            _nodeId = id;
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            _baseColor = isStart ? _startColor : isGoal ? _goalColor : _normalColor;
            if (_useTint) SetColor(_baseColor);
        }

        private void Start()
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            var system = Services.Exploration as ExplorationSystem;
            if (system != null)
            {
                system.NodeMoved += OnNodeMoved;
                if (_useTint && _nodeId == system.CurrentNodeId)
                    SetColor(_currentColor);
            }
        }

        private void OnDestroy()
        {
            var system = Services.Exploration as ExplorationSystem;
            if (system != null) system.NodeMoved -= OnNodeMoved;
        }

        private void OnMouseDown() => BeginPress(Input.mousePosition);
        private void OnMouseDrag() => TrackPress(Input.mousePosition);
        private void OnMouseUpAsButton() => ReleasePress(Input.mousePosition);

        private void BeginPress(Vector3 screenPosition)
        {
            // A node press may become a map drag. Never move on mouse-down.
            _pressPending = isActiveAndEnabled && !PointerOverUI();
            _pressPosition = screenPosition;
        }

        private void TrackPress(Vector3 screenPosition)
        {
            float threshold = ExpeditionMapCameraRig.DragThresholdPixels;
            if ((screenPosition - _pressPosition).sqrMagnitude >= threshold * threshold) _pressPending = false;
        }

        private void ReleasePress(Vector3 screenPosition)
        {
            TrackPress(screenPosition);
            bool click = _pressPending;
            _pressPending = false;
            var collider = GetComponent<Collider>();
            if (!click || !isActiveAndEnabled || collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy || PointerOverUI()) return;
            // ★ 原来这里是一句静默的 if：Services.Exploration 为空时什么都不做、什么都不打，
            //   表现就是"点节点毫无反应、Console 干干净净"，极难排查。改成会说话。
            var system = Services.Exploration;
            if (system == null)
            {
                Debug.LogWarning($"[Exploration] 点击打到了节点 '{_nodeId}'，但 Services.Exploration 为空（探险系统没注册），移动不会执行。", this);
                return;
            }

            Debug.Log($"[Exploration] 点击命中节点 '{_nodeId}'，请求移动。", this);
            system.MoveToNode(_nodeId);
        }

        private void OnNodeMoved(string from, string to)
        {
            if (!_useTint) return;
            if (_nodeId == to) SetColor(_currentColor);
            else if (_nodeId == from) SetColor(_baseColor);
        }

        private void SetColor(Color color)
        {
            if (_renderer == null) return;
            var mat = _renderer.material;
            if (mat == null) return;
            mat.color = color;
            // Keep the emission in sync so state changes (start/goal/current)
            // stay visible as a glow instead of only a flat tint.
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.35f);
            }
        }
    }
}
