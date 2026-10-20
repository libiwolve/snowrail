// =============================================================================
//  EventTableLayout.cs —— 小牌桌的坐标引擎（纯 C#，无 MonoBehaviour）
//  归属：UI（表现层基础件）。
//
//  ★ 2026-10-21 架构复盘：这一块原来是 EventTableView 里的 EnsureLayout，
//    和"画 GameObject / 收投放 / 提交回应"混在一个 947 行的类里。
//    但它是**纯函数性质**的东西（给 history + slots ⇒ 一组坐标），最该被单测，
//    所以单独拎出来。这里不碰 Unity 的 UI，只碰 Rect 尺寸和数值。
//
//  ★ 核心不变量：**只增不改**。
//    history 只会在尾部追加 ⇒ 每一步的坐标一次算定、永不重算，
//    CursorX 单调递增，新内容只往右接。玩家不会看到"左边的图突然挪位"。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Events;
using UnityEngine;

namespace Snowrail.UI
{
    /// <summary>牌桌的尺码（像素）。由 <see cref="EventTableView"/> 的 Inspector 字段喂进来。</summary>
    public struct EventTableMetrics
    {
        public float LeftMargin;
        public Vector2 CardSize;
        public Vector2 SmallSize;
        public Vector2 SlotSize;
        public float Gap;
        public float RowGap;
        public float LaneGap;
    }

    /// <summary>一步在牌桌上占的位置。<b>分配一次，之后永不改变。</b></summary>
    public sealed class EventTableStepLayout
    {
        /// <summary>这一步停的节点 id。用来检查 history 有没有被清空/回溯（见 <see cref="EventTableLayout.IsConsistentWith"/>）。</summary>
        public string NodeId;

        /// <summary>事件牌左边缘。</summary>
        public float CardX;

        /// <summary>槽位 / 出牌区左边缘（<see cref="HasSlots"/> 为假时无意义）。</summary>
        public float SlotsX;

        /// <summary>这一步内容的最右边缘（离开这一步的箭头从这里出发）。</summary>
        public float ContentRight;

        /// <summary>这一步（当时作为"当前步"）有没有槽位。</summary>
        public bool HasSlots;

        /// <summary>槽位号 → y（纵坐标开槽一次就定死）。</summary>
        public readonly Dictionary<int, float> SlotY = new Dictionary<int, float>();

        /// <summary>没赶上"当前步"的老步骤：出过的牌只能按横向小牌排的位置。</summary>
        public readonly List<float> FallbackX = new List<float>();
    }

    /// <summary>
    /// 把 <c>EventGraphView.History</c> 铺成坐标。<b>只增不改。</b>
    /// </summary>
    public sealed class EventTableLayout
    {
        /// <summary>history 下标 → 那一步的布局。下标是稳定的（history 只追加）。</summary>
        public readonly Dictionary<int, EventTableStepLayout> Steps = new Dictionary<int, EventTableStepLayout>();

        /// <summary>已经占到的最右边缘（单调递增）。右侧新内容（下一跳 / 奖励 / 结束）从这里开始。</summary>
        public float CursorX;

        /// <summary>作废全部坐标（换事件、或 history 被清空重建时调）。</summary>
        public void Reset(float leftMargin)
        {
            Steps.Clear();
            CursorX = leftMargin;
        }

        /// <summary>
        /// 补齐 <paramref name="history"/> 里每一步的坐标。**已有的键直接跳过。**
        /// </summary>
        /// <param name="history">走过的步（只追加）。</param>
        /// <param name="slots">**当前节点**的槽位（只有当前步拿得到）。</param>
        /// <param name="metrics">尺码。</param>
        public void Ensure(IReadOnlyList<EventStep> history, IReadOnlyList<EventSlotView> slots,
                           in EventTableMetrics metrics)
        {
            if (history == null || history.Count == 0) return;

            // ★ 防御：坐标缓存依赖"history[i] 永远指同一步"。模型侧存在 history 被清空/回溯的路径
            //   （ParkToPublished 后重新 Focus、AbandonAll 重建…），一旦发生而 instanceId 没变，
            //   残留的旧坐标会把新的一步画到老位置上，而且永远不会自我纠正。所以每次进来先校验。
            if (Steps.Count == 0 || !IsConsistentWith(history)) Reset(metrics.LeftMargin);

            for (int i = 0; i < history.Count; i++)
            {
                if (Steps.ContainsKey(i)) continue;

                var layout = new EventTableStepLayout
                {
                    NodeId = history[i] != null ? history[i].NodeId : null,
                    CardX = CursorX
                };

                // 只有"当前步"（最后一个）才拿得到槽位快照 ⇒ 槽位区在这一刻一次性预留，之后不再变
                bool isCurrent = i == history.Count - 1;
                if (isCurrent && slots != null && slots.Count > 0)
                {
                    layout.HasSlots = true;
                    layout.SlotsX = layout.CardX + metrics.CardSize.x + metrics.Gap * 0.5f;
                    for (int s = 0; s < slots.Count; s++)
                    {
                        layout.SlotY[slots[s].Index] = StackY(s, slots.Count, metrics.SlotSize.y + metrics.RowGap);
                    }
                    layout.ContentRight = layout.SlotsX + metrics.SlotSize.x;
                }
                else
                {
                    layout.ContentRight = layout.CardX + metrics.CardSize.x;

                    // 没赶上"当前步"的老步骤（中途打开窗口）：出过的牌只能按横向小牌排
                    int count = history[i] != null && history[i].Placements != null
                        ? history[i].Placements.Count : 0;
                    for (int p = 0; p < count; p++)
                    {
                        layout.FallbackX.Add(layout.ContentRight + metrics.LaneGap);
                        layout.ContentRight += metrics.LaneGap + metrics.SmallSize.x;
                    }
                }

                Steps[i] = layout;
                CursorX = layout.ContentRight + metrics.Gap;
            }
        }

        /// <summary>缓存里已有的步，和当前 history 对得上吗（步数不能变少，最后一步必须同一个节点）。</summary>
        private bool IsConsistentWith(IReadOnlyList<EventStep> history)
        {
            if (Steps.Count > history.Count) return false;

            int tail = Steps.Count - 1;
            if (tail < 0) return true;

            EventTableStepLayout cached = Steps[tail];
            EventStep step = history[tail];
            if (cached == null || step == null) return false;

            return cached.NodeId == step.NodeId;
        }

        /// <summary>多张卡纵向并排时的 y：第 0 张在最上面，以中轴为中心展开。</summary>
        public static float StackY(int index, int count, float step)
        {
            if (count <= 1) return 0f;
            return ((count - 1) * 0.5f - index) * step;
        }
    }
}
