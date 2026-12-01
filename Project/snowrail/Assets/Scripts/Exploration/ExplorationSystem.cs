using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Events;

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
        [Tooltip("没有棋子回调时的兜底发布时间（秒）；正常由 ExplorationPawnView 到达节点后回调。")]
        [SerializeField, Min(0f)] private float _arrivalFallbackSeconds = 1f;

        private GameManager _manager;
        private string _currentNodeId;
        private bool _isExploring;
        private bool _isMoving;
        private string _pendingArrivalNodeId;
        private string _previousNodeId;
        private readonly HashSet<string> _eventAssignedNodeIds = new HashSet<string>();
        private readonly HashSet<string> _publishedThisExpedition = new HashSet<string>();
        public bool HasPublishedVisit(string nodeId) => _publishedThisExpedition.Contains(nodeId);
        ExpeditionStationProfile StationProfile => ExpeditionContextSlot.Station?.Profile;
        public bool BoardingVisitsComplete => StationProfile == null ||
            StationProfile.requiredVisitsBeforeBoarding.All(HasPublishedVisit);
        public bool AtBoardingPoint => _isExploring && !_isMoving && _graph != null &&
            _currentNodeId == _graph.BoardingNodeId;
        // Card availability ignores the open table; actual departure still uses CanBoardNow.
        public bool BoardingLocationReady => AtBoardingPoint && BoardingVisitsComplete && !RepairOpeningSession.Active;
        public string BoardingBlockReason
        {
            get
            {
                if (RepairOpeningSession.Active) return "先完成修车棚里的事情。";
                if (!BoardingVisitsComplete)
                {
                    var missing = StationProfile.requiredVisitsBeforeBoarding.Where(id => !HasPublishedVisit(id))
                        .Select(id => StationProfile.nodes.First(n => n.id == id).label);
                    return "点击路灯旁的地点，先去" + string.Join("和", missing) + "看看；再回修车棚打出「登车」。";
                }
                if (!AtBoardingPoint) return "回到登车点后再登车。";
                return "请先结束调查、收起牌桌和结算，再登车。";
            }
        }

        public string SystemName => "Exploration";
        public bool IsExploring => _isExploring;

        [Tooltip("只有回到初始节点（StartNodeId）才能上车离开探险；关掉则允许任意节点离开。")]
        [SerializeField] private bool _requireStartNodeToBoard = true;

        /// <summary>当前是否允许上车离开探险（UI 可以据此置灰按钮）。</summary>
        public bool CanBoardNow =>
            _isExploring && !_isMoving && _graph != null && BoardingVisitsComplete && !RepairOpeningSession.Active &&
            (!_requireStartNodeToBoard || (!string.IsNullOrEmpty(_graph.BoardingNodeId) && _currentNodeId == _graph.BoardingNodeId)) &&
            (Services.Events == null || !Services.Events.InChain) &&
            (BoardWalk == null || !BoardWalk.InputBlocked);
        public bool IsMoving => _isMoving;
        public string CurrentNodeId => _currentNodeId;
        public int MoveTimeCostMinutes => BoardWalk != null ? BoardWalk.MinutesPerCell : _moveTimeCostMinutes;
        public int TotalMoveTimeSpentMinutes { get; private set; }
        public ExplorationGraph Graph => _graph;
        public event Action<string, string> NodeMoved;
        public event Action<Vector3, int> CellStepSettled;
        public ExpeditionBoardWalk BoardWalk { get; private set; }
        public void BindBoardWalk(ExpeditionBoardWalk board) => BoardWalk = board;

        internal bool BeginCellStep()
        {
            if (!_isExploring || _isMoving || (Services.Events != null && Services.Events.InChain)) return false;
            if (!CanSettleWalk()) return false;
            _isMoving = true;
            return true;
        }

        internal void CancelCellStep()
        {
            if (BoardWalk != null && string.IsNullOrEmpty(_pendingArrivalNodeId)) _isMoving = false;
        }

        internal void SettleCellStep(string nodeId, Vector3 position, int minutes)
        {
            if (!_isExploring || !_isMoving) return;
            _isMoving = false;
            string previous = _currentNodeId;
            _currentNodeId = nodeId;
            var clock = _manager != null ? _manager : GameManager.Instance;
            int settled = SettleWalk(minutes);
            TotalMoveTimeSpentMinutes += settled;
            CellStepSettled?.Invoke(position, settled);
            if (string.IsNullOrEmpty(nodeId)) return;
            NodeArrived?.Invoke(previous, nodeId);
            var progress = clock != null ? clock.State.Progress : null;
            if (progress != null && !progress.VisitedNodes.Contains(nodeId)) progress.VisitedNodes.Add(nodeId);
            PublishAssignedNodeEvent(nodeId, GetComponent<ExpeditionPCGGenerator>()?.Plan);
        }

        bool CanSettleWalk()
        {
            if (Services.Survival == null || !Services.Survival.IsReady)
            {
                Debug.LogError("[Exploration] 生存配置缺失或无效，不能开始行走；检查 Resources/SurvivalRules.asset。", this);
                return false;
            }
            return GameManager.Instance?.State.ControlledCharacter?.IsAlive == true;
        }

        int SettleWalk(int minutes)
        {
            if (minutes <= 0) return 0;
            var clock = _manager != null ? _manager : GameManager.Instance;
            if (clock == null || Services.Survival == null)
                throw new InvalidOperationException("行走到达时缺少时间或生存服务。");
            // 棋盘移动表示建筑之间的室外路程；到达室内地点不豁免刚走完的室外消耗。
            return Services.Survival.AdvanceAction(new SurvivalAction(clock.State.ControlledCharacterId,
                "探险行走", SurvivalActivity.Walk, SurvivalExposure.Outdoor), minutes);
        }
        /// <summary>棋子真正到达节点（补间结束/兜底触发）后才发；雾、时间、访客记录都跟这个走。</summary>
        public event Action<string, string> NodeArrived;
        public event Action<string> ExpeditionEntered;
        public event Action ExpeditionExited;

        private void Awake()
        {
            if (_graph == null) _graph = GetComponent<ExplorationGraph>();
            TryRegister();
        }

        private void Start() { TryRegister(); ExpeditionShedOpening.Resume(this); }

        public void PublishCurrentPlace()
        {
            if (_isExploring && !_isMoving)
                PublishAssignedNodeEvent(_currentNodeId, GetComponent<ExpeditionPCGGenerator>()?.Plan);
        }

        private void OnDestroy()
        {
            CancelInvoke(nameof(CompleteArrival));
            CancelInvoke(nameof(CheckArrivalFallback));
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

            CancelPendingArrival();
            _isExploring = true;
            _currentNodeId = _graph.StartNodeId;
            _eventAssignedNodeIds.Clear();
            _publishedThisExpedition.Clear();
            // 起点只作为落脚点，不抽取事件（自检 ExplorationBoardingCheck 的约定）。
            var startRule = StationProfile?.nodes.FirstOrDefault(n => n.id == _currentNodeId);
            if (!_graph.EventAtSpawn && !(startRule != null && (startRule.requiresBoardingVisits || startRule.repeatOnReturn)))
                _eventAssignedNodeIds.Add(_currentNodeId);
            TotalMoveTimeSpentMinutes = 0;
            // 新一次探险 = 新地图：清空"本图已摇过的事件"，同一张图内不再重复抽同一事件。
            if (Services.Events is EventSystem events) events.ResetDrawnStoryHistory("进入新探险");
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
            var generator = GetComponent<ExpeditionPCGGenerator>();
            if (generator != null && generator.Plan != null)
                PublishAssignedNodeEvent(_currentNodeId, generator.Plan);
            Debug.Log($"[Exploration] Entered P0 expedition at {_currentNodeId}.", this);
            return true;
        }

        /// <summary>生成器晚于场景入口运行时，在地图与事件分配就绪后触发起点事件。</summary>
        public void NotifyExpeditionMapGenerated(ExpeditionMapPlan plan)
        {
            if (!_isExploring || plan == null || _graph == null ||
                string.IsNullOrEmpty(_graph.StartNodeId) || _currentNodeId != _graph.StartNodeId)
                return;
            PublishAssignedNodeEvent(_currentNodeId, plan);
        }

        public void MoveToNode(string nodeId)
        {
            if (BoardWalk != null) { BoardWalk.RequestNode(nodeId); return; }
            if (!_isExploring) { Debug.Log("[Exploration] Move ignored: not exploring.", this); return; }
            if (_isMoving)
            {
                Debug.Log($"[Exploration] Move ignored: 棋子还在前往 '{_pendingArrivalNodeId}'，等到达后再点。", this);
                return;
            }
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

            if (!CanSettleWalk()) return;

            // ★ 位置/时间/访问记录都等棋子真正到达再落账（见 CompleteArrival）：
            //   否则雾会提前揭开、时间也会在跳棋动画播完前扣掉。
            string previous = _currentNodeId;
            _previousNodeId = previous;
            Debug.Log($"[Exploration] Move {previous} -> {nodeId} 开始，到达后扣 {_moveTimeCostMinutes} 分钟。", this);

            // ★ 事件不再在点击/改状态这一瞬间发布：先让棋子走完（NodeMoved 驱动
            //   ExplorationPawnView 的补间），到达后再由 NotifyPawnArrived 发布。
            _isMoving = true;
            _pendingArrivalNodeId = nodeId;
            NodeMoved?.Invoke(previous, nodeId);

            // 场景里没有棋子（或棋子被禁用）时，兜底在 fallback 秒后发布，避免永远不触发事件。
            if (_arrivalFallbackSeconds > 0f)
                Invoke(nameof(CheckArrivalFallback), _arrivalFallbackSeconds);
        }

        private void CheckArrivalFallback()
        {
            if (!_isMoving) return;
            // Multi-cell streets take longer than the old single-hop timeout.
            // A live pawn owns arrival; the fallback is only for a missing view.
            foreach (var pawn in FindObjectsOfType<ExplorationPawnView>())
                if (pawn.IsMovingFor(this))
                {
                    Invoke(nameof(CheckArrivalFallback), _arrivalFallbackSeconds);
                    return;
                }
            CompleteArrival();
        }

        /// <summary>棋子补间到达节点后调用；首次到达的非初始节点才发布事件，每个节点每次探险最多一次。</summary>
        public void NotifyPawnArrived(string nodeId)
        {
            if (!_isExploring || !_isMoving) return;
            if (!string.IsNullOrEmpty(_pendingArrivalNodeId) && nodeId != _pendingArrivalNodeId)
            {
                Debug.LogWarning($"[Exploration] 忽略到达回调 '{nodeId}'：当前待到达的是 '{_pendingArrivalNodeId}'。", this);
                return;
            }
            CompleteArrival();
        }

        private void CompleteArrival()
        {
            if (!_isMoving) return;
            CancelInvoke(nameof(CompleteArrival));
            CancelInvoke(nameof(CheckArrivalFallback));

            string nodeId = _pendingArrivalNodeId;
            _isMoving = false;
            _pendingArrivalNodeId = null;

            if (string.IsNullOrEmpty(nodeId)) return;

            // 到达才算数：当前位置、移动耗时、访问记录、雾的可见集合统一在这里更新。
            string previous = _previousNodeId;
            _currentNodeId = nodeId;
            TotalMoveTimeSpentMinutes += SettleWalk(_moveTimeCostMinutes);
            NodeArrived?.Invoke(previous, nodeId);
            var state = _manager != null ? _manager.State : GameManager.Instance != null ? GameManager.Instance.State : null;
            if (state != null && state.Progress != null && !state.Progress.VisitedNodes.Contains(nodeId))
                state.Progress.VisitedNodes.Add(nodeId);
            if (_eventAssignedNodeIds.Contains(nodeId))
            {
                Debug.Log($"[Exploration] Arrived at {nodeId}; event already assigned in this expedition, skipping.", this);
                return;
            }
            Debug.Log($"[Exploration] Arrived at {nodeId}; publishing event now.", this);

            PublishAssignedNodeEvent(nodeId, GetComponent<ExpeditionPCGGenerator>()?.Plan);
            // Only a successfully published event counts; missing content can be retried later.
        }

        private void PublishAssignedNodeEvent(string nodeId, ExpeditionMapPlan plan)
        {
            if (string.IsNullOrEmpty(nodeId) || _eventAssignedNodeIds.Contains(nodeId)) return;
            if (RepairOpeningSession.Active || (Services.Events != null && Services.Events.InChain)) return;
            var rule = StationProfile?.nodes.FirstOrDefault(n => n.id == nodeId);
            if (rule != null && rule.requiresBoardingVisits && !BoardingVisitsComplete) return;
            if (Services.Events is EventSystem eventSystem)
            {
                if (plan == null)
                {
                    Debug.Log($"[Exploration] 节点 {nodeId} 等待事件地图生成完成。", this);
                    return;
                }
                string instanceId = ExpeditionContextSlot.Station != null
                    ? ExpeditionContextSlot.Station.Publish(nodeId, eventSystem)
                    : eventSystem.StartExpeditionNodeEvent(nodeId, plan);
                if (!string.IsNullOrEmpty(instanceId))
                {
                    _publishedThisExpedition.Add(nodeId);
                    if (rule == null || !rule.repeatOnReturn) _eventAssignedNodeIds.Add(nodeId);
                }
            }
            else if (Services.Events != null)
                Debug.LogWarning($"[Exploration] 到达 {nodeId}，事件系统不支持地形约束抽取，本节点不抽事件。", this);
            else
                Debug.Log($"[Exploration] 到达 {nodeId}，但事件桥未注册（TODO）。", this);
        }

        private void CancelPendingArrival()
        {
            CancelInvoke(nameof(CompleteArrival));
            CancelInvoke(nameof(CheckArrivalFallback));
            _isMoving = false;
            _pendingArrivalNodeId = null;
        }

        public void ExitExpedition()
        {
            if (!_isExploring) return;
            if (!BoardingVisitsComplete || RepairOpeningSession.Active)
            {
                Debug.LogWarning("[Exploration] 上车被拒绝：" + BoardingBlockReason, this);
                return;
            }

            // 事件链进行中不允许离开，否则未结算的事件会留在状态里。
            if (Services.Events != null && Services.Events.InChain)
            {
                Debug.LogWarning("[Exploration] 上车被拒绝：还有事件没有结算。", this);
                return;
            }

            // A settled story can leave its table visible. Match the board's input gate.
            if (BoardWalk != null && BoardWalk.InputBlocked)
            {
                Debug.LogWarning("[Exploration] 上车被拒绝：请先关闭牌桌。", this);
                return;
            }

            // 只有初始节点才能上车：其他节点（以及走到一半时）拒绝，状态不变。
            if (_requireStartNodeToBoard)
            {
                if (_isMoving)
                {
                    Debug.LogWarning("[Exploration] 上车被拒绝：棋子还在移动，到了节点再说。", this);
                    return;
                }
                if (_graph != null && !string.IsNullOrEmpty(_graph.BoardingNodeId) &&
                    _currentNodeId != _graph.BoardingNodeId)
                {
                    Debug.LogWarning($"[Exploration] 上车被拒绝：只有登车点 '{_graph.BoardingNodeId}' 能上车，" +
                                     $"当前在 '{_currentNodeId}'。", this);
                    return;
                }
            }

            FinishExit("离开探险");
        }

        /// <summary>带返回值的上车入口：返回 true 表示这次真的离开了探险。</summary>
        public bool TryExitExpedition()
        {
            if (!_isExploring) return false;
            ExitExpedition();
            return !_isExploring;
        }

        /// <summary>系统强制结束探险（失败/切场景等），不受"初始节点才能上车"限制。</summary>
        public void ForceExitExpedition()
        {
            if (!_isExploring) return;
            FinishExit("强制离开探险");
        }

        private void FinishExit(string reason)
        {
            CancelPendingArrival();
            _isExploring = false;
            if (GameManager.Instance != null) GameManager.Instance.SetAuto(true, reason);
            // 本次下车的上下文只服务这一次探险；离开即作废，避免下次荒野下车沿用旧聚落地形。
            ExpeditionContextSlot.Clear();
            ExpeditionExited?.Invoke();
            Debug.Log($"[Exploration] Expedition exited（{reason}）。", this);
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
