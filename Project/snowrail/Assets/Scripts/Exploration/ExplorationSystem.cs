using System;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    /// <summary>P0 walk-only exploration service. It validates graph moves and records progress.</summary>
    [DefaultExecutionOrder(-8500)]
    [DisallowMultipleComponent]
    public sealed class ExplorationSystem : MonoBehaviour, IExplorationSystem
    {
        [SerializeField] private ExplorationGraph _graph;
        [SerializeField, Min(0)] private int _moveTimeCostMinutes = 10;
        [SerializeField] private bool _registerWithGameManager = true;

        private GameManager _manager;
        private string _currentNodeId;
        private bool _isExploring;

        public string SystemName => "Exploration";
        public bool IsExploring => _isExploring;
        public string CurrentNodeId => _currentNodeId;
        public int MoveTimeCostMinutes => _moveTimeCostMinutes;
        public int TotalMoveTimeSpentMinutes { get; private set; }
        public ExplorationGraph Graph => _graph;
        public event Action<string, string> NodeMoved;
        public event Action<string> ExpeditionEntered;
        public event Action ExpeditionExited;

        private void Awake()
        {
            if (_graph == null) _graph = GetComponent<ExplorationGraph>();
            TryRegister();
        }

        private void Start() => TryRegister();

        private void OnDestroy()
        {
            if (_manager != null) _manager.UnregisterSystem(this);
            if (ReferenceEquals(Services.Exploration, this)) Services.Unregister<IExplorationSystem>();
        }

        private void TryRegister()
        {
            if (!_registerWithGameManager) return;
            var manager = GameManager.Instance;
            if (manager != null && !ReferenceEquals(Services.Exploration, this)) manager.RegisterSystem(this);
        }

        public void OnRegister(GameManager manager)
        {
            if (manager == null) return;
            _manager = manager;
            EnsureGraph();
            Services.Register<IExplorationSystem>(this);
        }

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // Board presentation is scene-owned. The logical session remains until ExitExpedition.
        }

        public bool EnterExpedition(HexCoord from)
        {
            EnsureGraph();
            if (_graph == null || string.IsNullOrEmpty(_graph.StartNodeId))
            {
                Debug.LogWarning("[Exploration] Cannot enter: graph has no start node.", this);
                return false;
            }

            _isExploring = true;
            _currentNodeId = _graph.StartNodeId;
            TotalMoveTimeSpentMinutes = 0;
            if (GameManager.Instance != null) GameManager.Instance.SetAuto(false, "进入探险");
            var state = _manager != null ? _manager.State : GameManager.Instance != null ? GameManager.Instance.State : null;
            if (state != null)
            {
                if (state.Progress != null && !state.Progress.VisitedNodes.Contains(_currentNodeId))
                    state.Progress.VisitedNodes.Add(_currentNodeId);
                if (GameManager.Instance != null)
                    GameManager.Instance.SetScene(GameSceneId.Exploration);
            }
            ExpeditionEntered?.Invoke(_currentNodeId);
            Debug.Log($"[Exploration] Entered P0 expedition at {_currentNodeId}.", this);
            return true;
        }

        public void MoveToNode(string nodeId)
        {
            if (!_isExploring) { Debug.Log("[Exploration] Move ignored: not exploring.", this); return; }
            // ★ 原来这两处是静默 return（不打任何日志），"点了没反应"时无法判断卡在哪一环。改成会说话。
            if (string.IsNullOrEmpty(nodeId) || _graph == null || !_graph.TryGetNode(nodeId, out _))
            {
                Debug.LogWarning($"[Exploration] Move ignored: 节点 id '{nodeId}' 为空或不在图里（_graph 是否为空：{_graph == null}）。", this);
                return;
            }
            if (Services.Events != null && Services.Events.InChain)
            {
                Debug.Log("[Exploration] Move ignored while an event chain is active.", this);
                return;
            }
            if (nodeId == _currentNodeId)
            {
                Debug.Log($"[Exploration] Move ignored: 已经站在 '{nodeId}' 上，点的就是当前节点。", this);
                return;
            }
            if (!_graph.IsAdjacent(_currentNodeId, nodeId))
            {
                Debug.Log($"[Exploration] Move rejected: {nodeId} is not adjacent to {_currentNodeId}.", this);
                return;
            }

            string previous = _currentNodeId;
            _currentNodeId = nodeId;
            TotalMoveTimeSpentMinutes += _moveTimeCostMinutes;
            var state = _manager != null ? _manager.State : GameManager.Instance != null ? GameManager.Instance.State : null;
            if (state != null)
            {
                if (state.Progress != null && !state.Progress.VisitedNodes.Contains(nodeId))
                    state.Progress.VisitedNodes.Add(nodeId);
            }
            Debug.Log($"[Exploration] Move {previous} -> {nodeId}, fixed time cost = {_moveTimeCostMinutes} game minutes, total = {TotalMoveTimeSpentMinutes}.", this);
            NodeMoved?.Invoke(previous, nodeId);

            if (Services.Events != null)
                Services.Events.StartChain(nodeId);
            else
                Debug.Log($"[Exploration] Arrived at {nodeId}; event bridge is not registered (TODO).", this);
        }

        public void ExitExpedition()
        {
            if (!_isExploring) return;
            _isExploring = false;
            if (GameManager.Instance != null) GameManager.Instance.SetAuto(true, "离开探险");
            ExpeditionExited?.Invoke();
            Debug.Log("[Exploration] Expedition exited.", this);
        }

        public bool TryGetNodePosition(string nodeId, out Vector3 position)
        {
            position = Vector3.zero;
            if (_graph == null || !_graph.TryGetNode(nodeId, out var node)) return false;
            position = node.Position;
            return true;
        }

        public void SetGraph(ExplorationGraph graph)
        {
            _graph = graph;
            EnsureGraph();
        }

        private void EnsureGraph()
        {
            if (_graph == null) return;
            if (_graph.Nodes.Count == 0) _graph.BuildDefaultGraph();
            else _graph.RebuildLookup();
        }
    }
}
