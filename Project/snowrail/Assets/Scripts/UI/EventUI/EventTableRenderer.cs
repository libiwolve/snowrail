// =============================================================================
//  EventTableRenderer.cs —— 把小牌桌的坐标画成 GameObject
//  归属：UI（表现层）。由 EventTableView 持有（不是 MonoBehaviour）。
//
//  ★ 每次 Render 清空重画。为什么够用：
//    坐标已经是"只增不改"的（EventTableLayout），所以重建出来的东西位置完全一样，
//    视觉上不会跳；节点最多十几个，重建比维护一套复用表便宜得多。
//
//  ★ 它不碰 IEventRegistry：卡牌图纸、暂存状态、是否已结束，全部从 EventTableView 读。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;      // HandCardDropZone / HandCardDropAction / HandCardView
using Snowrail.Core;       // CardData
using Snowrail.Events;     // EventSlotPlacement / EventStatus
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    internal sealed class EventTableRenderer
    {
        private readonly EventTableView _view;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        public EventTableRenderer(EventTableView view) => _view = view;

        public int SpawnedCount => _spawned.Count;

        public void Clear()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                GameObject go = _spawned[i];
                if (go == null) continue;
                if (Application.isPlaying) Object.Destroy(go);
                else Object.DestroyImmediate(go);
            }
            _spawned.Clear();
        }

        // ---------------------------------------------------------------------
        //  主入口
        // ---------------------------------------------------------------------

        /// <param name="showNext">是否允许"剧透"下一跳（= 回应已锁定）。</param>
        /// <param name="isChainEnd">是不是链尾（由引擎算，别自己拿 edges.Count 判）。</param>
        public void Render(IReadOnlyList<StoryStep> history, IReadOnlyList<StorySlotView> slots,
                           IReadOnlyList<StoryExitView> edges, EventStatus status,
                           bool showNext, bool isChainEnd, IEventSnapshot snap,
                           IReadOnlyList<StoryOfferView> offers, IReadOnlyList<string> picked,
                           EventTableLayout layout)
        {
            Clear();

            int last = history != null ? history.Count - 1 : -1;

            // ① 走过的路（含当前节点）
            for (int i = 0; i <= last; i++)
            {
                StoryStep step = history[i];
                EventTableStepLayout l = layout.Steps[i];
                bool isCurrent = i == last;

                Card(_view.ResolveCard(step.CardId), step.CardId, l.CardX, 0f, _view.CardSize,
                     isCurrent ? _view.CardColor : _view.CardColorPast);

                if (isCurrent)
                {
                    if (l.HasSlots) DrawCurrentSlots(slots, l);
                }
                else
                {
                    // 走过的步：玩家当时出的牌画在**槽位原来的位置**（东西不许挪）
                    DrawPlayedCards(step, l);

                    if (layout.Steps.TryGetValue(i + 1, out EventTableStepLayout next))
                        Arrow(l.ContentRight, next.CardX, 0f, step.TakenExitLabel, _view.EdgeLit);
                }
            }

            // ② 右侧那块：结束标记 / 奖励 / 下一跳
            //   ★ 系统发事件、还在等回应时**不剧透后续路径**（引擎语义：ResponseLocked 之后箭头才亮）
            float rightX = layout.CursorX;
            EventTableStepLayout cur = last >= 0 ? layout.Steps[last] : null;
            bool hasEdges = edges != null && edges.Count > 0;

            if (offers != null && offers.Count > 0 && !showNext)
            {
                // 结算模块：还没提交 ⇒ 画栅（提交后 showNext 为真，走下面的出口/结束分支）
                Trunk(cur, rightX);
                DrawSettlement(offers, picked, rightX);
            }
            else if (isChainEnd)
            {
                Trunk(cur, rightX);
                DrawEndMark(rightX);
            }
            else if (showNext && hasEdges)
            {
                Trunk(cur, rightX);
                for (int i = 0; i < edges.Count; i++)
                {
                    StoryExitView edge = edges[i];
                    float y = EventTableLayout.StackY(i, edges.Count, _view.SlotSize.y + _view.RowGap);

                    Arrow(rightX, rightX + _view.Gap, y, edge.Label,
                          edge.Available ? _view.EdgeLit : _view.EdgeDim);
                    Card(_view.ResolveCard(edge.ToCardId), edge.ToCardId ?? edge.ToModuleId.ToString(),
                         rightX + _view.Gap, y, _view.CardSize,
                         edge.Available ? _view.CardColorPast : _view.GhostColor);
                }
            }
            // else：等待回应 + 有出边 ⇒ 什么都不画（不剧透）
        }

        // ---------------------------------------------------------------------
        //  走过的步
        // ---------------------------------------------------------------------

        private void DrawCurrentSlots(IReadOnlyList<StorySlotView> slots, EventTableStepLayout l)
        {
            for (int k = 0; k < slots.Count; k++)
            {
                StorySlotView slot = slots[k];
                float y = l.SlotY.TryGetValue(slot.Index, out float sy) ? sy : 0f;

                Arrow(l.CardX + _view.CardSize.x, l.SlotsX, y, null, _view.EdgeDim);
                Slot(slot, l.SlotsX, y);
            }
        }

        /// <summary>把某一步玩家出过的牌画出来，连「事件牌 → 这张牌」的箭头一起补上。</summary>
        private void DrawPlayedCards(StoryStep step, EventTableStepLayout l)
        {
            if (step.Placements == null || step.Placements.Count == 0) return;

            float fromX = l.CardX + _view.CardSize.x;

            for (int p = 0; p < step.Placements.Count; p++)
            {
                EventSlotPlacement placement = step.Placements[p];
                CardData played = _view.ResolveCard(placement.CardDataId);

                if (l.HasSlots && l.SlotY.TryGetValue(placement.SlotIndex, out float y))
                {
                    Arrow(fromX, l.SlotsX, y, null, _view.EdgeDim);
                    Card(played, placement.CardDataId, l.SlotsX, y, _view.SlotSize, _view.PlayedColor);
                }
                else if (p < l.FallbackX.Count)
                {
                    Arrow(fromX, l.FallbackX[p], 0f, null, _view.EdgeDim);
                    Card(played, placement.CardDataId, l.FallbackX[p], 0f, _view.SmallSize, _view.PlayedColor);
                    fromX = l.FallbackX[p] + _view.SmallSize.x;
                }
            }
        }

        // ---------------------------------------------------------------------
        //  槽位
        // ---------------------------------------------------------------------

        private void Slot(StorySlotView slot, float x, float y)
        {
            int slotIndex = slot.Index;
            CardInstance staged = _view.StagedOf(slotIndex);
            CardData engineFilled = staged == null ? _view.ResolveCard(slot.FilledCardDataId) : null;
            bool filled = staged != null || !string.IsNullOrEmpty(slot.FilledCardDataId);

            Color baseColor = filled ? _view.PlayedColor : _view.SlotColor;
            var rt = NewRect("Slot", _view.SlotSize, x, y);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = baseColor;
            bg.raycastTarget = true;                       // 要吃投放 / 点击

            string text, hint;
            if (filled)
            {
                text = staged != null ? CardTitle(staged) : CardTitle(engineFilled, slot.FilledCardDataId);
                hint = staged != null && !_view.IsFinished ? "点一下取回" : "已出牌";
            }
            else
            {
                text = string.IsNullOrEmpty(slot.Label) ? "回应" : slot.Label;
                hint = slot.Optional ? "（可选）拖一张牌进来" : "（必需）拖一张牌进来";
            }

            Color ink = filled ? _view.InkColor : _view.LabelColor;
            EventCardVisual.Label(
                EventCardVisual.Child(rt, "Label", new Vector2(8f, 0f), new Vector2(-8f, -8f)),
                text, 18, ink, TextAnchor.UpperLeft);
            EventCardVisual.Label(
                EventCardVisual.Child(rt, "Hint", new Vector2(8f, 8f), new Vector2(-8f, -44f)),
                hint, 14, EventCardVisual.WithAlpha(ink, 0.72f), TextAnchor.LowerLeft);

            // 点一下取回
            if (staged != null && !_view.IsFinished)
            {
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                int captured = slotIndex;
                btn.onClick.AddListener(() => _view.ClearStaged(captured));
            }

            // 投放：★ 复用现成的 HandCardDropZone（Custom），不再自己写一套 IDropHandler
            //   ★ baseColor 要先存下来：HandCardDropZone.Awake 会把 Image 刷成它自己的默认色
            if (!_view.IsFinished && !filled)
            {
                var zone = rt.gameObject.AddComponent<HandCardDropZone>();
                zone.Configure(HandCardDropAction.Custom, baseColor, _view.SlotHoverColor);

                int captured = slotIndex;
                zone.DropRequested += (view, action, _) =>
                {
                    if (action != HandCardDropAction.Custom || view == null) return;
                    _view.StageCard(captured, view.Card);
                };
            }

            // 未填时呼吸闪烁（放最后：Capture 到的是最终底色）
            rt.gameObject.AddComponent<EventTableSlotPulse>().Configure(bg, filled);
        }

        // ---------------------------------------------------------------------
        //  奖励 / 结束
        // ---------------------------------------------------------------------

        /// <summary>
        /// 画结算栅：一栅一行（标题 + 候选牌横排），点牌 = 选中/取消。
        /// ★ 只拿卡牌 id，贴图/模型由 UI 自己 <c>ResolveCard(id)</c> 找（设计 §4.6）。
        /// </summary>
        private void DrawSettlement(IReadOnlyList<StoryOfferView> offers, IReadOnlyList<string> picked, float x)
        {
            const float BlockGap = 72f;
            float blockTop = 26f + _view.CardSize.y * 0.5f;

            for (int o = 0; o < offers.Count; o++)
            {
                StoryOfferView offer = offers[o];
                string[] ids = offer.CardIds != null ? offer.CardIds : System.Array.Empty<string>();
                if (ids.Length == 0) continue;

                bool penalty = offer.Kind == SettlementKind.Penalty;
                string range = offer.MinPick == offer.MaxPick
                    ? $"选 {offer.MinPick} 张"
                    : $"选 {offer.MinPick}~{offer.MaxPick} 张";
                string header = (penalty ? "惩罚" : "奖励") + " · " + range +
                                (offer.MinPick == 0 ? "（可以不选）" : string.Empty);
                Label(header, x, blockTop);

                float cardY = blockTop - 44f - _view.CardSize.y * 0.5f;

                for (int c = 0; c < ids.Length; c++)
                {
                    string id = ids[c];
                    bool isPicked = ContainsId(picked, id);
                    float cardX = x + c * (_view.CardSize.x + 16f);

                    // ★ 只传 id：图纸自己去索引里拿（找不到就画 id 当标题）
                    CardData data = _view.ResolveCard(id);

                    var rt = NewRect("OfferCard", _view.CardSize, cardX, cardY);
                    Color baseColor = isPicked ? _view.SlotHoverColor
                                              : penalty ? _view.GhostColor : _view.CardColorPast;
                    Image bg = EventCardVisual.Card(rt, CardTitle(data, id),
                                                    data != null ? data.Description : null,
                                                    baseColor, _view.InkColor, true);

                    if (isPicked) Label("已选", cardX, cardY + _view.CardSize.y * 0.5f + 12f);

                    if (_view.IsFinished) continue;

                    var btn = rt.gameObject.AddComponent<Button>();
                    btn.targetGraphic = bg;
                    string captured = id;
                    btn.onClick.AddListener(() => _view.TogglePick(captured));
                }

                blockTop -= _view.CardSize.y + BlockGap;
            }
        }

        private static bool ContainsId(IReadOnlyList<string> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], id, System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void DrawEndMark(float x)
        {
            var rt = NewRect("EndMark", new Vector2(160f, 56f), x, 0f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = _view.IsFinished ? EventCardVisual.WithAlpha(_view.EndColor, 0.45f) : _view.EndColor;
            bg.raycastTarget = true;

            var labelRt = EventCardVisual.Child(rt, "Label", Vector2.zero, Vector2.zero);
            EventCardVisual.Label(labelRt, "结束", 22, Color.white, TextAnchor.MiddleCenter);

            if (_view.IsFinished) return;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(_view.FinishEvent);
        }

        private void Trunk(EventTableStepLayout cur, float rightX)
        {
            if (cur == null || rightX <= cur.ContentRight + 8f) return;
            Arrow(cur.ContentRight, rightX, 0f, null, _view.EdgeDim);
        }

        // ---------------------------------------------------------------------
        //  零件
        // ---------------------------------------------------------------------

        private void Card(CardData data, string fallbackId, float x, float y, Vector2 size, Color color)
        {
            var rt = NewRect("Card", size, x, y);
            EventCardVisual.Card(rt, CardTitle(data, fallbackId), data != null ? data.Description : null,
                                 color, _view.InkColor, false);
        }

        private void Arrow(float x0, float x1, float y, string label, Color color)
        {
            var rt = NewRect("Arrow", new Vector2(Mathf.Max(8f, x1 - x0), 3f), x0, y);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            if (string.IsNullOrEmpty(label)) return;

            var labelRt = EventCardVisual.Child(rt, "Label", Vector2.zero, Vector2.zero);
            labelRt.anchorMin = new Vector2(0f, 0.5f);
            labelRt.anchorMax = new Vector2(1f, 0.5f);
            labelRt.offsetMin = new Vector2(0f, 4f);
            labelRt.offsetMax = new Vector2(0f, 34f);
            EventCardVisual.Label(labelRt, label, 14, _view.LabelColor, TextAnchor.LowerCenter);
        }

        private void Label(string text, float x, float y)
        {
            var rt = NewRect("Label", new Vector2(Mathf.Max(220f, text.Length * 18f), 28f), x, y);
            EventCardVisual.Label(rt, text, 16, _view.LabelColor, TextAnchor.MiddleLeft);
        }

        private RectTransform NewRect(string name, Vector2 size, float x, float y)
        {
            var rt = EventCardVisual.NewRect(_view.transform, name, size, x, y);
            _spawned.Add(rt.gameObject);
            return rt;
        }

        private static string CardTitle(CardInstance card)
        {
            if (card.Data == null) return "已放牌";
            return string.IsNullOrEmpty(card.Data.DisplayName) ? card.Data.Id : card.Data.DisplayName;
        }

        private static string CardTitle(CardData card, string fallbackId)
        {
            if (card != null && !string.IsNullOrEmpty(card.DisplayName)) return card.DisplayName;
            return string.IsNullOrEmpty(fallbackId) ? "（空节点）" : fallbackId;
        }
    }
}
