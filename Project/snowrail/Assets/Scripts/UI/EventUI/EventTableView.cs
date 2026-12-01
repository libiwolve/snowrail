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
//  ★ 和手牌的关系：牌拖到槽位时**真的**从手牌分区挪走（Zone → Pickable），
//    取回/确认时再挪回去或改成 Table。所以不再需要往手牌区登记过滤器。
//    手牌自己去问"这张该不该画"。本组件失活就自动失效，不需要配对清理。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;       // CardData / CardInstance / CardZone / Services
using Snowrail.Cards;      // CardSfx
using Snowrail.Events;     // IEventRegistry / EventStatus
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableView : MonoBehaviour
    {
        [Header("布局（像素）")]
        public float LeftMargin = 40f;

        [Tooltip("事件牌尺寸（纵向 = 卡面比例 0.715，3D 卡会正好填满这个框）")]
        public Vector2 CardSize = new Vector2(200f, 280f);
        public Vector2 SmallSize = new Vector2(164f, 230f);

        [Tooltip("槽位尺寸：与事件牌一致，打上牌之后卡牌正好盖住虚线框")]
        public Vector2 SlotSize = new Vector2(184f, 258f);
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

        [Header("剧情推进取景")]
        [Tooltip("新步骤或重新打开牌桌时，将当前内容移入可视区；保留手动缩放，普通点选不会拉回视角。")]
        public bool RevealNewSteps = true;
        [Min(0)] public float RevealMargin = 24f;
        [Tooltip("进入无出牌槽的结果节点时，将结果牌放大到可视区；离开结果后恢复之前的缩放。")]
        public bool FrameResultCards = true;

        [Header("节点独白")]
        [Range(0, 1)] public float NarrationVolume = .85f;
        // A bespoke presentation (the prologue) may own narration for one event.
        public string ExternalNarrationInstanceId { get; set; }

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

        /// <summary>最后一份牌桌数据。★ 事件 Resolved 后 1 秒 runtime 就被移出注册表，
        /// 但窗口还开着 —— 得接着用这一份画，否则结算留在桌上的牌会凭空消失
        /// （节点牌看不出问题，是因为它能靠 `step.CardId` 退回图纸）。</summary>
        private EventSystem.TableCards _lastTable;
        private EventStatus _lastStatus = EventStatus.Published;

        /// <summary>
        /// 桌面上的牌桶（三类牌分存）。★ 槽位里"哪张牌在哪"直接读这里，不再自己维护一份字典。
        /// </summary>
        private EventSystem.TableCards Table =>
            _registry != null && !string.IsNullOrEmpty(_instanceId) ? _registry.GetTableCards(_instanceId) : null;

        /// <summary>
        /// 结算已点选的候选牌（**实物**，来自桌面 `TableCards.Offers`）。
        /// ★ 不能存卡牌 id：候选里允许同一个 id 写多遍（"给两张柴"），按 id 记会把两张一起选中。
        /// ★ 只是 UI 的临时选中态，引擎只在「确认」时收到最终列表（设计 §4.4.1）。
        /// </summary>
        private readonly List<CardInstance> _picked = new List<CardInstance>();

        /// <summary>这条事件已经结束了（拿不到快照）。★ 结束后**不清空牌桌**，但所有操作失效。</summary>
        private bool _finished;
        private bool _resolved;
        private bool _revealPending;
        private bool _frameResultPending;
        private float? _scaleBeforeResult;
        private int _shownStepCount = -1;
        private string _shownModule;
        private bool _shownLocked;
        private EventTableNarration _narration;

        public event Action<int, CardInstance> CardStaged;
        public event Action<RectTransform> SettlementShown;
        public event Action<CardInstance> OfferPicked;

        public string ShownInstanceId => _instanceId;
        bool HasManualView => transform.parent.GetComponent<TablePanZoom>()?.HasUserView == true;
        /// <summary>Optional presentation hold, scoped by event and module. Ordinary tables have none.</summary>
        public System.Func<string, StoryGraphView, bool> ContinuationGate { get; set; }
        public System.Func<string, StoryGraphView, string> ConfirmLabelOverride { get; set; }

        /// <summary>Explicit presentation request; ordinary tables retain manual pan/zoom.</summary>
        public void FrameCurrentStep(float scale = 1.5f)
        {
            if (HasManualView) return;
            if (_lastView?.History == null || _lastView.History.Count == 0) return;
            if (!_layout.Steps.TryGetValue(_lastView.History.Count - 1, out var step)) return;
            var content = (RectTransform)transform;
            var viewport = transform.parent as RectTransform;
            if (!viewport) return;
            content.localScale = new Vector3(scale, scale, 1);
            // NewRect uses a left/vertical-centre origin. Leave previous results visible to the left.
            float centre = (step.CardX + step.ContentRight) * .5f;
            content.anchoredPosition = new Vector2(viewport.rect.width * (.60f - content.anchorMin.x)
                - (centre - content.rect.width * content.pivot.x) * scale, 0);
        }
        public IEventRegistry Registry => _registry;
        public int SpawnedCount => _renderer != null ? _renderer.SpawnedCount : 0;

        public bool TryCaptureCardPosition(CardData data,ref int after,out Rect screenRect)
        {
            screenRect=default;
            return _renderer!=null && _renderer.TryCaptureCard(data,ref after,out screenRect);
        }

        /// <summary>能不能对这条事件做操作（一个入口，别在 5 个 handler 里各写一遍）。</summary>
        private bool CanOperate => !_finished && _registry != null && !string.IsNullOrEmpty(_instanceId);

        // ---------------------------------------------------------------------
        //  渲染层要读的
        // ---------------------------------------------------------------------
        internal bool IsFinished => _finished || _resolved;

        /// <summary>图纸 id → 图纸。★ 走 IEventRegistry 的契约，不摸 EventSystem.Deck 静态全局。</summary>
        internal CardData ResolveCard(string cardDataId) =>
            _registry != null ? _registry.LookupCard(cardDataId) : null;

        internal CardInstance StagedOf(int slotIndex)
        {
            EventSystem.TableCards table = Table;
            if (table != null && table.Slots.TryGetValue(slotIndex, out EventSystem.SlotEntry entry))
                return entry.Card;
            return null;
        }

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
            if (_registry == null || _instanceId != instanceId) _shownStepCount = -1;
            if (_registry != null) _registry.Changed -= OnRegistryChanged;

            // 换成另一条事件 ⇒ 坐标缓存与已画内容整个作废
            if (_instanceId != instanceId)
            {
                RestoreTableScale();
                transform.parent.GetComponent<TablePanZoom>()?.ResetUserView();
                // ★ 换事件之前，把上一条桌上的槽位牌放回原分区
                if (_registry != null && !string.IsNullOrEmpty(_instanceId))
                    _registry.ReleasePickable(_instanceId);

                _layout.Reset(LeftMargin);
                _picked.Clear();
                _lastView = null;
                _lastSnap = null;
                _lastTable = null;
                _finished = false;
                if (_renderer != null) _renderer.Clear();
            }

            _registry = registry;
            _instanceId = instanceId;

            if (_registry != null) _registry.Changed += OnRegistryChanged;

            Refresh();
        }

        public void RevealCurrentStep() => _revealPending = true;

        /// <summary>
        /// 每帧把代理坐标写给牌桌上的 3D 卡。
        /// ★ 必须有：牌桌可平移/缩放（TablePanZoom），代理位置会变，卡得跟着走。
        /// </summary>
        private void LateUpdate()
        {
            if (_narration == null) _narration = new EventTableNarration(transform);
            if (_registry == null || _finished || _resolved || _lastView == null ||
                _instanceId == ExternalNarrationInstanceId)
                _narration.Stop();
            else
                _narration.Show(_instanceId, _lastView.ModuleId, (_lastView.History?.Count ?? 0) - 1,
                    _lastView.Kind == ModuleKind.Node
                        ? (string.IsNullOrWhiteSpace(_lastView.VoiceCue)
                            ? ResolveCard(_lastView.CardId)?.Voice : _registry.LookupVoice(_lastView.VoiceCue))
                        : null,
                    NarrationVolume, _lastView.Dialogue);
            if (_revealPending)
            {
                _revealPending = false;
                if (RevealNewSteps && !HasManualView && _renderer?.CurrentBounds is Rect bounds)
                {
                    var pan = transform.parent.GetComponent<TablePanZoom>();
                    if (_frameResultPending && _instanceId != ExternalNarrationInstanceId)
                    {
                        if (!_scaleBeforeResult.HasValue) _scaleBeforeResult = transform.localScale.x;
                        pan?.Frame(bounds, RevealMargin);
                    }
                    else pan?.Reveal(bounds, RevealMargin);
                }
                _frameResultPending = false;
            }
            if (_renderer != null) _renderer.SyncPositions();
            if (ContinuationGate != null && _lastView != null) UpdateConfirm(_lastView, _lastStatus);
        }

        private void OnDisable()
        {
            _narration?.Suspend();
            if (_registry != null) _registry.Changed -= OnRegistryChanged;

            // 窗口关着的时候看不见牌桌 ⇒ 槽位里没确认的牌该回原分区
            if (_registry != null && !string.IsNullOrEmpty(_instanceId))
                _registry.ReleasePickable(_instanceId);

            _registry = null;
            _revealPending = false;
            _frameResultPending = false;
        }

        private void RestoreTableScale()
        {
            if (!_scaleBeforeResult.HasValue) return;
            if (HasManualView) { _scaleBeforeResult = null; return; }
            float scale = _scaleBeforeResult.Value;
            transform.localScale = new Vector3(scale, scale, 1);
            _scaleBeforeResult = null;
        }

        private void OnDestroy()
        {
            _narration?.Stop();
            if (_window != null) _window.Confirmed -= OnConfirm;

            if (_registry != null && !string.IsNullOrEmpty(_instanceId))
                _registry.ReleasePickable(_instanceId);

            // 连 Stage 一起拆（只 Clear 会留下 [CardStage-Table] 节点）
            if (_renderer != null) _renderer.Dispose();
        }

        // ---------------------------------------------------------------------
        //  重画
        // ---------------------------------------------------------------------
        private void OnRegistryChanged()
        {
            // 引擎已经把这一步锁了 ⇒ 选中作废（槽位里的牌由引擎 ReturnSlots 回原分区）
            StoryGraphView view = _registry != null && !string.IsNullOrEmpty(_instanceId)
                ? _registry.GetView(_instanceId) : null;
            if (view == null || view.ResponseLocked)
            {
                _picked.Clear();
                if (_registry != null) _registry.ReleasePickable(_instanceId);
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
                _resolved = true;
                if (_lastView != null) Draw(_lastView, _lastSnap, _lastStatus);
                SetStatus("事件已结束 · 可以继续翻看这条链");
                SetConfirm("已结束", false);
                return;
            }

            _finished = false;

            IEventSnapshot snap = PickSnapshot();
            EventStatus status = snap != null ? snap.Status : EventStatus.Published;
            _resolved = status == EventStatus.Resolved;

            _lastView = view;
            _lastSnap = snap;
            _lastStatus = status;

            Draw(view, snap, status);

            int count = view.History?.Count ?? 0;
            bool readableResult = FrameResultCards && count > 1 && view.Kind == ModuleKind.Node &&
                !view.ResponseLocked && !string.IsNullOrEmpty(view.CardId) &&
                (view.Slots == null || view.Slots.Count == 0) && _instanceId != ExternalNarrationInstanceId;
            if (!readableResult) RestoreTableScale();
            if (_shownStepCount != count || _shownModule != view.ModuleId)
                _frameResultPending = readableResult;
            if (_shownStepCount != count || _shownModule != view.ModuleId || _shownLocked != view.ResponseLocked)
                _revealPending = true;
            _shownStepCount = count;
            _shownModule = view.ModuleId;
            _shownLocked = view.ResponseLocked;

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

            EventSystem.TableCards table = _registry.GetTableCards(_instanceId);

            // ★ 事件结束后 runtime 会被移出注册表（`ResolvedLingerSeconds = 1f`），但窗口还开着。
            //   这时继续用最后那一份牌桌，否则结算留在桌上的牌会凭空消失。
            if (table != null) _lastTable = table;
            else table = _lastTable;

            _layout.Ensure(history, slots, offers, table, this);

            // ★ 终局由事件状态决定，不由 module.HasExits 决定。
            //   Resolved 停留期间 / runtime 已移除后，都不能再画废弃出口。
            bool chainEnd = _finished
                         || _resolved
                         || status == EventStatus.Resolved
                         || view.IsTerminal;
            bool showNext = !chainEnd && view.ResponseLocked;

            _renderer.Render(history, slots, edges, status, showNext, chainEnd,
                             snap, offers, _picked, table, _layout);
            if (view.Kind == ModuleKind.Settlement &&
                _renderer.TryGetOfferRect(out var offerRect))
                SettlementShown?.Invoke(offerRect);
        }

        // ---------------------------------------------------------------------
        //  暂存 / 提交
        // ---------------------------------------------------------------------

        /// <summary>
        /// 把一张牌放进某个槽位：**真的**从原分区挪到 `Pickable`（不是隐藏）。
        /// ★ 牌离开手牌区后，手牌上限 / 排序自然就不算它了；取回时回原分区（临时行动牌回临时区）。
        /// </summary>
        public void StageCard(int slotIndex, CardInstance card)
        {
            if (!CanOperate || card == null) return;
            if (card.Data && card.Data.Container) { SetStatus("点击值勤包打开，先取出里面的物品。"); return; }

            EventSystem.TableCards table = Table;
            if (table == null) return;
            if (!SlotAccepts(slotIndex, card.Data))
            {
                SetStatus("这个槽位不接受这张牌。");
                return;
            }

            if (table.Slots.TryGetValue(slotIndex, out EventSystem.SlotEntry existing) &&
                existing.Card == card)
                return;

            CardZone origin = card.Zone;
            if (!MoveCard(card, CardZone.Pickable))
            {
                SetStatus("放不上去：这张牌现在不能挪到牌桌。");
                return;
            }

            if (table.Slots.TryGetValue(slotIndex, out existing) && existing.Card != null)
            {
                // Move the new card into Pickable first, then return the old
                // card. If returning the old card fails, undo the new move so
                // the table never ends in a half-replaced state.
                if (!MoveCard(existing.Card, existing.Origin))
                {
                    MoveCard(card, origin);
                    SetStatus("替换失败：旧牌无法回到原位置。");
                    return;
                }
            }

            CardSfx.PlayDrop(card.Data);
            table.Slots[slotIndex] = new EventSystem.SlotEntry { Card = card, Origin = origin };
            CardStaged?.Invoke(slotIndex, card);
            Refresh();
        }

        private bool SlotAccepts(int slotIndex, CardData card)
        {
            if (card == null) return false;
            StoryGraphView view = _registry != null && !string.IsNullOrEmpty(_instanceId)
                ? _registry.GetView(_instanceId) : null;
            if (view == null || view.Slots == null) return true;
            for (int i = 0; i < view.Slots.Count; i++)
            {
                StorySlotView slot = view.Slots[i];
                if (slot.Index != slotIndex) continue;
                return slot.Accepts(card);
            }
            return true;
        }

        public bool TryGetSlotRect(int slotIndex, out RectTransform rect)
        {
            if (_renderer != null) return _renderer.TryGetSlotRect(slotIndex, out rect);
            rect = null;
            return false;
        }

        public bool TryGetSettlementOfferRect(out RectTransform rect)
        {
            if (_renderer != null) return _renderer.TryGetOfferRect(out rect);
            rect = null;
            return false;
        }

        /// <summary>取回某个槽位的牌（回它原来的分区）。</summary>
        public void ClearStaged(int slotIndex)
        {
            if (!CanOperate) return;

            EventSystem.TableCards table = Table;
            if (table == null || !table.Slots.TryGetValue(slotIndex, out EventSystem.SlotEntry entry)) return;

            table.Slots.Remove(slotIndex);
            if (entry.Card != null) MoveCard(entry.Card, entry.Origin);

            Refresh();
        }

        /// <summary>挪分区（统一走手牌系统，它会发通知重排 UI；没有手牌系统时直接改字段）。</summary>
        private static bool MoveCard(CardInstance card, CardZone zone)
        {
            if (card == null) return false;

            var hand = Services.Hand;
            if (hand == null)
            {
                card.Zone = zone;
                return true;
            }

            if (zone == CardZone.Pickable || zone == CardZone.Table)
                return hand.MoveToTable(card, zone);

            var target = zone == CardZone.Hand
                ? hand.GetHandList(card.OwnerCharacterId)
                : zone == CardZone.Temporary
                    ? hand.GetTemporaryList(card.OwnerCharacterId)
                    : zone == CardZone.Backpack
                        ? hand.GetBackpackList(card.OwnerCharacterId)
                        : null;

            if (target != null) return hand.Move(card, null, target, zone);
            card.Zone = zone;
            return true;
        }

        /// <summary>结算栅：点牌 = 选中，再点 = 取消（设计 §4.4.1，选完还要点底部「确认」）。</summary>
        /// <param name="card">桌面上的那张候选牌（实物）。</param>
        public void TogglePick(CardInstance card)
        {
            if (!CanOperate || card == null) return;
            CardSfx.PlayClick(card.Data);

            StoryGraphView view = _registry != null ? _registry.GetView(_instanceId) : null;
            if (view == null || view.Kind != ModuleKind.Settlement || view.ResponseLocked) return;

            if (_picked.Remove(card)) { Refresh(); return; }

            EventSystem.TableCards table = _registry.GetTableCards(_instanceId);
            int offerIndex = OfferOfFlat(view.Offers, FlatIndexOf(table, card));
            if (offerIndex < 0) return;

            int left = 0;
            for (int i = 0; i < _picked.Count; i++)
            {
                if (OfferOfFlat(view.Offers, FlatIndexOf(table, _picked[i])) == offerIndex) left++;
            }

            int maxPick = view.Offers[offerIndex].MaxPick;
            if (left >= maxPick)
            {
                SetStatus($"这一栏最多选 {maxPick} 张，先取消一张再选。");
                return;
            }

            _picked.Add(card);
            OfferPicked?.Invoke(card);
            Refresh();
        }

        /// <summary>候选牌在桌面 `Offers` 里的扁平下标（顺序同 EventSystem.BuildOffers）。找不到返回 -1。</summary>
        private static int FlatIndexOf(EventSystem.TableCards table, CardInstance card)
        {
            if (table == null || card == null) return -1;

            for (int i = 0; i < table.Offers.Count; i++)
            {
                if (ReferenceEquals(table.Offers[i], card)) return i;
            }
            return -1;
        }

        /// <summary>扁平下标属于第几栏（按各栏候选数累加）。找不到返回 -1。</summary>
        private static int OfferOfFlat(IReadOnlyList<StoryOfferView> offers, int flat)
        {
            if (offers == null || flat < 0) return -1;

            int cursor = 0;
            for (int o = 0; o < offers.Count; o++)
            {
                string[] ids = offers[o].CardIds;
                if (ids == null || ids.Length == 0) continue;

                if (flat < cursor + ids.Length) return o;
                cursor += ids.Length;
            }
            return -1;
        }

        /// <summary>底部按钮：结算模块走 <see cref="ConfirmSettle"/>，其它模块把暂存的牌交给引擎。</summary>
        private void OnConfirm()
        {
            if (!CanOperate) return;

            StoryGraphView view = _registry != null ? _registry.GetView(_instanceId) : null;
            if (ContinuationGate != null && !ContinuationGate(_instanceId, view)) return;
            if (view != null && view.Kind == ModuleKind.Settlement && !view.ResponseLocked)
            {
                ConfirmSettle();
                return;
            }

            EventSystem.TableCards table = Table;

            // 槽位里现在的牌（按槽位号排序，结果稳定）
            var entries = new List<KeyValuePair<int, EventSystem.SlotEntry>>();
            if (table != null) entries.AddRange(table.Slots);
            entries.Sort((a, b) => a.Key.CompareTo(b.Key));

            var cards = new List<CardInstance>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Value.Card != null) cards.Add(entries[i].Value.Card);
            }

            // ★ 先清空槽位表：引擎推进时 EnsureTable 会 ReturnSlots，
            //   不清的话会把刚确认的牌当成"没确认"退回原分区。
            if (table != null) table.Slots.Clear();

            string characterId = GameManager.Instance != null && GameManager.Instance.State != null
                ? GameManager.Instance.State.ControlledCharacterId
                : null;
            if (_registry.Respond(_instanceId, characterId, cards))
            {
                // 确认出牌 ⇒ 牌从 Pickable 变成 Table（留在桌上当记录）
                for (int i = 0; i < cards.Count; i++)
                {
                    bool returned = false;
                    if (view != null)
                        for (int r = 0; r < view.ReturnCards.Count; r++)
                            if (view.ReturnCards[r] == cards[i].Id) { returned = true; break; }
                    if (!returned) MoveCard(cards[i], CardZone.Table);
                }
                if (Log) Debug.Log($"[Events][UI] 已提交回应（{cards.Count} 张）。");
            }
            else
            {
                // 被拒时状态不变 ⇒ 槽位**装回去**，让玩家改了再交
                if (table != null)
                {
                    for (int i = 0; i < entries.Count; i++) table.Slots[entries[i].Key] = entries[i].Value;
                }
                SetStatus((_registry as EventSystem)?.LastResponseFailure ?? "当前不能这样出牌，可以取回后再试。");
            }

            Refresh();
        }

        /// <summary>底部「确认」在结算模块里的提交：把已选实物换成卡牌 id 交给引擎。</summary>
        private void ConfirmSettle()
        {
            var pickedIds = new List<string>(_picked.Count);
            for (int i = 0; i < _picked.Count; i++)
            {
                CardInstance card = _picked[i];
                if (card != null && card.Data != null) pickedIds.Add(card.Data.Id);
            }

            if (!_registry.Settle(_instanceId, pickedIds, out string reason))
            {
                SetStatus("结算被拒绡：" + reason + "　—— 状态没变，可以重选。");
                return;
            }

            if (Log) Debug.Log($"[Events][UI] 结算提交（{pickedIds.Count} 张）。");
            _picked.Clear();
            Refresh();
        }

        /// <summary>兼容旧入口：领单栏的一张（= Settle 的单张转发）。</summary>
        internal void ClaimReward(string cardDataId)
        {
            if (!CanOperate || string.IsNullOrEmpty(cardDataId)) return;

            if (_registry.ClaimReward(_instanceId, cardDataId))
            {
                _picked.Clear();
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

            _picked.Clear();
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

        internal void ShowContainerStatus(string text) => SetStatus(text);

        private void SetConfirm(string label, bool interactable)
        {
            if (_window == null) return;
            _window.SetConfirmLabel(ConfirmLabelOverride?.Invoke(_instanceId, _lastView) ?? label);
            _window.SetConfirmInteractable(interactable);
        }

        /// <summary>按钮可用性 / 文案：必要时（0 个必需槽位）显示「继续」。</summary>
        private void UpdateConfirm(StoryGraphView view, EventStatus status)
        {
            if (ContinuationGate != null && !ContinuationGate(_instanceId, view))
            {
                SetStatus("请先读完当前剧情。");
                SetConfirm("画面淡入中…", false);
                return;
            }
            if (_window == null) return;

            if (status == EventStatus.Resolved || _resolved)
            {
                SetConfirm("已结束", false);
                return;
            }

            var container = ResolveCard(view.CardId)?.Container;
            if (view.Kind == ModuleKind.Node && container && container.IsStationary)
            {
                SetConfirm("收起报刊架", !view.ResponseLocked);
                return;
            }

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
                if (havePick > 0 && view.Offers != null && view.Offers.Count == 1 && view.Offers[0].AllOrNone && havePick != maxPick)
                { SetConfirm($"整组领取（{havePick}/{maxPick}）", false); return; }
                if (needPick == 0 && havePick == 0) SetConfirm("暂时不拿，继续", true);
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
                    if (Table != null && Table.Slots.ContainsKey(slot.Index)) have++;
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

            int need = 0, have = 0;
            if (view.Slots != null)
            {
                for (int i = 0; i < view.Slots.Count; i++)
                {
                    StorySlotView slot = view.Slots[i];
                    if (slot.Optional) continue;
                    need++;
                    if (Table != null && Table.Slots.ContainsKey(slot.Index)) have++;
                }
            }

            if (need == 0 && view.Kind == ModuleKind.Node && string.IsNullOrEmpty(view.CardId)) return "读完后点「继续」";
            if (need == 0) return $"{view.ModuleLabel} · 点「继续」往下走";
            return have >= need
                ? $"{view.ModuleLabel} · 必填槽位已放满，点「确认出牌」"
                : $"{view.ModuleLabel} · 必填槽位还差 {need - have} 张";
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
