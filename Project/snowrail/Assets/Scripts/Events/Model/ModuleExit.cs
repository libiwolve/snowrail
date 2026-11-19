// =============================================================================
// ModuleExit.cs —— 一条“出口”（纯数据）。
//
// 【是什么】从当前模块指向另一个模块的一条路。三件事各管一段：
//   Condition  —— **选之前**：这条出口在不在候选集里（纯读，无副作用）
//   Weight     —— **选择时**：通过的出口之间按相对权重随机
//   OnTake     —— **选中之后**：这条路的后“后果”（写 Vars 等）
//
// 【为什么 Weight 是相对权重而不是百分比】
//   条件会重叠，百分比加起来会超 100%；引擎内部归一化即可。
//
// 【END-end】
//   `ToModuleId == ModuleExit.EndModuleId` 是显式结束，不需要真实模块。
//   不再支持 `to:null`；兜底用显式 `Fallback = true` 的出口。
//
// 【为什么没有 RequiredSlotIndex / RequiredCardId】
//   旧字段是“按下标指槽位”的特化写法，重排槽位就会把箭头打歪。
//   现在一律退化成 Condition 里的一个比较项：`slot0 == card_hunt`。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>一条出口：目标模块 + 能不能走 + 走了之后写什么。</summary>
    public sealed class ModuleExit
    {
        /// <summary>保留伪 id：to 指向它 = 这条出口显式结束事件；不需要真实模块。</summary>
        public const string EndModuleId = "END-end";

        /// <summary>
        /// 指向哪个模块（<see cref="EventModule.Id"/>），或保留伪 id <see cref="EndModuleId"/>。
        /// 不允许 null / 空。
        /// </summary>
        public string ToModuleId;

        /// <summary>牌桌上画在连线旁 / 日志里的名字，例如「抓住」「打猎」。可空。</summary>
        public string Label;

        /// <summary>相对权重，不是百分比。引擎在通过的出口之间归一化。</summary>
        public float Weight = 1f;

        /// <summary>
        /// 只读布尔表达式；空 = 无条件（恒通过）。
        /// 多个条件同时成立就写成 <c>a &amp;&amp; b</c>；任一成立写成 <c>a || b</c>。
        /// </summary>
        public string Condition;

        /// <summary>
        /// 兜底出口：只有在本模块没有任何普通出口可走时才参与选择。
        /// ★ 普通出口条件不成立（例如带了动作但缺少物品）时，不会卡死在“所有出口都不成立”。
        /// </summary>
        public bool Fallback;

        /// <summary>这条出口被选中**之后**执行的效果（有序、后者覆盖前者）。</summary>
        public List<EventEffect> OnTake = new List<EventEffect>();

        public bool HasCondition => !string.IsNullOrEmpty(Condition);
    }
}
