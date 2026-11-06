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

        /// <summary>槽位号 → y（开槽一次就定死）。</summary>
        public readonly Dictionary<int, float> SlotY = new Dictionary<int, float>();

        /// <summary>没赶上"当前步"的老步骤：出过的牌只能按横向小牌排的位置。</summary>
        public readonly List<float> FallbackX = new List<float>();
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

        /// <summary>补齐 history 里每一步的坐标。**已有的键直接跳过。**</summary>
        public void Ensure(IReadOnlyList<StoryStep> history, IReadOnlyList<StorySlotView> slots, EventTableView owner)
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
                if (isCurrent && slots != null && slots.Count > 0)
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
