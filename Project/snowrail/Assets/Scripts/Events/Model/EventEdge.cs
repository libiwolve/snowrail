// =============================================================================
// EventEdge.cs - T10 事件图的一根"箭头"（纯数据）
//
// 【是什么】从一张事件牌指向另一张事件牌的连线。这是你需求里
//   "情境事件链是按照箭头依次打出手牌" 和 "事件牌可以指向不同的牌"
//   这两句话的**唯一载体**——现有实现里根本不存在这个数据
//   （现在只有隐式的 Cards[Index++]，发布瞬间就把链拼死了）。
//
// 【什么时候这根箭头才"亮起"】两个条件都得满足：
//   1. RequiredSlotIndex 指定的槽位填上了（-1 = 不需要槽位）；
//   2. Conditions 全部为真。
//   多个箭头同时亮起时按 Weight 加权随机选一根
//   （Weight <= 0 = 不参与随机，只走 Conditions 判定）。
//
// 【为什么要 RequiredSlotIndex 而不是引用】Unity 不能可靠地序列化
//   "指向同一份数据里另一个元素"的引用。下标最稳，且策划在 Inspector 里
//   填一个数字比拖引用简单。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>
    /// 一根箭头：从当前节点指向 <see cref="ToNodeId"/>。
    /// </summary>
    [System.Serializable]
    public sealed class EventEdge
    {
        /// <summary>指向哪个节点（<see cref="EventNode.Id"/>）。指向不存在的 id = 校验会报错。</summary>
        public string ToNodeId;

        /// <summary>
        /// 这根箭头由哪个回应槽位"解锁"：
        ///   -1  = 不需要任何槽位，条件满足就亮（用于"没人回应 → 伤口恶化"这种兜底箭头）
        ///   &gt;=0 = 该下标的槽位被填上之后才亮
        /// </summary>
        public int RequiredSlotIndex = -1;

        /// <summary>
        /// 这根箭头还要求放进去的是哪张牌（图纸 id）。留空 = 不限。
        /// 用来表达"打出特定事件牌后，打出**特定**手牌才走这条路"。
        /// </summary>
        public string RequiredCardId;

        /// <summary>这根箭头的出现条件。全部为真才亮。空表 = 无条件。</summary>
        public List<EventCondition> Conditions = new List<EventCondition>();

        /// <summary>
        /// 权重。多根箭头同时满足条件时按权重随机。
        /// &lt;= 0 = 不参与随机抽取（只有在它是唯一可用箭头时才会走）。
        /// </summary>
        public float Weight = 1f;

        /// <summary>箭头上的文字，给 UI 画在连线旁、给日志用。例如"伤口恶化" / "遇上商队"。</summary>
        public string Label;

        /// <summary>这根箭头是不是"兜底"（其它箭头都没亮时才走）。每根箭头只出现一次，引擎先找兜底再随机。</summary>
        public bool IsFallback;

        public bool HasConditions => Conditions != null && Conditions.Count > 0;
    }
}
