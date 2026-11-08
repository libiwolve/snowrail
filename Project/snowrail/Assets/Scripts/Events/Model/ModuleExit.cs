// =============================================================================
// ModuleExit.cs - 一个"出口"（纯数据）
//
// 【是什么】从当前模块指向另一个模块的一条路。三件事各管一段：
//   Condition  —— **选之前**：这条出口在不在候选集里（纯读，无副作用）
//   Weight     —— **选择时**：通过的出口之间按相对权重随机
//   OnTake     —— **选中之后**：这条路的"后果"（写 Vars）
//
// 【为什么 Weight 是相对权重而不是百分比】
//   条件会重叠，百分比加起来会超过 100%。引擎内部归一化即可。
//
// 【IsFallback】所有出口都不成立时走它（最多一个，且必须无条件）。
//   没有 fallback 又不成立 ⇒ 配错，Warning + 终止（设计文档 §3.6 T2）。
//
// 【为什么没有 RequiredSlotIndex / RequiredCardId】
//   那两个旧字段是"按下标指槽位"的特化写法，重排槽位就会把箭头打歪。
//   现在一律退化成 Condition 里的一个比较项：<c>slot0 == card_hunt</c>。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>一条出口：目标模块 + 能不能走 + 走了谁 + 走了之后写什么。</summary>
    public sealed class ModuleExit
    {
        /// <summary>
        /// 指向哪个模块（<see cref="EventModule.Id"/>，剧情内唯一）。
        /// ★ <c>null</c> / 空 = **这条出口直接结束事件**（例如“离开”，不另建一个结束节点）。
        /// </summary>
        public string ToModuleId;

        /// <summary>牌桌上画在连线旁 / 日志里的名字，例如「抓住」「打猎」。可空。</summary>
        public string Label;

        /// <summary>相对权重，不是百分比。引擎在通过的出口之间归一化。</summary>
        public float Weight = 1f;

        /// <summary>是不是"兜底"：其它出口都不成立时才走。最多一个，且必须无条件。</summary>
        public bool IsFallback;

        /// <summary>
        /// 只读布尔表达式；空 = 无条件（恒通过）。
        /// 多个条件同时成立就写成 <c>a &amp;&amp; b</c>；任一成立写 <c>a || b</c>。
        /// </summary>
        public string Condition;

        /// <summary>这条出口被选中**之后**执行的效果（有序、后者覆盖前者）。</summary>
        public List<EventEffect> OnTake = new List<EventEffect>();

        public bool HasCondition => !string.IsNullOrEmpty(Condition);
    }
}
