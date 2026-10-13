// =============================================================================
// EventNode.cs - T10 事件图的一个"剧情节点"（纯数据）
//
// 【是什么】情境事件链里的一张事件牌，加上"它后面接着谁"。
//
//        EventNode「伤口恶化」──箭头──► EventNode「感染」
//                │
//                └──箭头────────────► EventNode「硬扛过去」
//
//   一个节点 = 一张事件牌（脸面）+ 从这个节点指出去的箭头（Edges）
//              + 回应槽位（Slots）+ 走过后给的奖励（Rewards）。
//
// ★ 「一张牌的事件」和「很多张牌的事件链」不是两套东西，是同一套图的两种规模：
//     随机事件 = 只有 1 个节点、0 根箭头的图（走到这里就结束）
//     情境事件链 = N 个节点、M 根箭头连起来的图
//   所以引擎只写一份，两条需求由同一份代码承担。
//
// 【与 CardData 的关系】节点不替代 CardData，它是 CardData 的容器：
//   CardData 仍然是"事件牌"这个可配置资产（Kind = Event），
//   EventNode 只是在它外面补了"结构"（箭头/槽位/奖励）。
//   这样 CardData 上的 AllowedRegions / AllowedTerrains 继续按原语义生效，
//   而 Core 一行都不用改（符合 Git.md 纪律三）。
//
// 【为什么需要 IsEntry】链要从某个节点开始。被别的箭头指过的节点不适合当起点
//   （从中间开始玩家看不懂），所以用 IsEntry 显式标出来。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>
    /// 事件图里的一个剧情节点。一个节点就是"一张事件牌 + 它的出边 + 它的槽位 + 它的奖励"。
    /// </summary>
    [System.Serializable]
    public sealed class EventNode
    {
        /// <summary>节点 id。箭头（<see cref="EventEdge.ToNodeId"/>）靠它找人。</summary>
        public string Id;

        /// <summary>节点在编辑器/日志里的名字，例如"伤口恶化"。留空则用牌的显示名。</summary>
        public string Label;

        /// <summary>
        /// 这个节点出示的事件牌（玩家的脸面）。必须是 <c>CardKind.Event</c>。
        /// 可以为空：空 = "纯文字节点"（只有描述没有牌），留给以后做旁白用。
        /// </summary>
        public CardData Card;

        /// <summary>
        /// 是不是"链的起点"。一个节点被别的箭头指过就不要勾这个
        /// （从中间进入玩家看不懂）。用来筛选 <c>StartChain</c> 能开哪些链。
        /// </summary>
        public bool IsEntry;

        /// <summary>
        /// 从这里指出去的箭头。空表 = 走到这里链就结束了（发的奖励之后收尾）。
        /// </summary>
        public List<EventEdge> Edges = new List<EventEdge>();

        /// <summary>
        /// 这张牌旁边的回应槽位。空表 = 这张牌不需要回应，纯展示
        /// （"随机事件"通常就是这种）。
        /// </summary>
        public List<EventSlot> Slots = new List<EventSlot>();

        /// <summary>
        /// 走过这个节点之后给的奖励（三选一，超过 3 张只显示前 3 张）。
        /// 空 = 用牌库里的兜底奖励池（<see cref="EventDeckConfig.RewardCards"/>）。
        /// </summary>
        public List<CardData> Rewards = new List<CardData>();

        /// <summary>
        /// 这个节点要不要玩家点"继续"才往下走。
        /// false = 回应完/展示完自动沿箭头前进（只对"只有一根箭头且无条件"的节点生效）。
        /// </summary>
        public bool WaitForPlayer = true;

        /// <summary>显示名：优先 Label，其次牌的显示名，最后 id。</summary>
        public string DisplayName =>
            !string.IsNullOrEmpty(Label) ? Label :
            Card != null && !string.IsNullOrEmpty(Card.DisplayName) ? Card.DisplayName :
            !string.IsNullOrEmpty(Id) ? Id : "(空节点)";

        /// <summary>节点配置是否完整（能进图）。校验用，不抛异常。</summary>
        public bool IsValid => !string.IsNullOrEmpty(Id);
    }
}
