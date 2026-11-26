// =============================================================================
//  EventTableLayout.cs —— 小牌桌的坐标引擎
//  归属：UI（表现层）。所有纯数值逻辑都在这里，不碰 UI 组件。
//
//  ★ 唯一不变量：**只增不改**。
//    history 只会在尾部追加 ⇒ 每一步的坐标一次算定、永不重算，
//    CursorX 单调递增，新内容只往右接。玩家不会看到"左边的图突然挪位"。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Events;      // StoryStep / StorySlotView（命名空间已并回）
using UnityEngine;

namespace Snowrail.UI
{
    /// <summary>一步在牌桌上占的位置。**分配一次，之后永不改变。**</summary>
    public sealed class EventTableStepLayout
    {
        /// <summary>这一步停的模块 id。用来发现 history 被清空/回溯（见 <see cref="EventTableLayout.IsConsistentWith"/>）。</summary>
        public string ModuleId;

        /// <summary>事件牌左边缘。</summary>
        public float CardX;

        /// <summary>这一步有没有事件牌（demand / settlement 模块没有）。</summary>
        public bool HasCard;

        /// <summary>事件牌右边缘；没牌就等于 <see cref="CardX"/>。</summary>
        public float CardRight;

        /// <summary>槽位 / 出牌区左边缘（<see cref="HasSlots"/> 为假时无意义）。</summary>
        public float SlotsX;

        /// <summary>这一步内容的最右边缘（离开这一步的箭头从这里出发）。</summary>
        public float ContentRight;

        public bool HasSlots;
        public bool HasContainer;

        /// <summary>槽位号 → y（开槽一次就定死）。</summary>
        public readonly Dictionary<int, float> SlotY = new Dictionary<int, float>();

        /// <summary>没有赶上"当前步"的老步骤：出过的牌只能按横向小牌排的位置。</summary>
        public readonly List<float> FallbackX = new List<float>();

        /// <summary>这一步是"纯箭头"（结算步）：内容就是一根箭头，没有实体方框。</summary>
        public bool ArrowOnly;

        /// <summary>箭头长度（结算步专用，由 <see cref="EventTableLayout.Ensure"/> 一次算定）。</summary>
        public float ArrowLength;
    }

    /// <summary>把 <c>StoryGraphView.History</c> 铺成坐标。尺寸直接读 <see cref="EventTableView"/> 的 Inspector 字段。</summary>
    public sealed class EventTableLayout
    {
        /// <summary>history 下标 → 那一步的布局。</summary>
        public readonly Dictionary<int, EventTableStepLayout> Steps = new Dictionary<int, EventTableStepLayout>();

        /// <summary>已经占到的最右边缘（单调递增）。右侧新内容从这里开始。</summary>
        public float CursorX;

        public void Reset(float leftMargin)
        {
            Steps.Clear();
            CursorX = leftMargin;
        }

        // ---------------------------------------------------------------------
        //  结算候选的几何（★ 布局和渲染共用这一份，别各写一套）
        // ---------------------------------------------------------------------

        /// <summary>相邻候选的重叠比例（步进 = 卡宽 × (1-这个值)）。</summary>
        public const float CardOverlap = 0.55f;

        /// <summary>栏与栏之间的额外间隔。</summary>
        public const float GroupGap = 16f;

        /// <summary>卡片内边缘到箭头线的空隙。</summary>
        public const float ArrowGap = 10f;

        /// <summary>选中时向外侧（远离箭头）滑出的距离。</summary>
        public const float SlideOut = 24f;

        /// <summary>栏标题中心到卡片外边缘。</summary>
        public const float HeaderGap = 26f;

        /// <summary>相邻候选的横向步进。★ 正好也是命中条的宽度（见渲染层）。</summary>
        public static float StepX(float cardWidth) => Mathf.Max(1f, cardWidth * (1f - CardOverlap));

        /// <summary>一行候选占的宽度（count 张、分成 groups 栏）。</summary>
        public static float RowWidth(int count, int groups, float cardWidth)
        {
            if (count <= 0) return 0f;

            int g = Mathf.Max(1, groups);
            return cardWidth + (count - 1) * StepX(cardWidth) + (g - 1) * GroupGap;
        }

        /// <summary>结算箭头该多长：上下两排取宽者，至少留一个 Gap。</summary>
        public static float ArrowLength(int up, int upGroups, int down, int downGroups,
                                        float cardWidth, float minGap)
        {
            return Mathf.Max(minGap, Mathf.Max(RowWidth(up, upGroups, cardWidth),
                                              RowWidth(down, downGroups, cardWidth)));
        }

        /// <summary>一行的统计：多少张 + 分成多少栏。</summary>
        public struct RowCount
        {
            public int Count;
            public int Groups;
        }

        /// <summary>把 offers 按"奖励在上 / 惩罚在下"数成两行。</summary>
        public static void CountOfferRows(IReadOnlyList<StoryOfferView> offers,
                                          out RowCount up, out RowCount down)
        {
            up = default;
            down = default;
            if (offers == null) return;

            for (int o = 0; o < offers.Count; o++)
            {
                StoryOfferView offer = offers[o];
                int n = offer.CardIds != null ? offer.CardIds.Length : 0;
                if (n == 0) continue;

                if (offer.Kind == SettlementKind.Penalty) { down.Count += n; down.Groups++; }
                else { up.Count += n; up.Groups++; }
            }
        }

