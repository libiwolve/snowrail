// =============================================================================
//  EventTableRenderer.cs —— 把小牌桌的坐标画成 GameObject
//  归属：UI（表现层）。由 EventTableView 持有（**不是 MonoBehaviour**，
//  这样它不需要自己的节点，也不会被 AddComponent 之类的运行时魔法影响）。
//
//  ★ 2026-10-21 架构复盘：原来"画东西"和"算坐标 / 收投放 / 提交回应"混在 947 行的
//    EventTableView 里。现在职责切开：
//      EventTableLayout   —— 只算坐标（纯 C#）
//      EventTableRenderer —— 只画（本类）
//      EventTableView     —— 只做编排与交互
//
//  ★ 复用策略（两种，各取所需）：
//    · **卡牌 / 箭头**：内容一旦生成就不再变 ⇒ 走 keyed pool，同 key 只更新属性，
//      坐标没变时连属性都不写。这是绝大多数对象。
//    · **槽位 / 奖励牌 / 结束按钮**：带交互状态（按钮、投放区、呼吸闪烁）⇒ 每趟重建。
//      它们最多两三个，重建成本可以忽略，但省掉一套"状态型元素怎么增量更新"的复杂度。
//
//  ★ 它不碰 IEventRegistry：需要什么数据都从 IEventTableHost 问。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardDropZone / HandCardDropAction / HandCardView
using Snowrail.Core;       // CardData
using Snowrail.Events;     // EventStep / EventSlotView / EventEdgeView / EventStatus
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>牌桌配色（从 EventTableView 的 Inspector 字段抄过来）。</summary>
    public struct EventTableStyle
    {
        public Color CardColor;
        public Color CardColorPast;
        public Color PlayedColor;
        public Color SlotColor;
        public Color SlotHoverColor;
        public Color EdgeLit;
        public Color EdgeDim;
        public Color GhostColor;
        public Color InkColor;
        public Color LabelColor;
        public Color RewardColor;
        public Color EndColor;
    }

    /// <summary>渲染层要问宿主的东西（数据 + 回调）。</summary>
    internal interface IEventTableHost
    {
        EventTableMetrics Metrics { get; }
        EventTableStyle Style { get; }

        /// <summary>事件是否已结束（结束了就不给槽位投放、不让点奖励/结束）。</summary>
        bool IsFinished { get; }

        /// <summary>图纸 id → 图纸（走 IEventRegistry.LookupCard）。</summary>
        CardData ResolveCard(string cardDataId);

        /// <summary>这个槽位上玩家暂存了哪张牌（UI 侧，提交前引擎不知道）。</summary>
        bool TryGetStaged(int slotIndex, out CardInstance card);

        /// <summary>点了槽位里暂存的牌 ⇒ 取回。</summary>
        void OnSlotClicked(int slotIndex);

        /// <summary>手牌被拖进槽位。</summary>
        void OnSlotDrop(int slotIndex, HandCardView view);

        /// <summary>点了某张奖励牌。</summary>
        void OnClaimReward(string cardDataId);

        /// <summary>点了链尾的「结束」。</summary>
        void OnEndClicked();
    }

    internal sealed class EventTableRenderer
    {
        private readonly Transform _root;
        private readonly IEventTableHost _host;

        private readonly Dictionary<string, RectTransform> _cards = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, RectTransform> _arrows = new Dictionary<string, RectTransform>();
        private readonly HashSet<string> _usedCards = new HashSet<string>();
        private readonly HashSet<string> _usedArrows = new HashSet<string>();
        private readonly List<GameObject> _transient = new List<GameObject>();

        public EventTableRenderer(Transform root, IEventTableHost host)
        {
            _root = root;
            _host = host;
        }

        /// <summary>现在画着多少个节点（验收时看它 &gt; 0）。</summary>
        public int SpawnedCount => _cards.Count + _arrows.Count + _transient.Count;

        /// <summary>全部推倒重来（换事件时用）。</summary>
        public void ClearAll()
        {
            foreach (var pair in _cards) DestroyObj(pair.Value);
            foreach (var pair in _arrows) DestroyObj(pair.Value);
            _cards.Clear();
            _arrows.Clear();
            ClearTransient();
        }

        // ---------------------------------------------------------------------
        //  主入口
        // ---------------------------------------------------------------------

        /// <param name="history">走过的步。</param>
        /// <param name="slots">当前节点的槽位。</param>
        /// <param name="edges">当前节点的出边。</param>
        /// <param name="status">事件状态。</param>
        /// <param name="showNext">是否允许"剧透"下一跳（= 回应已锁定）。</param>
        /// <param name="isChainEnd">是不是链尾（由引擎算，别自己拿 edges.Count 判）。</param>
        /// <param name="snap">快照（拿 OfferedRewards）。</param>
        /// <param name="layout">已经 Ensure 好的坐标。</param>
        public void Render(IReadOnlyList<EventStep> history, IReadOnlyList<EventSlotView> slots,
                           IReadOnlyList<EventEdgeView> edges, EventStatus status,
                           bool showNext, bool isChainEnd,
                           IEventSnapshot snap, EventTableLayout layout)
        {
            EventTableMetrics m = _host.Metrics;
            EventTableStyle s = _host.Style;

            _usedCards.Clear();
            _usedArrows.Clear();
            ClearTransient();

            int last = history != null ? history.Count - 1 : -1;

            // ① 走过的路（含当前节点）
            for (int i = 0; i <= last; i++)
            {
                EventStep step = history[i];
                EventTableStepLayout l = layout.Steps[i];
                bool isCurrent = i == last;

                DrawCard($"step:{i}", step.Card, step.NodeId, l.CardX, 0f, m.CardSize,
                         isCurrent ? s.CardColor : s.CardColorPast);

                if (isCurrent)
                {
                    if (l.HasSlots) DrawCurrentSlots(i, slots, l, m, s);
                }
                else
                {
                    // 走过的步：玩家当时出的牌画在**槽位原来的位置**（东西不许挪）
                    DrawPlayedCards(i, step, l, m, s);

                    if (layout.Steps.TryGetValue(i + 1, out EventTableStepLayout next))
                        DrawArrow($"arrow:{i}", l.ContentRight, next.CardX, 0f, step.TakenEdgeLabel, s.EdgeLit);
                }
            }

            // ② 右侧那块：结束标记 / 奖励 / 下一跳
            //   ★ 系统发事件、还在等回应时**不剧透后续路径**（引擎语义：ResponseLocked 之后箭头才亮）
            float rightX = layout.CursorX;
            EventTableStepLayout cur = last >= 0 && layout.Steps.TryGetValue(last, out EventTableStepLayout c) ? c : null;

            bool hasEdges = edges != null && edges.Count > 0;

            if (status == EventStatus.RewardsOffered)
            {
                DrawTrunk(cur, rightX, s);
                // 奖励区（箭头之上，不占 y = 0 那条线）
                DrawRewards(snap, rightX, 26f + m.CardSize.y * 0.5f, m, s);
            }
            else if (isChainEnd)
            {
                DrawTrunk(cur, rightX, s);
                DrawEndMark(rightX, s);
            }
            else if (showNext && hasEdges)
            {
                DrawTrunk(cur, rightX, s);
                for (int i = 0; i < edges.Count; i++)
                {
                    float y = EventTableLayout.StackY(i, edges.Count, m.SlotSize.y + m.RowGap);
                    EventEdgeView edge = edges[i];
                    DrawArrow($"edge:{i}", rightX, rightX + m.Gap, y, edge.Label,
                              edge.Available ? s.EdgeLit : s.EdgeDim);
                    DrawCard($"edgecard:{i}", edge.ToCard, edge.ToNodeId, rightX + m.Gap, y, m.CardSize,
                             edge.Available ? s.CardColorPast : s.GhostColor);
                }
            }
            // else：等待回应 + 有出边 ⇒ 什么都不画（不剧透）

            // ③ 清掉这趟没用到的可复用元素
            SweepPool(_cards, _usedCards);
            SweepPool(_arrows, _usedArrows);
        }

        // ---------------------------------------------------------------------
        //  走过的步
        // ---------------------------------------------------------------------

        private void DrawCurrentSlots(int index, IReadOnlyList<EventSlotView> slots,
                                      EventTableStepLayout l, in EventTableMetrics m, in EventTableStyle s)
        {
            for (int k = 0; k < slots.Count; k++)
            {
                EventSlotView slot = slots[k];
                float y = l.SlotY.TryGetValue(slot.Index, out float sy) ? sy : 0f;

                DrawArrow($"slotarrow:{index}:{slot.Index}", l.CardX + m.CardSize.x, l.SlotsX, y, null, s.EdgeDim);
                DrawSlot(slot, l.SlotsX, y, m, s);
            }
        }

        /// <summary>把某一步玩家出过的牌画出来；连着「事件牌 → 这张牌」的箭头一起补上。</summary>
        private void DrawPlayedCards(int index, EventStep step, EventTableStepLayout l,
                                     in EventTableMetrics m, in EventTableStyle s)
        {
            if (step.Placements == null || step.Placements.Count == 0) return;

            // ★ 待回应时是「牌 → 虚线槽位」，出牌后槽位变成牌 —— 箭头不能因此消失
            float fromX = l.CardX + m.CardSize.x;

            for (int p = 0; p < step.Placements.Count; p++)
            {
                EventSlotPlacement placement = step.Placements[p];
                CardData played = _host.ResolveCard(placement.CardDataId);

                if (l.HasSlots && l.SlotY.TryGetValue(placement.SlotIndex, out float y))
                {
                    DrawArrow($"playarrow:{index}:{placement.SlotIndex}", fromX, l.SlotsX, y, null, s.EdgeDim);
                    DrawCard($"play:{index}:{placement.SlotIndex}", played, placement.CardDataId,
                             l.SlotsX, y, m.SlotSize, s.PlayedColor);
                }
                else if (p < l.FallbackX.Count)
                {
                    DrawArrow($"playarrow:{index}:{p}", fromX, l.FallbackX[p], 0f, null, s.EdgeDim);
                    DrawCard($"play:{index}:{p}", played, placement.CardDataId,
                             l.FallbackX[p], 0f, m.SmallSize, s.PlayedColor);
                    fromX = l.FallbackX[p] + m.SmallSize.x;
                }
            }
        }

        // ---------------------------------------------------------------------
        //  槽位（每趟重建：带投放区 + 呼吸闪烁 + 可点取回）
        // ---------------------------------------------------------------------

        private void DrawSlot(EventSlotView slot, float x, float y, in EventTableMetrics m, in EventTableStyle s)
        {
            int slotIndex = slot.Index;

            bool hasStaged = _host.TryGetStaged(slotIndex, out CardInstance stagedCard) && stagedCard != null;
            bool engineFilled = !hasStaged && !string.IsNullOrEmpty(slot.FilledCardDataId);
            bool filled = hasStaged || engineFilled;

            var rt = NewTransient("Slot", m.SlotSize, x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            // ★ 先把底色存成局部变量：HandCardDropZone.Awake 会把 Image 刷成它自己的
            //   序列化默认色（蓝色），之后再用 bg.color 取就是蓝的了。
            Color baseColor = filled ? s.PlayedColor : s.SlotColor;
            bg.color = baseColor;
            bg.raycastTarget = true;                       // 要吃投放 / 点击

            if (filled)
            {
                string name = hasStaged
                    ? (stagedCard.Data != null && !string.IsNullOrEmpty(stagedCard.Data.DisplayName)
                        ? stagedCard.Data.DisplayName
                        : stagedCard.Data != null ? stagedCard.Data.Id : "已放牌")
                    : CardTitle(_host.ResolveCard(slot.FilledCardDataId), slot.FilledCardDataId);

                EventCardVisual.EnsureOverlayText(rt, "Label", name, 18, s.InkColor, TextAnchor.UpperLeft,
                                                  new Vector2(8f, 0f), new Vector2(-8f, -8f));

                if (hasStaged && !_host.IsFinished)
                {
                    EventCardVisual.EnsureOverlayText(rt, "Hint", "点一下取回", 14, EventCardVisual.WithAlpha(s.InkColor, 0.7f),
                                                      TextAnchor.LowerLeft, new Vector2(8f, 8f), new Vector2(-8f, -44f));

                    var btn = rt.gameObject.AddComponent<Button>();
                    btn.targetGraphic = bg;
                    int captured = slotIndex;
                    btn.onClick.AddListener(() => _host.OnSlotClicked(captured));
                }
                else
                {
                    // 已经交给引擎了 ⇒ 不能再取回
                    EventCardVisual.EnsureOverlayText(rt, "Hint", "已出牌", 14, EventCardVisual.WithAlpha(s.InkColor, 0.7f),
                                                      TextAnchor.LowerLeft, new Vector2(8f, 8f), new Vector2(-8f, -44f));
                }
            }
            else
            {
                EventCardVisual.EnsureOverlayText(rt, "Label", string.IsNullOrEmpty(slot.Label) ? "回应" : slot.Label,
                                                  18, s.LabelColor, TextAnchor.UpperLeft,
                                                  new Vector2(8f, 0f), new Vector2(-8f, -8f));
                EventCardVisual.EnsureOverlayText(rt, "Hint",
                                                  slot.Optional ? "（可选）拖一张牌进来" : "（必需）拖一张牌进来",
                                                  14, EventCardVisual.WithAlpha(s.LabelColor, 0.75f),
                                                  TextAnchor.LowerLeft, new Vector2(8f, 8f), new Vector2(-8f, -44f));
            }

            // ---- 投放：★ 复用现成的 HandCardDropZone（Custom），不再自己写一套 IDropHandler ----
            if (!_host.IsFinished && !engineFilled)
            {
                var zone = rt.gameObject.AddComponent<HandCardDropZone>();
                zone.Configure(HandCardDropAction.Custom, baseColor, s.SlotHoverColor);

                int captured = slotIndex;
                zone.DropRequested += (view, action, _) =>
                {
                    if (action != HandCardDropAction.Custom || view == null) return;
                    _host.OnSlotDrop(captured, view);
                };
            }

            // 未填时呼吸闪烁；填了就停（放在最后，Capture 到的是最终底色）
            rt.gameObject.AddComponent<EventTableSlotPulse>().Configure(bg, filled);
        }

        // ---------------------------------------------------------------------
        //  奖励 / 结束
        // ---------------------------------------------------------------------

        private void DrawRewards(IEventSnapshot snap, float x, float y, in EventTableMetrics m, in EventTableStyle s)
        {
            IReadOnlyList<CardData> rewards = snap != null ? snap.OfferedRewards : null;
            if (rewards == null || rewards.Count == 0)
            {
                DrawLabel("奖励阶段，但 OfferedRewards 是空的", x, y);
                return;
            }

            // ★ 奖励在**主干箭头之上**（设计 2.2 的 reward 区），不占 y = 0 那条线
            DrawLabel("三选一：点一张领取", x, y + m.CardSize.y * 0.5f + 14f);

            for (int i = 0; i < rewards.Count; i++)
            {
                CardData reward = rewards[i];
                var rt = NewTransient("Reward", m.CardSize, x + i * (m.CardSize.x + 24f), y);
                Image bg = EventCardVisual.DrawCard(rt, CardTitle(reward),
                                                    reward != null ? reward.Description : null,
                                                    s.RewardColor, s.InkColor, true);

                if (_host.IsFinished) continue;

                string id = reward != null ? reward.Id : null;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => _host.OnClaimReward(id));
            }
        }

        private void DrawEndMark(float x, in EventTableStyle s)
        {
            var rt = NewTransient("EndMark", new Vector2(160f, 56f), x, 0f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = _host.IsFinished ? EventCardVisual.WithAlpha(s.EndColor, 0.45f) : s.EndColor;
            bg.raycastTarget = true;

            var labelRt = EventCardVisual.Child(rt, "Label", Vector2.zero, Vector2.zero);
            EventCardVisual.FullStretch(labelRt);
            EventCardVisual.AttachText(labelRt, "结束", 22, Color.white, TextAnchor.MiddleCenter);

            if (_host.IsFinished) return;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => _host.OnEndClicked());
        }

        private void DrawTrunk(EventTableStepLayout cur, float rightX, in EventTableStyle s)
        {
            if (cur == null) return;
            if (rightX <= cur.ContentRight + 8f) return;
            DrawArrow("trunk", cur.ContentRight, rightX, 0f, null, s.EdgeDim);
        }

        private void DrawLabel(string text, float x, float y)
        {
            var rt = NewTransient("Label", new Vector2(Mathf.Max(220f, text.Length * 18f), 28f), x, y);
            EventCardVisual.AttachText(rt, text, 16, _host.Style.LabelColor, TextAnchor.MiddleLeft);
        }

        // ---------------------------------------------------------------------
        //  可复用元素：卡牌 / 箭头
        // ---------------------------------------------------------------------

        private void DrawCard(string key, CardData data, string fallbackId, float x, float y, Vector2 size, Color color)
        {
            _usedCards.Add(key);

            if (!_cards.TryGetValue(key, out RectTransform rt) || rt == null)
            {
                rt = EventCardVisual.NewRect(_root, "Card", size, x, y);
                _cards[key] = rt;
            }

            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = size;

            EventTableStyle s = _host.Style;
            EventCardVisual.DrawCard(rt, CardTitle(data, fallbackId),
                                     data != null ? data.Description : null,
                                     color, s.InkColor, false);
        }

        private void DrawArrow(string key, float x0, float x1, float y, string label, Color color)
        {
            _usedArrows.Add(key);

            if (!_arrows.TryGetValue(key, out RectTransform rt) || rt == null)
            {
                rt = EventCardVisual.NewRect(_root, "Arrow", new Vector2(3f, 3f), x0, y);
                _arrows[key] = rt;

                var imgNew = rt.gameObject.AddComponent<Image>();
                imgNew.raycastTarget = false;
            }

            rt.anchoredPosition = new Vector2(x0, y);
            rt.sizeDelta = new Vector2(Mathf.Max(8f, x1 - x0), 3f);

            var img = rt.GetComponent<Image>();
            if (img != null) img.color = color;

            if (!string.IsNullOrEmpty(label))
            {
                EventCardVisual.EnsureText(rt, "Label", label, 14, _host.Style.LabelColor, TextAnchor.LowerCenter,
                                           new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                                           new Vector2(0f, 4f), new Vector2(0f, 34f));
            }
            else
            {
                EventCardVisual.HideChild(rt, "Label");
            }
        }

        // ---------------------------------------------------------------------
        //  池维护
        // ---------------------------------------------------------------------

        private RectTransform NewTransient(string name, Vector2 size, float x, float y)
        {
            var rt = EventCardVisual.NewRect(_root, name, size, x, y);
            _transient.Add(rt.gameObject);
            return rt;
        }

        private void ClearTransient()
        {
            for (int i = 0; i < _transient.Count; i++) DestroyObj(_transient[i]);
            _transient.Clear();
        }

        private static void SweepPool(Dictionary<string, RectTransform> pool, HashSet<string> used)
        {
            if (pool.Count == used.Count) return;    // 快路径：没有多余的

            var dead = new List<string>();
            foreach (var pair in pool)
            {
                if (!used.Contains(pair.Key)) dead.Add(pair.Key);
            }

            for (int i = 0; i < dead.Count; i++)
            {
                if (pool.TryGetValue(dead[i], out RectTransform rt)) DestroyObj(rt);
                pool.Remove(dead[i]);
            }
        }

        private static void DestroyObj(Object obj)
        {
            if (obj == null) return;

            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static string CardTitle(CardData card, string fallbackId = null)
        {
            if (card != null && !string.IsNullOrEmpty(card.DisplayName)) return card.DisplayName;
            if (!string.IsNullOrEmpty(fallbackId)) return fallbackId;
            return "（空节点）";
        }
    }
}
