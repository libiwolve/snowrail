// =============================================================================
//  EventTableView.cs —— 小牌桌（**只做编排与交互**）
//  归属：UI（表现层）。挂在窗口的 [Table] 上（窗口的 [Viewport] 负责裁剪）。
//
//  ★ 2026-10-21 架构复盘后的职责切分（原来是一个 947 行的上帝类）：
//      EventTableLayout    只算坐标（纯 C#，可单测）
//      EventTableRenderer  只把坐标画成 GameObject
//      EventCardVisual     卡面绘制工厂（唯一一套）
//      本类                订阅 Changed、拿快照、暂存手牌、提交回应、领奖、结束
//
//  ★ 它**只读**事件状态：从 IEventRegistry.GetView 拿快照，不改规则；
//    唯一的写操作是 Respond / ClaimReward / Finish —— 也就是玩家的三个动作。
//
//  ★ 和手牌的关系（2026-10-21 起）：**不再 push 状态**，而是往
//    HandCardHud.CardFilter 登记一个过滤器，手牌自己去问"这张该不该画"。
//    本组件失活 / 被销毁就自动失效，不需要任何配对清理。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardHud / HandCardView（投放过来的那张手牌）
using Snowrail.Core;       // CardData / CardInstance
using Snowrail.Events;     // IEventRegistry / EventGraphView / EventStatus
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableView : MonoBehaviour, IEventTableHost
    {
        // ---------------------------------------------------------------------
        //  布局
        // ---------------------------------------------------------------------
        [Header("布局（像素）")]
        public float LeftMargin = 40f;
        public Vector2 CardSize = new Vector2(210f, 123f);
        public Vector2 SmallSize = new Vector2(150f, 88f);
        public Vector2 SlotSize = new Vector2(196f, 112f);

        [Tooltip("卡牌之间的横向间距。")]
        public float Gap = 56f;

        [Tooltip("多槽位 / 多出边纵向并排时的行距。")]
        public float RowGap = 18f;

        [Tooltip("玩家出的牌与事件牌之间的贴边间距（只在“中途打开窗口”的老步骤兜底里用）。")]
        public float LaneGap = 10f;

        // ---------------------------------------------------------------------
        //  配色
        // ---------------------------------------------------------------------
        [Header("配色")]
        public Color CardColor = new Color(1f, 1f, 1f, 0.97f);
        public Color CardColorPast = new Color(1f, 1f, 1f, 0.78f);
        public Color PlayedColor = new Color(0.86f, 0.93f, 1f, 0.95f);
        public Color SlotColor = new Color(0.86f, 0.93f, 1f, 0.36f);
        public Color SlotHoverColor = new Color(0.72f, 0.86f, 1f, 0.85f);
        public Color EdgeLit = new Color(0.96f, 0.96f, 0.96f, 1f);
        public Color EdgeDim = new Color(1f, 1f, 1f, 0.26f);
        public Color GhostColor = new Color(1f, 1f, 1f, 0.34f);
        public Color InkColor = new Color(0.10f, 0.12f, 0.16f, 1f);
        public Color LabelColor = new Color(0.90f, 0.92f, 0.96f, 1f);
        public Color RewardColor = new Color(1f, 0.93f, 0.70f, 0.97f);
        public Color EndColor = new Color(0.30f, 0.46f, 0.34f, 0.95f);

        [Header("调试")]
        public bool Log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private EventTableWindowView _window;
        private IEventRegistry _registry;
        private string _instanceId;

        private readonly EventTableLayout _layout = new EventTableLayout();
        private EventTableRenderer _renderer;

        /// <summary>最后一次成功取到的快照（事件结束后要靠它把内容重刷一遍"不可点"）。</summary>
        private EventGraphView _lastView;
        private IEventSnapshot _lastSnap;
        private EventStatus _lastStatus = EventStatus.Published;

        /// <summary>
        /// 槽位下标 → 玩家拖进来暂存的牌（**只在 UI 这边**，没提交前引擎不知道）。
        /// ★ 引擎最终按 TryAssignSlots 自己分配槽位，这里只是"视觉暂存位"。
        /// </summary>
        private readonly Dictionary<int, CardInstance> _staged = new Dictionary<int, CardInstance>();

        /// <summary>
        /// 这条事件已经结束了（拿不到快照）。★ 结束后**不清空牌桌**，但所有操作都要失效。
        /// </summary>
        private bool _finished;

        /// <summary>当前画的是哪条事件。</summary>
        public string ShownInstanceId => _instanceId;

        /// <summary>当前绑定的事件系统。</summary>
        public IEventRegistry Registry => _registry;

        /// <summary>当前画出来的节点数（验收时看它 &gt; 0）。</summary>
        public int SpawnedCount => _renderer != null ? _renderer.SpawnedCount : 0;

        /// <summary>能不能对这条事件做操作（一个入口，别在 5 个 handler 里各写一遍）。</summary>
        private bool CanOperate =>
            !_finished && _registry != null && !string.IsNullOrEmpty(_instanceId);

        // ---------------------------------------------------------------------
        //  生命周期 / 绑定
        // ---------------------------------------------------------------------
        public void Configure(EventTableWindowView window)
        {
            _window = window != null ? window : GetComponentInParent<EventTableWindowView>();
            if (_window != null)
            {
                _window.Confirmed -= OnConfirm;     // 幂等：重复 Configure 不会重复订阅
                _window.Confirmed += OnConfirm;
            }

            EnsureRenderer();
            EnsurePanZoom();
        }

        private void EnsureRenderer()
        {
            if (_renderer == null) _renderer = new EventTableRenderer(transform, this);
        }

        /// <summary>把平移/缩放组件挂到 [Viewport]（父节点）上，自己（[Table]）是被变换的那个。</summary>
        private void EnsurePanZoom()
        {
            var viewport = transform.parent as RectTransform;
            if (viewport == null) return;

            var pan = viewport.GetComponent<TablePanZoom>();
            if (pan == null) pan = viewport.gameObject.AddComponent<TablePanZoom>();
            pan.Configure((RectTransform)transform);
        }

        public void Bind(IEventRegistry registry, string instanceId)
        {
            if (_registry != null) _registry.Changed -= OnRegistryChanged;

            // 换成另一条事件 ⇒ 坐标缓存与已画内容整个作废
            if (_instanceId != instanceId)
            {
                _layout.Reset(LeftMargin);
                _staged.Clear();
                _lastView = null;
                _lastSnap = null;
                _finished = false;
                if (_renderer != null) _renderer.ClearAll();
            }

            _registry = registry;
            _instanceId = instanceId;

            if (_registry != null) _registry.Changed += OnRegistryChanged;

            SyncHandFilter(true);
            Refresh();
        }

        private void OnEnable() => SyncHandFilter(true);

        private void OnDisable()
        {
            if (_registry != null) _registry.Changed -= OnRegistryChanged;
            _registry = null;

            // 窗口关着的时候看不见牌桌 ⇒ 摆在桌上的牌该回手牌区
            SyncHandFilter(false);
        }

        private void OnDestroy()
        {
            if (_window != null) _window.Confirmed -= OnConfirm;

            SyncHandFilter(false);
            if (_renderer != null) _renderer.ClearAll();
        }

        // ---------------------------------------------------------------------
        //  手牌过滤（反转依赖：手牌问我们，而不是我们改手牌）
        // ---------------------------------------------------------------------

        /// <summary>登记 / 注销"哪些牌现在摆在牌桌上"。</summary>
        private void SyncHandFilter(bool register)
        {
            HandCardHud hud = HandCardHud.Instance;
            if (hud == null) return;

            hud.CardFilter -= IsCardOnTable;        // 幂等
            if (register) hud.CardFilter += IsCardOnTable;

            hud.Refresh();                          // 一次性重排（不是每张牌刷一次）
        }

        /// <summary>这张牌是不是正摆在牌桌的某个槽位里（⇒ 手牌区不要画它）。</summary>
        private bool IsCardOnTable(CardInstance card)
        {
            if (card == null) return false;

            foreach (var pair in _staged)
            {
                if (ReferenceEquals(pair.Value, card)) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------------
        //  重画
        // ---------------------------------------------------------------------
        private void OnRegistryChanged()
        {
            // 引擎已经把这一步锁了 ⇒ 暂存作废（否则会拿旧牌去提下一步）
            EventGraphView view = _registry != null && !string.IsNullOrEmpty(_instanceId)
                ? _registry.GetView(_instanceId) : null;
            if (view == null || view.ResponseLocked)
            {
                bool dropped = _staged.Count > 0;
                _staged.Clear();
                if (dropped) HandCardHud.Instance?.Refresh();
            }

            Refresh();
        }

        /// <summary>重画一次（Changed 回调走这里）。</summary>
        public void Refresh()
        {
            if (_registry == null || string.IsNullOrEmpty(_instanceId))
            {
                _finished = false;
                _lastView = null;
                _lastSnap = null;
                if (_renderer != null) _renderer.ClearAll();
                SetStatus(_registry == null ? "事件系统未初始化。" : "没有选中事件。");
                return;
            }

            EventGraphView view = _registry.GetView(_instanceId);
            if (view == null)
            {
                // ★ 事件结束了**不清空牌桌**：玩家可能还想接着读这条链。
                //   用最后一次的快照重刷一遍（坐标缓存不动 ⇒ 内容原地保留），
                //   但 IsFinished 变了 ⇒ 奖励牌 / 结束按钮 / 槽位投放全部失效。
                _finished = true;
                if (_lastView != null) Render(_lastView, _lastSnap, _lastStatus);
                SetStatus("事件已结束 · 可以继续翻看这条链");
                SetConfirm("已结束", false);
                return;
            }

            _finished = false;

            IEventSnapshot snap = PickSnapshot();
            EventStatus status = snap != null ? snap.Status : EventStatus.Published;

            _lastView = view;
            _lastSnap = snap;
            _lastStatus = status;

            Render(view, snap, status);

            SetStatus(BuildStatus(view, status));
            UpdateConfirm(view, status);
        }

        /// <summary>取快照 → 铺坐标 → 交给渲染层。坐标是"只增不改"的，所以重复调用不会挪东西。</summary>
        private void Render(EventGraphView view, IEventSnapshot snap, EventStatus status)
        {
            EnsureRenderer();

            IReadOnlyList<EventStep> history = view.History != null ? view.History : System.Array.Empty<EventStep>();
            IReadOnlyList<EventSlotView> slots = view.Slots != null ? view.Slots : System.Array.Empty<EventSlotView>();
            IReadOnlyList<EventEdgeView> edges = view.Edges != null ? view.Edges : System.Array.Empty<EventEdgeView>();

            _layout.Ensure(history, slots, BuildMetrics());

            // ★ 系统发事件、还在等回应时**不剧透后续路径**：引擎语义上 ResponseLocked 之后箭头才亮
            _renderer.Render(history, slots, edges, status,
                             view.ResponseLocked, view.IsChainEnd, snap, _layout);
        }

        // ---------------------------------------------------------------------
        //  暂存 / 提交
        // ---------------------------------------------------------------------

        /// <summary>把手牌放进某个槽位（只暂存，不提交）。★ 放上去的牌同时从手牌区消失。</summary>
        public void StageCard(int slotIndex, CardInstance card)
        {
            if (!CanOperate || card == null) return;

            _staged[slotIndex] = card;
            HandCardHud.Instance?.Refresh();      // 手牌区重排：这张被过滤掉
            Refresh();
        }

        /// <summary>取回某个槽位暂存的牌（同时让它回手牌区）。</summary>
        public void ClearStaged(int slotIndex)
        {
            if (!CanOperate) return;
            if (!_staged.Remove(slotIndex)) return;

            HandCardHud.Instance?.Refresh();
            Refresh();
        }

        /// <summary>底部按钮：把暂存的牌一次性交给引擎。空列表 = 「继续」（空回应前进）。</summary>
        private void OnConfirm()
        {
            if (!CanOperate) return;

            var cards = new List<CardInstance>(_staged.Count);
            foreach (var pair in _staged)
            {
                if (pair.Value != null) cards.Add(pair.Value);
            }

            if (_registry.Respond(_instanceId, cards))
            {
                _staged.Clear();
                HandCardHud.Instance?.Refresh();
                if (Log) Debug.Log($"[Events][UI] 已提交回应（{cards.Count} 张）。");
            }
            else
            {
                // 被拒时状态不变 ⇒ 暂存**不清**，让玩家改了再交
                SetStatus("回应被拒绝（原因看 Console），暂存保留。");
            }

            Refresh();
        }

        /// <summary>领取奖励。ClaimReward 成功后自己会 Resolve，**不用再调 Finish**。</summary>
        private void OnClaimReward(string cardDataId)
        {
            if (!CanOperate || string.IsNullOrEmpty(cardDataId)) return;

            if (_registry.ClaimReward(_instanceId, cardDataId))
            {
                _staged.Clear();
                HandCardHud.Instance?.Refresh();
                if (Log) Debug.Log($"[Events][UI] 已领取奖励 {cardDataId}。");
            }
            else
            {
                SetStatus("领取被拒绝（原因看 Console）。");
            }

            Refresh();
        }

        /// <summary>「结束」按钮：结算这条事件，然后关掉小牌桌窗口。</summary>
        private void OnEndClicked()
        {
            if (!CanOperate) return;

            if (_registry.Finish(_instanceId))
            {
                if (Log) Debug.Log($"[Events][UI] 已结束事件 {_instanceId}。");
            }
            else
            {
                SetStatus("结束被拒绝（原因看 Console）。");
            }

            _staged.Clear();
            HandCardHud.Instance?.Refresh();
            if (_window != null) _window.Close();
            Refresh();
        }

        // ---------------------------------------------------------------------
        //  IEventTableHost（渲染层问我们要的东西）
        // ---------------------------------------------------------------------
        EventTableMetrics IEventTableHost.Metrics => BuildMetrics();

        EventTableStyle IEventTableHost.Style => BuildStyle();

        private EventTableMetrics BuildMetrics() => new EventTableMetrics
        {
            LeftMargin = LeftMargin,
            CardSize = CardSize,
            SmallSize = SmallSize,
            SlotSize = SlotSize,
            Gap = Gap,
            RowGap = RowGap,
            LaneGap = LaneGap
        };

        private EventTableStyle BuildStyle() => new EventTableStyle
        {
            CardColor = CardColor,
            CardColorPast = CardColorPast,
            PlayedColor = PlayedColor,
            SlotColor = SlotColor,
            SlotHoverColor = SlotHoverColor,
            EdgeLit = EdgeLit,
            EdgeDim = EdgeDim,
            GhostColor = GhostColor,
            InkColor = InkColor,
            LabelColor = LabelColor,
            RewardColor = RewardColor,
            EndColor = EndColor
        };

        bool IEventTableHost.IsFinished => _finished;

        /// <summary>图纸 id → 图纸。★ 走 IEventRegistry 的契约，不再摸 EventSystem.Deck 静态全局。</summary>
        CardData IEventTableHost.ResolveCard(string cardDataId)
        {
            if (_registry == null) return null;
            return _registry.LookupCard(cardDataId);
        }

        bool IEventTableHost.TryGetStaged(int slotIndex, out CardInstance card)
        {
            if (_staged.TryGetValue(slotIndex, out card) && card != null) return true;
            card = null;
            return false;
        }

        void IEventTableHost.OnSlotClicked(int slotIndex) => ClearStaged(slotIndex);

        void IEventTableHost.OnSlotDrop(int slotIndex, HandCardView view)
        {
            if (view == null) return;
            StageCard(slotIndex, view.Card);
        }

        void IEventTableHost.OnClaimReward(string cardDataId) => OnClaimReward(cardDataId);

        void IEventTableHost.OnEndClicked() => OnEndClicked();

        // ---------------------------------------------------------------------
        //  状态文案 / 按钮
        // ---------------------------------------------------------------------
        private void SetStatus(string text)
        {
            if (_window != null) _window.SetStatus(text);
        }

        private void SetConfirm(string label, bool interactable)
        {
            if (_window == null) return;
            _window.SetConfirmLabel(label);
            _window.SetConfirmInteractable(interactable);
        }

        /// <summary>按钮可用性 / 文案：必要时（0 个必需槽位）显示「继续」。</summary>
        private void UpdateConfirm(EventGraphView view, EventStatus status)
        {
            if (_window == null) return;

            // 奖励阶段：底部按钮不参与（去点牌）
            if (status == EventStatus.RewardsOffered)
            {
                SetConfirm("领取奖励", false);
                return;
            }

            int need = 0, have = 0;
            if (view.Slots != null)
            {
                for (int i = 0; i < view.Slots.Count; i++)
                {
                    EventSlotView slot = view.Slots[i];
                    if (slot.Optional) continue;
                    need++;
                    if (_staged.ContainsKey(slot.Index)) have++;
                }
            }

            if (need == 0) SetConfirm("继续", !view.ResponseLocked);
            else SetConfirm("确认出牌", have >= need && !view.ResponseLocked);
        }

        private string BuildStatus(EventGraphView view, EventStatus status)
        {
            if (status == EventStatus.RewardsOffered) return $"{view.NodeLabel} · 点一张奖励领取";
            if (status == EventStatus.Resolved) return $"{view.NodeLabel} · 已结算";
            if (view.ResponseLocked) return $"{view.NodeLabel} · 回应已锁定";

            int need = 0;
            if (view.Slots != null)
            {
                for (int i = 0; i < view.Slots.Count; i++) if (!view.Slots[i].Optional) need++;
            }
            return need == 0 ? $"{view.NodeLabel} · 点「继续」往下走" : $"{view.NodeLabel} · 还需要放 {need} 张牌";
        }

        /// <summary>按 InstanceId 找回当前事件的快照（ActiveEvents 每次访问都重建，当场用完）。</summary>
        private IEventSnapshot PickSnapshot()
        {
            if (_registry == null || string.IsNullOrEmpty(_instanceId)) return null;

            IReadOnlyList<IEventSnapshot> all = _registry.ActiveEvents;
            if (all == null) return null;

            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].InstanceId == _instanceId) return all[i];
            }
            return null;
        }
    }
}
