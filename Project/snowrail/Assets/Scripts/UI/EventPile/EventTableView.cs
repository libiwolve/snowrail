// =============================================================================
//  EventTableView.cs —— 小牌桌：把一条事件链画成"卡牌从左往右排"的空间
//  归属：UI（表现层）。挂在窗口的 [Table] 上（窗口的 [Viewport] 负责裁剪）。
//
//  ★ 它只做**读 + 画**（S2）：从 IEventRegistry 取 EventGraphView，铺成
//        事件牌 → 箭头 → 虚线槽位框 → 下一张事件牌
//    走过的步也铺在左边，并且**把玩家当时出的牌也画出来**
//    （EventStep.Placements 记着"每个槽位放了哪张牌"，按 CardDataId 查牌库还原）。
//
//  ★ 它不知道也不改变事件状态：不发 Respond、不调 Focus。那是 S4 和窗口的事。
//
//  ★ 为什么每次都整批销毁重建：只在 IEventRegistry.Changed 时重画（事件驱动，不是每帧），
//    节点数量最多十几个 —— 重建比维护一套 key→节点 的复用表更简单、更不容易出残影。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardView（投放过来的那张手牌）
using Snowrail.Core;      // CardData / CardInstance
using Snowrail.Events;    // IEventRegistry / EventGraphView / EventStep
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableView : MonoBehaviour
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

        [Tooltip("玩家出的牌与事件牌之间的贴边间距。")]
        public float LaneGap = 10f;

        // ---------------------------------------------------------------------
        //  配色
        // ---------------------------------------------------------------------
        [Header("配色")]
        public Color CardColor = new Color(1f, 1f, 1f, 0.97f);
        public Color CardColorPast = new Color(1f, 1f, 1f, 0.78f);
        public Color PlayedColor = new Color(0.86f, 0.93f, 1f, 0.95f);
        public Color SlotColor = new Color(0.86f, 0.93f, 1f, 0.36f);
        public Color EdgeLit = new Color(0.96f, 0.96f, 0.96f, 1f);
        public Color EdgeDim = new Color(1f, 1f, 1f, 0.26f);
        public Color GhostColor = new Color(1f, 1f, 1f, 0.34f);
        public Color InkColor = new Color(0.10f, 0.12f, 0.16f, 1f);
        public Color LabelColor = new Color(0.90f, 0.92f, 0.96f, 1f);

        [Header("调试")]
        public bool Log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private EventTableWindowView _window;
        private IEventRegistry _registry;
        private string _instanceId;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        /// <summary>
        /// 槽位下标 → 玩家拖进来暂存的牌（**只在 UI 这边**，没提交前引擎不知道）。
        /// ★ 引擎最终按 TryAssignSlots 自己分配槽位，这里只是“视觉暂存位”。
        /// </summary>
        private readonly Dictionary<int, CardInstance> _staged = new Dictionary<int, CardInstance>();

        // ---------------------------------------------------------------------
        //  布局缓存：**只增不改**（图的内容只能增加，已有的不许删掉或挪动）
        // ---------------------------------------------------------------------

        /// <summary>一步在牌桌上占的位置。<b>分配一次，之后永不改变。</b></summary>
        private sealed class StepLayout
        {
            /// <summary>事件牌左边缘。</summary>
            public float CardX;

            /// <summary>槽位 / 出牌区左边缘（<see cref="HasSlots"/> 为假时无意义）。</summary>
            public float SlotsX;

            /// <summary>这一步内容的最右边缘（箭头从这里出发）。</summary>
            public float ContentRight;

            /// <summary>这一步（当时作为当前步）有没有槽位。</summary>
            public bool HasSlots;

            /// <summary>槽位号 → y（纵坐标开槽一次就定死）。</summary>
            public readonly Dictionary<int, float> SlotY = new Dictionary<int, float>();

            /// <summary>没赶上“当前步”的老步骤：出过的牌只能按横向小牌排的位置。</summary>
            public readonly List<float> FallbackX = new List<float>();
        }

        /// <summary>history 下标 → 那一步的布局。</summary>
        private readonly Dictionary<int, StepLayout> _stepLayouts = new Dictionary<int, StepLayout>();

        /// <summary>已经占到的最右边缘。<b>单调递增</b> —— 新内容只往右接。</summary>
        private float _cursorX;

        /// <summary>
        /// 这条事件已经结束了（<see cref="Refresh"/> 拿不到快照）。
        /// ★ 结束后**不清空牌桌**，但所有操作按钮都要失效。
        /// </summary>
        private bool _finished;

        /// <summary>奖励区（箭头之上）的中心 y。</summary>
        private float RewardZoneY => 26f + CardSize.y * 0.5f;

        private static Font _uiFont;

        /// <summary>当前画的是哪条事件。</summary>
        public string ShownInstanceId => _instanceId;

        /// <summary>当前绑定的事件系统（S3/S4 还要用）。</summary>
        public IEventRegistry Registry => _registry;

        /// <summary>当前画出来的节点数（验收时看它 &gt; 0）。</summary>
        public int SpawnedCount => _spawned.Count;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public void Configure(EventTableWindowView window)
        {
            _window = window != null ? window : GetComponentInParent<EventTableWindowView>();
            if (_window != null)
            {
                _window.Confirmed -= OnConfirm;     // 幂等：重复 Configure 不会重复订阅
                _window.Confirmed += OnConfirm;
            }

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

            // 换成另一条事件 ⇒ 布局缓存作废（同一条事件重新 Bind 也重来，反正内容没变）
            if (_instanceId != instanceId) ResetLayout();

            _registry = registry;
            _instanceId = instanceId;

            if (_registry != null) _registry.Changed += OnRegistryChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_registry != null) _registry.Changed -= OnRegistryChanged;
            _registry = null;
        }

        private void OnDestroy()
        {
            if (_window != null) _window.Confirmed -= OnConfirm;

            // ★ 组件没了就别再藏着别人的手牌
            UnstageAll();
        }

        /// <summary>清空布局缓存（换事件时调）。</summary>
        private void ResetLayout()
        {
            _stepLayouts.Clear();
            _cursorX = LeftMargin;
        }

        private void OnRegistryChanged()
        {
            // 引擎已经把这一步锁了 ⇒ 暂存作废（否则会拿旧牌去提下一步）
            EventGraphView view = _registry != null && !string.IsNullOrEmpty(_instanceId)
                ? _registry.GetView(_instanceId) : null;
            if (view == null || view.ResponseLocked) UnstageAll();

            Refresh();
        }

        /// <summary>清空并重画一次（Changed 回调走这里）。</summary>
        public void Refresh()
        {
            if (_registry == null || string.IsNullOrEmpty(_instanceId))
            {
                ClearSpawned();
                _finished = false;
                SetStatus(_registry == null ? "事件系统未初始化。" : "没有选中事件。");
                return;
            }

            EventGraphView view = _registry.GetView(_instanceId);
            if (view == null)
            {
                // ★ 事件结束了**不清空牌桌**：玩家可能还想接着读这条链。
                //   保留最后画出来的东西，只把底部状态和按钮改成"已结束"。
                _finished = true;
                if (_window != null)
                {
                    _window.SetConfirmLabel("已结束");
                    _window.SetConfirmInteractable(false);
                }
                SetStatus("事件已结束 · 可以继续翻看这条链");
                return;
            }

            _finished = false;
            ClearSpawned();

            // ★ Status / OfferedRewards 在 IEventSnapshot 上（EventGraphView 里没有这两样）
            IEventSnapshot snap = PickSnapshot();
            EventStatus status = snap != null ? snap.Status : EventStatus.Published;

            IReadOnlyList<EventStep> history = view.History != null ? view.History : System.Array.Empty<EventStep>();
            IReadOnlyList<EventSlotView> slots = view.Slots != null ? view.Slots : System.Array.Empty<EventSlotView>();
            int last = history.Count - 1;

            // ① 先补齐布局（**只增不改**：已摆好的坐标一律不动）
            EnsureLayout(history, slots);

            // ② 铺走过的路（含当前节点）：事件牌 → 槽位 / 玩家当时出的牌 → 箭头
            for (int i = 0; i <= last; i++)
            {
                EventStep step = history[i];
                StepLayout l = _stepLayouts[i];
                bool isCurrent = i == last;

                MakeCard(step.Card, step.NodeId, l.CardX, 0f, CardSize, isCurrent ? CardColor : CardColorPast);

                if (isCurrent)
                {
                    // 当前节点：卡右边缘 → 各槽位（纵向并排）
                    if (l.HasSlots)
                    {
                        for (int s = 0; s < slots.Count; s++)
                        {
                            EventSlotView slot = slots[s];
                            float y = l.SlotY.TryGetValue(slot.Index, out float sy) ? sy : 0f;
                            MakeArrow(l.CardX + CardSize.x, l.SlotsX, y, null, EdgeDim);
                            MakeSlot(slot, l.SlotsX, y);
                        }
                    }
                }
                else
                {
                    // 走过的步：玩家当时出的牌画在**槽位原来的位置**（东西不许挪）
                    DrawPlayedCards(step, l);

                    if (_stepLayouts.TryGetValue(i + 1, out StepLayout nextL))
                        MakeArrow(l.ContentRight, nextL.CardX, 0f, step.TakenEdgeLabel, EdgeLit);
                }
            }

            // ③ 当前节点右边缘 → 右边那块（结束标记 / 奖励 / 下一跳）
            //   ★ 系统发事件、还在等回应时**不剧透后续路径**：有出边也什么都不画。
            IReadOnlyList<EventEdgeView> edges = view.Edges;
            bool hasEdges = edges != null && edges.Count > 0;
            bool showNext = view.ResponseLocked;          // 回应锁定后箭头才亮（引擎语义）

            float rightX = _cursorX;
            StepLayout cur = last >= 0 && _stepLayouts.TryGetValue(last, out StepLayout cl) ? cl : null;

            if (status == EventStatus.RewardsOffered)
            {
                if (cur != null) MakeArrow(cur.ContentRight, rightX, 0f, null, EdgeDim);
                MakeRewards(snap, rightX, RewardZoneY);
            }
            else if (showNext && hasEdges)
            {
                if (cur != null) MakeArrow(cur.ContentRight, rightX, 0f, null, EdgeDim);
                for (int i = 0; i < edges.Count; i++)
                {
                    float y = StackY(i, edges.Count, SlotSize.y + RowGap);
                    EventEdgeView edge = edges[i];

                    MakeArrow(rightX, rightX + Gap, y, edge.Label, edge.Available ? EdgeLit : EdgeDim);
                    MakeCard(edge.ToCard, edge.ToNodeId, rightX + Gap, y, CardSize,
                             edge.Available ? CardColorPast : GhostColor);
                }
            }
            else if (!hasEdges)
            {
                if (cur != null) MakeArrow(cur.ContentRight, rightX, 0f, null, EdgeDim);
                MakeEndMark(rightX, 0f);
            }

            // ④ 底部状态 + 确认按钮
            SetStatus(BuildStatus(view, status));
            UpdateConfirm(view, status);
        }

        // ---------------------------------------------------------------------
        //  布局：只增不改
        // ---------------------------------------------------------------------

        /// <summary>
        /// 补齐 history 里每一步的坐标。**已有的键直接跳过** —— 这就是"图只能增加，已有不能变动"
        /// 的落点：一步一旦摆上牌桌，坐标就固定，后面的内容只往右边接。
        /// </summary>
        private void EnsureLayout(IReadOnlyList<EventStep> history, IReadOnlyList<EventSlotView> slots)
        {
            if (history == null || history.Count == 0) return;
            if (_stepLayouts.Count == 0) _cursorX = LeftMargin;

            for (int i = 0; i < history.Count; i++)
            {
                if (_stepLayouts.ContainsKey(i)) continue;

                var l = new StepLayout { CardX = _cursorX };

                // 只有"当前步"（最后一个）拿得到槽位快照 ⇒ 槽位区在这一刻一次性预留，之后不再变
                bool isCurrent = i == history.Count - 1;
                if (isCurrent && slots != null && slots.Count > 0)
                {
                    l.HasSlots = true;
                    l.SlotsX = l.CardX + CardSize.x + Gap * 0.5f;
                    for (int s = 0; s < slots.Count; s++)
                        l.SlotY[slots[s].Index] = StackY(s, slots.Count, SlotSize.y + RowGap);

                    l.ContentRight = l.SlotsX + SlotSize.x;
                }
                else
                {
                    l.ContentRight = l.CardX + CardSize.x;

                    // 没赶上"当前步"的老步骤（中途打开窗口）：出过的牌只能按横向小牌排
                    int count = history[i].Placements != null ? history[i].Placements.Count : 0;
                    for (int p = 0; p < count; p++)
                    {
                        l.FallbackX.Add(l.ContentRight + LaneGap);
                        l.ContentRight += LaneGap + SmallSize.x;
                    }
                }

                _stepLayouts[i] = l;
                _cursorX = l.ContentRight + Gap;
            }
        }

        /// <summary>把某一步玩家出过的牌画出来（优先画在槽位原位，槽位不知道时才横排）。</summary>
        private void DrawPlayedCards(EventStep step, StepLayout l)
        {
            if (step.Placements == null || step.Placements.Count == 0) return;

            // ★ 连着“事件牌 → 这张牌”的那根箭头一起画：
            //   待回应时它是“牌 → 虚线槽位”，出牌后槽位变成牌，箭头**不能因此消失**。
            float fromX = l.CardX + CardSize.x;

            for (int p = 0; p < step.Placements.Count; p++)
            {
                EventSlotPlacement placement = step.Placements[p];
                CardData played = ResolveCard(placement.CardDataId);

                if (l.HasSlots && l.SlotY.TryGetValue(placement.SlotIndex, out float y))
                {
                    // ★ 画在**槽位原来的位置**：内容不许挪动
                    MakeArrow(fromX, l.SlotsX, y, null, EdgeDim);
                    MakeCard(played, placement.CardDataId, l.SlotsX, y, SlotSize, PlayedColor);
                }
                else if (p < l.FallbackX.Count)
                {
                    MakeArrow(fromX, l.FallbackX[p], 0f, null, EdgeDim);
                    MakeCard(played, placement.CardDataId, l.FallbackX[p], 0f, SmallSize, PlayedColor);
                    fromX = l.FallbackX[p] + SmallSize.x;
                }
            }
        }

        // ---------------------------------------------------------------------
        //  奖励（节点级三选一）
        // ---------------------------------------------------------------------

        /// <summary>
        /// 三张奖励牌横排 + 每张可点。点一张 = ClaimReward（它内部会自己结算）。
        /// ★ 位置在**主干箭头的上方**（设计 2.2 的 reward 区），不占箭头那条线。
        /// </summary>
        private void MakeRewards(IEventSnapshot snap, float x, float y)
        {
            IReadOnlyList<CardData> rewards = snap != null ? snap.OfferedRewards : null;
            if (rewards == null || rewards.Count == 0)
            {
                MakeLabel("奖励阶段，但 OfferedRewards 是空的", x, y);
                return;
            }

            MakeLabel("三选一：点一张领取", x, y + CardSize.y * 0.5f + 14f);

            for (int i = 0; i < rewards.Count; i++)
            {
                MakeRewardCard(rewards[i], x + i * (CardSize.x + 24f), y);
            }
        }

        private void MakeRewardCard(CardData reward, float x, float y)
        {
            var rt = NewRect(CardSize, x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(1f, 0.93f, 0.70f, 0.97f);   // 暖黄 = 奖励
            bg.raycastTarget = true;

            var titleRt = Child(rt, "Title", new Vector2(8f, 0f), new Vector2(-8f, -8f));
            NewText(titleRt, CardTitle(reward), 20, InkColor, TextAnchor.UpperLeft);

            if (reward != null && !string.IsNullOrEmpty(reward.Description))
            {
                var descRt = Child(rt, "Desc", new Vector2(8f, 8f), new Vector2(-8f, -40f));
                NewText(descRt, reward.Description, 14, new Color(InkColor.r, InkColor.g, InkColor.b, 0.75f),
                        TextAnchor.UpperLeft);
            }

            string id = reward != null ? reward.Id : null;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => OnClaim(id));
        }

        /// <summary>领取奖励。ClaimReward 成功后自己会 Resolve，**不用再调 Finish**。</summary>
        private void OnClaim(string cardDataId)
        {
            if (_finished || _registry == null || string.IsNullOrEmpty(_instanceId) || string.IsNullOrEmpty(cardDataId)) return;

            if (_registry.ClaimReward(_instanceId, cardDataId))
            {
                UnstageAll();
                if (Log) Debug.Log($"[Events][UI] 已领取奖励 {cardDataId}。");
            }
            else
            {
                SetStatus("领取被拒绝（原因看 Console）。");
            }

            Refresh();
        }

        // ---------------------------------------------------------------------
        //  暂存 / 提交（S3 + S4）
        // ---------------------------------------------------------------------

        /// <summary>把手牌放进某个槽位（只暂存，不提交）。★ 放上去的牌同时从手牌区隐藏。</summary>
        public void StageCard(int slotIndex, CardInstance card)
        {
            if (_finished || card == null) return;

            // 同一个槽位换牌：把旧的那张还回手牌区
            if (_staged.TryGetValue(slotIndex, out CardInstance old) && old != null && !ReferenceEquals(old, card))
                SetHandHidden(old, false);

            _staged[slotIndex] = card;
            SetHandHidden(card, true);
            Refresh();
        }

        /// <summary>取回某个槽位暂存的牌（同时让它回手牌区）。</summary>
        public void ClearStaged(int slotIndex)
        {
            if (_finished) return;
            if (!_staged.TryGetValue(slotIndex, out CardInstance card)) return;

            SetHandHidden(card, false);
            _staged.Remove(slotIndex);
            Refresh();
        }

        /// <summary>清空暂存，并把牌全部还回手牌区。</summary>
        private void UnstageAll()
        {
            if (_staged.Count == 0) return;

            foreach (var pair in _staged) SetHandHidden(pair.Value, false);
            _staged.Clear();
        }

        /// <summary>让手牌区隐藏 / 恢复某张牌（只影响画，不动手牌数据）。</summary>
        private static void SetHandHidden(CardInstance card, bool hidden)
        {
            if (card == null) return;
            HandCardHud hud = HandCardHud.Instance;
            if (hud != null) hud.SetCardHidden(card, hidden);
        }

        /// <summary>底部按钮：把暂存的牌一次性交给引擎。空列表 = 「继续」（空回应前进）。</summary>
        private void OnConfirm()
        {
            if (_finished || _registry == null || string.IsNullOrEmpty(_instanceId)) return;

            var cards = new List<CardInstance>(_staged.Count);
            foreach (var pair in _staged)
            {
                if (pair.Value != null) cards.Add(pair.Value);
            }

            if (_registry.Respond(_instanceId, cards))
            {
                UnstageAll();
                if (Log) Debug.Log($"[Events][UI] 已提交回应（{cards.Count} 张）。");
            }
            else
            {
                // 被拒时状态不变 ⇒ 暂存**不清**，让玩家改了再提交
                SetStatus("回应被拒绝（原因看 Console），暂存保留。");
            }

            Refresh();
        }

        /// <summary>按钮可用性 / 文案：必要时（0 个必需槽位）显示「继续」。</summary>
        private void UpdateConfirm(EventGraphView view, EventStatus status)
        {
            if (_window == null) return;

            // 奖励阶段：底部按钮不参与（去点牌）
            if (status == EventStatus.RewardsOffered)
            {
                _window.SetConfirmLabel("领取奖励");
                _window.SetConfirmInteractable(false);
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

            if (need == 0)
            {
                _window.SetConfirmLabel("继续");
                _window.SetConfirmInteractable(!view.ResponseLocked);
            }
            else
            {
                _window.SetConfirmLabel("确认出牌");
                _window.SetConfirmInteractable(have >= need && !view.ResponseLocked);
            }
        }

        // ---------------------------------------------------------------------
        //  画东西
        // ---------------------------------------------------------------------
        private void MakeCard(CardData data, string fallbackId, float x, float y, Vector2 size, Color color)
        {
            var rt = NewRect(size, x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = color;
            bg.raycastTarget = false;

            string title = data != null && !string.IsNullOrEmpty(data.DisplayName) ? data.DisplayName
                         : !string.IsNullOrEmpty(fallbackId) ? fallbackId : "（空节点）";

            var titleRt = Child(rt, "Title", new Vector2(8f, 0f), new Vector2(-8f, -8f));
            NewText(titleRt, title, 20, InkColor, TextAnchor.UpperLeft);

            if (data != null && !string.IsNullOrEmpty(data.Description))
            {
                var descRt = Child(rt, "Desc", new Vector2(8f, 8f), new Vector2(-8f, -40f));
                NewText(descRt, data.Description, 14, new Color(InkColor.r, InkColor.g, InkColor.b, 0.75f),
                        TextAnchor.UpperLeft);
            }
        }

        private void MakeSlot(EventSlotView slot, float x, float y)
        {
            int index = slot.Index;
            bool hasStaged = _staged.TryGetValue(index, out CardInstance stagedCard) && stagedCard != null;

            // ★ 引擎已经收下了这个槽位的牌（例如链尾锁定后直接发奖励、还没往下走）——
            //   这时 runtime.Placements 还在，但 UI 的 _staged 已经清空了。
            //   不认这个字段，玩家刚出的牌就会"凭空消失"。
            CardData engineFilled = hasStaged ? null : ResolveCard(slot.FilledCardDataId);
            bool slotFilled = hasStaged || !string.IsNullOrEmpty(slot.FilledCardDataId);

            var rt = NewRect(SlotSize, x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = slotFilled ? PlayedColor : SlotColor;
            bg.raycastTarget = true;          // 要吃投放/点击

            var labelRt = Child(rt, "Label", new Vector2(8f, 0f), new Vector2(-8f, -8f));
            var hintRt = Child(rt, "Hint", new Vector2(8f, 8f), new Vector2(-8f, -44f));

            if (slotFilled)
            {
                string name = hasStaged
                    ? (stagedCard.Data != null && !string.IsNullOrEmpty(stagedCard.Data.DisplayName)
                        ? stagedCard.Data.DisplayName
                        : stagedCard.Data != null ? stagedCard.Data.Id : "已放牌")
                    : CardTitle(engineFilled);

                NewText(labelRt, name, 18, InkColor, TextAnchor.UpperLeft);

                if (hasStaged)
                {
                    NewText(hintRt, "点一下取回", 14, new Color(InkColor.r, InkColor.g, InkColor.b, 0.7f), TextAnchor.LowerLeft);

                    var btn = rt.gameObject.AddComponent<Button>();
                    btn.targetGraphic = bg;
                    btn.onClick.AddListener(() => ClearStaged(index));
                }
                else
                {
                    // 已经交给引擎了 ⇒ 不能再取回
                    NewText(hintRt, "已出牌", 14, new Color(InkColor.r, InkColor.g, InkColor.b, 0.7f), TextAnchor.LowerLeft);
                }
            }
            else
            {
                NewText(labelRt, string.IsNullOrEmpty(slot.Label) ? "回应" : slot.Label, 18, LabelColor, TextAnchor.UpperLeft);
                NewText(hintRt, slot.Optional ? "（可选）拖一张牌进来" : "（必需）拖一张牌进来", 14,
                        new Color(LabelColor.r, LabelColor.g, LabelColor.b, 0.75f), TextAnchor.LowerLeft);
            }

            // 未填时呼吸闪烁；填了就停（包括已被引擎收下的）
            rt.gameObject.AddComponent<SlotPulse>().Configure(bg, slotFilled);
            // 接收手牌投放（拖进来就暂存）
            rt.gameObject.AddComponent<EventSlotDropTarget>().Configure(this, index);
        }

        private void MakeArrow(float x0, float x1, float y, string label, Color color)
        {
            var rt = NewRect(new Vector2(Mathf.Max(8f, x1 - x0), 3f), x0, y);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            if (!string.IsNullOrEmpty(label))
            {
                var labelRt = Child(rt, "Label", new Vector2(-40f, 4f), new Vector2(40f, 34f));
                labelRt.anchorMin = new Vector2(0f, 0.5f);
                labelRt.anchorMax = new Vector2(1f, 0.5f);
                labelRt.offsetMin = new Vector2(0f, 4f);
                labelRt.offsetMax = new Vector2(0f, 34f);
                NewText(labelRt, label, 14, LabelColor, TextAnchor.LowerCenter);
            }
        }

        private void MakeEndMark(float x, float y)
        {
            var rt = NewRect(new Vector2(160f, 56f), x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(0.30f, 0.46f, 0.34f, 0.95f);   // 绿色 = “收尾”
            bg.raycastTarget = true;

            var labelRt = Child(rt, "Label", Vector2.zero, Vector2.zero);
            FullStretch(labelRt);
            NewText(labelRt, "结束", 22, Color.white, TextAnchor.MiddleCenter);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(OnEndClicked);
        }

        /// <summary>「结束」按钮：结算这条事件，然后关掉小牌桌窗口。</summary>
        private void OnEndClicked()
        {
            if (_finished) return;

            if (_registry != null && !string.IsNullOrEmpty(_instanceId))
            {
                // Finish 从任何非 Resolved 状态都能调：回收临时行动牌 + Resolve
                if (_registry.Finish(_instanceId))
                {
                    if (Log) Debug.Log($"[Events][UI] 已结束事件 {_instanceId}。");
                }
                else
                {
                    SetStatus("结束被拒绝（原因看 Console）。");
                }
            }

            UnstageAll();
            if (_window != null) _window.Close();
            Refresh();
        }

        // ---------------------------------------------------------------------
        //  小工具
        // ---------------------------------------------------------------------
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

        private void MakeLabel(string text, float x, float y)
        {
            var rt = NewRect(new Vector2(Mathf.Max(220f, text.Length * 18f), 28f), x, y);
            NewText(rt, text, 16, LabelColor, TextAnchor.MiddleLeft);
        }

        private static string CardTitle(CardData card)
        {
            if (card == null) return "（空）";
            if (!string.IsNullOrEmpty(card.DisplayName)) return card.DisplayName;
            return string.IsNullOrEmpty(card.Id) ? "（未命名）" : card.Id;
        }

        private void SetStatus(string text)
        {
            if (_window != null) _window.SetStatus(text);
        }

        private void ClearSpawned()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }
            _spawned.Clear();
        }

        /// <summary>多张卡纵向并排时的 y：第 0 张在最上面，以中轴为中心展开。</summary>
        private static float StackY(int index, int count, float step)
        {
            if (count <= 1) return 0f;
            return ((count - 1) * 0.5f - index) * step;
        }

        /// <summary>图纸 id → CardData（走过的 Placements 只存 id）。查不到就返回 null，画成 id 文字。</summary>
        private static CardData ResolveCard(string cardDataId)
        {
            if (string.IsNullOrEmpty(cardDataId)) return null;

            // ★ 必须全名：本文件同时 using 了 Snowrail.Events 和 UnityEngine.EventSystems，
            //   光写 EventSystem 会 CS0104（两个同名类）。
            EventDeckConfig deck = Snowrail.Events.EventSystem.Deck;
            if (deck == null) return null;

            CardData found = FindIn(deck.EventCards, cardDataId);
            if (found != null) return found;
            found = FindIn(deck.StopActionCards, cardDataId);
            if (found != null) return found;
            found = FindIn(deck.ResponseActionCards, cardDataId);
            if (found != null) return found;
            return FindIn(deck.RewardCards, cardDataId);
        }

        private static CardData FindIn(IReadOnlyList<CardData> cards, string id)
        {
            if (cards == null) return null;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].Id == id) return cards[i];
            }
            return null;
        }

        private RectTransform NewRect(Vector2 size, float x, float y)
        {
            var go = new GameObject("N", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            // 以 [Table] 的左边中点为原点：anchor (0, 0.5)，pivot (0, 0.5)
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            _spawned.Add(go);
            return rt;
        }

        private static RectTransform Child(RectTransform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Text NewText(RectTransform rt, string text, int size, Color color, TextAnchor anchor)
        {
            var t = rt.gameObject.AddComponent<Text>();
            // ★ 旧版 UnityEngine.UI.Text + LegacyRuntime.ttf：TMP 默认字体没有汉字，会变方块 □
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = _uiFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        private static void FullStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>虚线槽位的呼吸闪烁：未填时闪，填了就停（只用 unscaledTime，暂停也能闪）。</summary>
    [DisallowMultipleComponent]
    internal sealed class SlotPulse : MonoBehaviour
    {
        private Image _image;
        private bool _staged;
        private float _baseAlpha = 1f;

        public void Configure(Image image, bool staged)
        {
            _image = image;
            _staged = staged;
            if (_image != null) _baseAlpha = _image.color.a;
        }

        private void Update()
        {
            if (_image == null) return;
            var c = _image.color;
            c.a = _staged ? _baseAlpha : Mathf.Lerp(0.25f, 0.75f, Mathf.PingPong(Time.unscaledTime * 1.2f, 1f));
            _image.color = c;
        }
    }

    /// <summary>虚线槽位接收手牌投放：拖进来就交给 <see cref="EventTableView"/> 暂存。</summary>
    [DisallowMultipleComponent]
    internal sealed class EventSlotDropTarget : MonoBehaviour, IDropHandler
    {
        private EventTableView _table;
        private int _slotIndex;

        public void Configure(EventTableView table, int slotIndex)
        {
            _table = table;
            _slotIndex = slotIndex;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (_table == null || eventData == null || eventData.pointerDrag == null) return;

            var card = eventData.pointerDrag.GetComponent<HandCardView>();
            if (card == null) return;

            _table.StageCard(_slotIndex, card.Card);
        }
    }

    /// <summary>
    /// 小牌桌的平移 + 缩放。挂在 **[Viewport]** 上（不是 [Table] 上）：
    /// 落在空白处的拖拽会冒泡到它 ⇒ 平移；落在卡牌/槽位上的会被子物体先吃掉。
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class TablePanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [Header("缩放")]
        public float MinScale = 0.5f;
        public float MaxScale = 2.0f;
        public float ZoomStep = 0.1f;

        private RectTransform _table;
        private Vector2 _dragStartAnchored;
        private Vector2 _dragStartPointer;

        public void Configure(RectTransform table) => _table = table;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            _dragStartAnchored = _table.anchoredPosition;
            _dragStartPointer = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            // ★ Canvas 是 Constant Pixel Size（scaleFactor = 1）⇒ 屏幕像素 == 本地单位
            _table.anchoredPosition = _dragStartAnchored + (eventData.position - _dragStartPointer);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_table == null) return;

            float oldScale = _table.localScale.x;
            float newScale = Mathf.Clamp(oldScale * (1f + eventData.scrollDelta.y * ZoomStep), MinScale, MaxScale);
            if (Mathf.Approximately(newScale, oldScale)) return;

            // 以鼠标位置为锚点：缩放前/后各取一次光标在父节点下的局部点，把差值补回去
            var parent = _table.parent as RectTransform;
            if (parent == null) { _table.localScale = new Vector3(newScale, newScale, 1f); return; }

            bool okBefore = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, eventData.position, null, out Vector2 before);
            _table.localScale = new Vector3(newScale, newScale, 1f);
            bool okAfter = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, eventData.position, null, out Vector2 after);

            if (okBefore && okAfter) _table.anchoredPosition += before - after;
        }
    }
}