        /// <summary>把某一步“留在桌上的候选”按上下两排数出来（已翻篇的结算步用）。</summary>
        public static void CountSettledRows(EventSystem.TableCards table, int stepIndex,
                                           out RowCount up, out RowCount down)
        {
            up = default;
            down = default;

            if (table == null) return;
            if (!table.Settled.TryGetValue(stepIndex, out List<EventSystem.TableCards.OfferRecord> list) ||
                list == null || list.Count == 0) return;

            // 记录是按栏顺序追加的 ⇒ "栏号变了就是新的一栏"
            int upLast = int.MinValue, downLast = int.MinValue;
            for (int i = 0; i < list.Count; i++)
            {
                EventSystem.TableCards.OfferRecord rec = list[i];
                if (rec.Kind == SettlementKind.Penalty)
                {
                    down.Count++;
                    if (rec.OfferIndex != downLast) { down.Groups++; downLast = rec.OfferIndex; }
                }
                else
                {
                    up.Count++;
                    if (rec.OfferIndex != upLast) { up.Groups++; upLast = rec.OfferIndex; }
                }
            }
        }

        /// <summary>补齐 history 里每一步的坐标。**已有的键直接跳过。**</summary>
        public void Ensure(IReadOnlyList<StoryStep> history, IReadOnlyList<StorySlotView> slots,
                           IReadOnlyList<StoryOfferView> offers, EventSystem.TableCards table,
                           EventTableView owner)
        {
            if (history == null || history.Count == 0) return;

            // ★ 防御：缓存依赖"history[i] 永远指同一步"。模型侧存在 history 被清空/回溯的路径，
            //   一旦发生而 instanceId 没变，残留的旧坐标会把新的一步画到老位置且永不自愈。
            if (Steps.Count == 0 || !IsConsistentWith(history)) Reset(owner.LeftMargin);

            for (int i = 0; i < history.Count; i++)
            {
                if (Steps.ContainsKey(i)) continue;

                var layout = new EventTableStepLayout
                {
                    ModuleId = history[i] != null ? history[i].ModuleId : null,
                    CardX = CursorX
                };

                // ★ 没卡牌的模块（demand / settlement）不占卡位：槽位直接顶到卡位上
                layout.HasCard = history[i] != null && !string.IsNullOrEmpty(history[i].CardId);
                layout.CardRight = layout.HasCard ? layout.CardX + owner.CardSize.x : layout.CardX;

                // 只有"当前步"（最后一个）拿得到槽位快照 ⇒ 槽位区在这一刻一次性预留
                bool isCurrent = i == history.Count - 1;

                // ★ 结算步：没有实体方框，内容就是那根箭头 ⇒ 宽度在这里一次性预留。
                //   用 StoryStep.Kind 判，当前步和已翻篇的步都认得。
                var container = owner.ResolveCard(history[i]?.CardId)?.Container;
                if (container && container.IsStationary)
                {
                    layout.HasContainer = true;
                    layout.SlotsX = layout.CardRight + owner.Gap;
                    layout.ContentRight = layout.SlotsX + Mathf.Max(1, container.TableColumns) *
                        (owner.SmallSize.x + owner.RowGap) + owner.Gap + owner.CardSize.x;
                }
                else if (history[i] != null && history[i].Kind == ModuleKind.Settlement)
                {
                    RowCount up = default, down = default;
                    if (isCurrent) CountOfferRows(offers, out up, out down);
                    else CountSettledRows(table, i, out up, out down);

                    layout.ArrowOnly = true;
                    layout.ArrowLength = ArrowLength(up.Count, up.Groups, down.Count, down.Groups,
                                                     owner.SmallSize.x, owner.Gap);
                    layout.ContentRight = layout.CardX + layout.ArrowLength;
                }
                else if (isCurrent && slots != null && slots.Count > 0)
                {
                    layout.HasSlots = true;
                    layout.SlotsX = layout.HasCard ? layout.CardRight + owner.Gap * 0.5f : layout.CardX;
                    for (int s = 0; s < slots.Count; s++)
                        layout.SlotY[slots[s].Index] = StackY(s, slots.Count, owner.SlotSize.y + owner.RowGap);
                    layout.ContentRight = layout.SlotsX + owner.SlotSize.x;
                }
                else
                {
                    layout.ContentRight = layout.CardRight;

                    // 没赶上"当前步"的老步骤（中途打开窗口）：出过的牌只能按横向小牌排
                    int count = history[i] != null && history[i].Placements != null ? history[i].Placements.Count : 0;
                    for (int p = 0; p < count; p++)
                    {
                        layout.FallbackX.Add(layout.ContentRight + owner.LaneGap);
                        layout.ContentRight += owner.LaneGap + owner.SmallSize.x;
                    }
                }

                Steps[i] = layout;
                CursorX = layout.ContentRight + owner.Gap;
            }
        }

        /// <summary>缓存里已有的步和当前 history 对得上吗（步数不能变少，末步必须同一个模块）。</summary>
        private bool IsConsistentWith(IReadOnlyList<StoryStep> history)
        {
            if (Steps.Count > history.Count) return false;

            int tail = Steps.Count - 1;
            if (tail < 0) return true;

            EventTableStepLayout cached = Steps[tail];
            StoryStep step = history[tail];
            return cached != null && step != null && cached.ModuleId == step.ModuleId;
        }

        /// <summary>多张卡纵向并排时的 y：第 0 张在最上面，以中轴为中心展开。</summary>
        public static float StackY(int index, int count, float step)
        {
            if (count <= 1) return 0f;
            return ((count - 1) * 0.5f - index) * step;
        }
    }
}
