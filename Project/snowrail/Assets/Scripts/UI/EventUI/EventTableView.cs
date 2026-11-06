// =============================================================================
//  EventTableView.cs —— 小牌桌（只做编排与交互）
//  归属：UI（表现层）。挂在窗口的 [Table] 上（窗口的 [Viewport] 负责裁剪）。
//
//  职责分工：
//    · EventTableLayout    算坐标（只增不改）
//    · EventTableRenderer  把坐标画成 GameObject
//    · EventCardVisual     卡面绘制工厂
//    · 本类                订阅 Changed、暂存手牌、提交回应、领奖、结束
//
//  ★ 和手牌的关系：不 push 状态，而是往 HandCardHud.CardFilter 登记一个过滤器，
//    手牌自己去问"这张该不该画"。本组件失活就自动失效，不需要配对清理。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardHud（手牌过滤）
using Snowrail.Core;       // CardData / CardInstance
using Snowrail.Events;     // IEventRegistry / EventStatus
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableView : MonoBehaviour
    {
        [Header("布局（像素）")]
        public float LeftMargin = 40f;
        public Vector2 CardSize = new Vector2(210f, 123f);
        public Vector2 SmallSize = new Vector2(150f, 88f);
        public Vector2 SlotSize = new Vector2(196f, 112f);
        public float Gap = 56f;
        public float RowGap = 18f;

        [Tooltip("玩家出的牌与事件牌之间的贴边间距（只在“中途打开窗口”的老步骤兜底里用）。")]
        public float LaneGap = 10f;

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
        private StoryGraphView _lastView;
        private IEventSnapshot _lastSnap;
        private EventStatus _lastStatus = EventStatus.Published;

        /// <summary>槽位下标 → 玩家拖进来暂存的牌（只在 UI 这边，没提交前引擎不知道）。</summary>
        private readonly Dictionary<int, CardInstance> _staged = new Dictionary<int, CardInstance>();

        /// <summary>
        /// 结算模块已点选（但还没提交）的卡牌 id。
        /// ★ 仅是 UI 的临时高亮，引擎只在「确认」时收到最终列表（设计 §4.4.1）。
        /// </summary>
        private readonly List<string> _picked = new List<string>();

        /// <summary>这条事件已经结束了（拿不到快照）。★ 结束后**不清空牌桌**，但所有操作失效。</summary>
        private bool _finished;

        public string ShownInstanceId => _instanceId;
        public IEventRegistry Registry => _registry;
        public int SpawnedCount => _renderer != null ? _renderer.SpawnedCount : 0;

        /// <summary>能不能对这条事件做操作（一个入口，别在 5 个 handler 里各写一遍）。</summary>
        private bool CanOperate => !_finished && _registry != null && !string.IsNullOrEmpty(_instanceId);

        // ---------------------------------------------------------------------
        //  渲染层要读的
        // ---------------------------------------------------------------------
        internal bool IsFinished => _finished;

        /// <summary>图纸 id → 图纸。★ 走 IEventRegistry 的契约，不摸 EventSystem.Deck 静态全局。</summary>
        internal CardData ResolveCard(string cardDataId) =>
            _registry != null ? _registry.LookupCard(cardDataId) : null;

        internal CardInstance StagedOf(int slotIndex) =>
            _staged.TryGetValue(slotIndex, out CardInstance card) ? card : null;

        // ---------------------------------------------------------------------
        //  生命周期 / 绑定
        // ---------------------------------------------------------------------
        public void Configure(EventTableWindowView window)
        {
            _window = window != null ? window : GetComponentInParent<EventTableWindowView>();
            if (_window != null)
            {
                _window.Confirmed -= OnConfirm;     // 幂等
                _window.Confirmed += OnConfirm;
            }

            if (_renderer == null) _renderer = new EventTableRenderer(this);
            EnsurePanZoom();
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
                _picked.Clear();
                _lastView = null;
                _lastSnap = null;
                _finished = false;
                if (_renderer != null) _renderer.Clear();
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
            if (_renderer != null) _renderer.Clear();
        }

        // ---------------------------------------------------------------------
        //  手牌过滤（反转依赖：手牌问我们，而不是我们改手牌）
        // ---------------------------------------------------------------------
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
            StoryGraphView view = _registry != null && !string.IsNullOrEmpty(_instanceId)
                ? _registry.GetView(_instanceId) : null;
            if (view == null || view.ResponseLocked)
            {
                bool dropped = _staged.Count > 0;
                _staged.Clear();
                _picked.Clear();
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
                if (_renderer != null) _renderer.Clear();
                SetStatus(_registry == null ? "事件系统未初始化。" : "没有选中事件。");
                return;
            }

            StoryGraphView view = _registry.GetView(_instanceId);
            if (view == null)
            {
                // ★ 事件结束了**不清空牌桌**：玩家可能还想接着读这条链。
                //   用最后一次的快照重画一遍（坐标缓存不动 ⇒ 内容原地保留），
                //   但 IsFinished 变了 ⇒ 奖励牌 / 结束按钮 / 槽位投放全部失效。
                _finished = true;
                if (_lastView != null) Draw(_lastView, _lastSnap, _lastStatus);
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

            Draw(view, snap, status);

            SetStatus(BuildStatus(view, status));
            UpdateConfirm(view, status);
        }

        /// <summary>铺坐标 → 交给渲染层。坐标"只增不改"，所以重复调用不会挪东西。</summary>
        private void Draw(StoryGraphView view, IEventSnapshot snap, EventStatus status)
        {
            IReadOnlyList<StoryStep> history = view.History ?? System.Array.Empty<StoryStep>();
            IReadOnlyList<StorySlotView> slots = view.Slots ?? System.Array.Empty<StorySlotView>();
            IReadOnlyList<StoryExitView> edges = view.Exits ?? System.Array.Empty<StoryExitView>();
            IReadOnlyList<StoryOfferView> offers = view.Offers ?? System.Array.Empty<StoryOfferView>();

            _layout.Ensure(history, slots, this);

            // ★ 等回应时不剧透后续路径：引擎语义上 ResponseLocked 之后出口才亮
            _renderer.Render(history, slots, edges, status, view.ResponseLocked, view.IsTerminal,
                             snap, offers, _picked, _layout);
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

        /// <summary>结算栅：点牌 = 选中，再点 = 取消（设计 §4.4.1，选完还要点底部「确认」）。</summary>
        public void TogglePick(string cardId)
        {
            if (!CanOperate || string.IsNullOrEmpty(cardId)) return;

            StoryGraphView view = _registry != null ? _registry.GetView(_instanceId) : null;
            if (view == null || view.Kind != ModuleKind.Settlement || view.ResponseLocked) return;

            if (_picked.Remove(cardId)) { Refresh(); return; }

            if (!CanPickMore(view, cardId))
            {
                SetStatus("这一栏已经选满了，先取消一张再选。");
                return;
            }

            _picked.Add(cardId);
            Refresh();
        }

        /// <summary>这张牌所在的栅还没选满吗（超过 MaxPick 就不让再选，不自动替换）。</summary>
        private bool CanPickMore(StoryGraphView view, string cardId)
        {
            IReadOnlyList<StoryOfferView> offers = view != null ? view.Offers : null;
            if (offers == null) return false;

            for (int o = 0; o < offers.Count; o++)
            {
                StoryOfferView offer = offers[o];
                string[] ids = offer.CardIds;
                if (ids == null) continue;

                bool inThisOffer = false;
                for (int c = 0; c < ids.Length; c++)
                {
                    if (ids[c] == cardId) { inThisOffer = true; break; }
                }
                if (!inThisOffer) continue;

                int pickedHere = 0;
                for (int p = 0; p < _picked.Count; p++)
                {
                    for (int c = 0; c < ids.Length; c++)
                    {
                        if (ids[c] == _picked[p]) { pickedHere++; break; }
                    }
                }
                return pickedHere < offer.MaxPick;
            }
            return false;
        }

        /// <summary>底部按钮：结算模块走 <see cref="ConfirmSettle"/>，其它模块把暂存的牌交给引擎。</summary>
        private void OnConfirm()
        {
            if (!CanOperate) return;

            StoryGraphView view = _registry != null ? _registry.GetView(_instanceId) : null;
            if (view != null && view.Kind == ModuleKind.Settlement && !view.ResponseLocked)
            {
                ConfirmSettle();
                return;
            }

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

        /// <summary>底部「确认」在结算模块里的提交：把已选的 id 列表交给引擎。</summary>
        private void ConfirmSettle()
        {
            if (!_registry.Settle(_instanceId, _picked, out string reason))
            {
                SetStatus("结算被拒绡：" + reason + "　—— 状态没变，可以重选。");
                return;
            }

            if (Log) Debug.Log($"[Events][UI] 结算提交（{_picked.Count} 张）。");
            _picked.Clear();
            HandCardHud.Instance?.Refresh();
            Refresh();
        }

        /// <summary>兼容旧入口：领单栏的一张（= Settle 的单张转发）。</summary>
        internal void ClaimReward(string cardDataId)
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
        internal void FinishEvent()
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
        private void UpdateConfirm(StoryGraphView view, EventStatus status)
        {
            if (_window == null) return;

            // 结算模块：文案按设计 §4.4.1 的表来
            if (view.Kind == ModuleKind.Settlement)
            {
                if (view.ResponseLocked)
                {
                    SetConfirm("继续", true);
                    return;
                }

                int needPick = 0, maxPick = 0;
                if (view.Offers != null)
                {
                    for (int i = 0; i < view.Offers.Count; i++)
                    {
                        needPick += view.Offers[i].MinPick;
                        maxPick += view.Offers[i].MaxPick;
                    }
                }

                int havePick = _picked.Count;
                if (needPick == 0 && havePick == 0) SetConfirm("不要，继续", true);
                else if (havePick < needPick) SetConfirm($"确认（{havePick}/{needPick}）", false);
                else SetConfirm($"确认（{havePick}/{Mathf.Max(needPick, havePick)}）", havePick <= maxPick);
                return;
            }

            int need = 0, have = 0;
            if (view.Slots != null)
            {
                for (int i = 0; i < view.Slots.Count; i++)
                {
                    StorySlotView slot = view.Slots[i];
                    if (slot.Optional) continue;
                    need++;
                    if (_staged.ContainsKey(slot.Index)) have++;
                }
            }

            if (need == 0) SetConfirm("继续", !view.ResponseLocked);
            else SetConfirm("确认出牌", have >= need && !view.ResponseLocked);
        }

        private string BuildStatus(StoryGraphView view, EventStatus status)
        {
            if (status == EventStatus.Resolved) return $"{view.ModuleLabel} · 已结算";
            if (view.ResponseLocked) return $"{view.ModuleLabel} · 回应已锁定";

            // 结算模块：说清“还差几张”或“可以不要”
            if (view.Kind == ModuleKind.Settlement)
            {
                int needPick = 0, capPick = 0;
                if (view.Offers != null)
                {
                    for (int i = 0; i < view.Offers.Count; i++)
                    {
                        needPick += view.Offers[i].MinPick;
                        capPick += view.Offers[i].MaxPick;
                    }
                }

                if (needPick == 0 && capPick == 0) return $"{view.ModuleLabel} · 这一栏没有可选的牌";
                if (_picked.Count >= needPick) return $"{view.ModuleLabel} · 已选 {_picked.Count} 张，点「确认」继续";
                return $"{view.ModuleLabel} · 还需要选 {needPick - _picked.Count} 张";
            }

            int need = 0;
            if (view.Slots != null)
            {
                for (int i = 0; i < view.Slots.Count; i++) if (!view.Slots[i].Optional) need++;
            }
            return need == 0 ? $"{view.ModuleLabel} · 点「继续」往下走" : $"{view.ModuleLabel} · 还需要放 {need} 张牌";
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
