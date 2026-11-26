// =============================================================================
// IEventRegistry.cs - T10 事件列表接口（纯逻辑接口，给 UI 与其他系统读/操作）
//
// 【这是什么】
//   事件系统可以**同时存在多条事件**。Core 的 IEventSystem 说的是"当前这一条链怎么走"，
//   本接口说的是"现在一共有哪些事件、每条长什么样、怎么对指定的那一条动手"。
//
// 【谁调我】
//   - UI（T6）：只读 ActiveEvents / Focused，订阅 Changed 重画界面（**不要每帧轮询**）；
//     玩家点/拖之后，用 Focus / Respond / ClaimReward / Finish / Abandon 把操作传回来。
//   - 调试工具：同上。
//   ★ 本接口**不含任何 UI**：怎么画、画成什么样，是 T6 的事。
//
// 【怎么拿到】
//   EventSystem.Configure() 时会同时注册两个槽位：
//     Services.Get<IEventSystem>()      ← Core 的旧接口（停车 / 探险开链用）
//     Services.Get<IEventRegistry>()    ← 本接口（UI 用）
//   也可以直接 EventSystem.Instance（静态单例）。
//
// 【我调谁】实现方内部会调 Services.Hand（插/收临时行动牌、出牌）与 Services.UI（弹窗、结算）。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>一条事件所处的阶段（状态机：Published → Responding → RewardsOffered → Resolved）。</summary>
    public enum EventStatus
    {
        /// <summary>已发布、排队等玩家处理。同一时刻可以有多条。</summary>
        Published = 0,

        /// <summary>正在回应中（占用全局唯一的临时行动区）。**同一时刻最多一条**。</summary>
        Responding = 1,

        // 编号 2 曾是 RewardsOffered（回应完等三选一）。
        // 2026-10-25 起奖励就地结算（只来自 Settlement），这个态不再使用，编号留空不复用。

        /// <summary>已结算；会在 <see cref="EventSystem.ResolvedLingerSeconds"/> 秒后自动移出列表。</summary>
        Resolved = 3,
    }

    /// <summary>一条事件的只读快照。给 UI 画界面用，**不要跨帧缓存**（状态由系统持有）。</summary>
    public interface IEventSnapshot
    {
        /// <summary>实例唯一 id（形如 ev001_a3f9c2）。</summary>
        string InstanceId { get; }

        /// <summary>发布这条事件用的"图纸"（Kind = Event 的 CardData；只读，永远不要写回它）。</summary>
        CardData Blueprint { get; }

        /// <summary>当前阶段。</summary>
        EventStatus Status { get; }

        /// <summary>当前正在处理的事件牌（已进入奖励阶段或已结算时为 null）。</summary>
        CardData CurrentCard { get; }

        /// <summary>当前走到第几步（从 0 起）。</summary>
        /// <remarks>
        /// ★ 口径是"走了几步"，不是"第几张 / 一共几张"。事件改成节点图之后，
        /// 一张牌后面接什么由**回应结果 + 世界条件**决定，发布时根本不存在"一共几张"。
        /// 想画"后面还有几条路"请读 <c>IEventRegistry.GetView(instanceId)</c> 的槽位与箭头。
        /// </remarks>
        int StepIndex { get; }

        /// <summary>目前为止已经走过的步数（= StepIndex + 1；一步都没走时为 0）。</summary>
        /// <remarks>★ 同 <see cref="StepIndex"/>：这不是"这条链一共几张"。</remarks>
        int StepCount { get; }

        /// <summary>来源节点 id（探险节点 / 停车点等，可为空）。</summary>
        string SourceNodeId { get; }

        /// <summary>从发布到现在经过的真实秒数。</summary>
        float AgeSeconds { get; }

        /// <summary>无操作超时（秒）。&lt;= 0 表示不自动过期。</summary>
        float TimeToLive { get; }

        /// <summary>距离自动过期还剩多少秒；未设 TTL 时返回 -1。</summary>
        float RemainingSeconds { get; }
    }

    /// <summary>事件列表：多事件的读取入口 + 按实例 id 的操作入口（纯逻辑，无 UI）。</summary>
    public interface IEventRegistry
    {
        /// <summary>
        /// 当前列表里的全部事件（含已结算、还在宽限期内的）。
        /// ★ 返回值每次访问都会重建，请当场用完，不要跨帧缓存。
        /// </summary>
        IReadOnlyList<IEventSnapshot> ActiveEvents { get; }

        /// <summary>当前焦点事件（正在回应中的那一条）；没有则为 null。</summary>
        IEventSnapshot Focused { get; }

        /// <summary>
        /// 把某条事件**当前所在节点**算成一份图快照：回应槽位 + 出边（箭头） + 走过的历史。
        /// ★ 这是 T10 交给 T6 的全部东西——T10 只出数据，画箭头是 T6 的事（用户裁定 Q1-A）。
        /// 规则：
        ///   · 槽位列表空 → 这张牌不需要回应，玩家直接确认即可（按"空回应"往前走）。
        ///   · 箭头 <c>Available</c> 只有在**回应锁定之后**才可能为 true（每个节点只回应一次，Q5-A）。
        ///     <c>BlockedReason</c> 是人话，可以直接当 tooltip。
        ///   · 玩家操作之后（Respond）本快照就作废了，请重新取一份。
        /// 找不到该事件时返回 null。
        /// </summary>
        StoryGraphView GetView(string instanceId);

        /// <summary>
        /// 图纸 id → 图纸（牌库里的权威副本）。
        /// ★ 给表现层用：<see cref="StoryStep.Placements"/> 只存 id，UI 要画出“玩家出了哪张牌”就得靠它。
        /// 找不到返回 null。
        /// </summary>
        CardData LookupCard(string cardDataId);

        /// <summary>剧情节点配音编号 → 现有音频目录中的录音。</summary>
        UnityEngine.AudioClip LookupVoice(string cueId);

        /// <summary>同时存在的事件上限（不含已结算的；0 = 不限）。</summary>
        int MaxConcurrentEvents { get; set; }

        /// <summary>列表发生任何变化时触发（发布 / 回应 / 领奖 / 结算 / 超时清理）。UI 订阅它重画。</summary>
        event Action Changed;

        /// <summary>
        /// 发布一条事件（**不抢焦点**，排队等玩家处理）。
        /// storyId 指定要跑哪份剧情；为空时按当前"区域 + 地形"自动挑一份。
        /// timeToLive &lt;= 0 表示不过期；默认用 <see cref="EventSystem.DefaultTimeToLiveSeconds"/>（30 秒无操作即清理）。
        /// 返回实例 id；失败（未初始化 / 超上限 / 找不到剧情）返回 null。
        /// </summary>
        string Publish(string storyId, string sourceNodeId = null, float timeToLive = EventSystem.DefaultTimeToLiveSeconds);

        /// <summary>
        /// 只算不发：按当前世界状态算一遍权重，返回候选表（含被排除的与总权重）。
        /// 给调试菜单 / 事件预览用；不改变任何状态。
        /// </summary>
        EventRollResult PreviewRoll();

        /// <summary>
        /// 把焦点切到某条事件（玩家点了界面上的某一条）。
        /// 原本正在回应中的那条会"停靠"回 Published，并收回它的临时行动牌。
        /// </summary>
        bool Focus(string instanceId);

        /// <summary>
        /// 对**指定的**那条事件提交回应：playedCards 是玩家放进"箭头上方槽位"的手牌**实物**。
        /// 出牌由事件系统内部完成（调 Services.Hand.TryPlayInstance），调用方不用自己出牌。
        /// </summary>
        /// <summary>指定回应角色；为空时使用当前操控角色。</summary>
        bool Respond(string instanceId, string characterId, IReadOnlyList<CardInstance> playedCards);

        /// <summary>
        /// 结算选牌（结算模块唯一的提交入口）。
        /// · <paramref name="cardIds"/> 是选中的卡牌 id；卡牌 id 全局唯一，不记栅号
        /// · 逐栅校验「选中数 ∈ [MinPick, MaxPick]」；有一张不在任何栅的 `Cards[]` 里就整单拒绝
        /// · `MinPick = 0` 的栅允许一张不选（= 放弃该栅）
        /// · 通过后：发牌进手牌 → 继续走该模块的出口（没出口才结算完）
        /// · 失败不改任何状态，玩家可以重选
        /// </summary>
        bool Settle(string instanceId, IReadOnlyList<string> cardIds, out string reason);

        /// <summary>
        /// 兼容旧入口：领单栅的一张（= <see cref="Settle"/> 的单张转发）。
        /// ⚠️ 不再三选一，也不再读 `OfferedRewards`（2026-10-25 起奖励只来自 `Settlement`）。
        /// </summary>
        bool ClaimReward(string instanceId, string cardDataId, string toCharacterId = null);

        /// <summary>结算某条事件（回应完 / 领完奖之后收尾）。</summary>
        bool Finish(string instanceId);

        /// <summary>
        /// 读这条事件的牌桌（三类牌分桶：节点牌 / 槽位牌 / 结算候选）。
        /// 没建过桶返回 null。★ 牌桌上的每张牌都是 `CardInstance`，`Zone` 为 `Pickable` 或 `Table`。
        /// </summary>
        EventSystem.TableCards GetTableCards(string instanceId);

        /// <summary>
        /// 收摊：把槽位里还没确认的回应牌放回它们各自的原分区（`Pickable → Origin`）。
        /// 关窗、换事件时由 UI 调。**不动**节点牌与结算候选（候选跟模块同生命周期）。
        /// </summary>
        void ReleasePickable(string instanceId);

        /// <summary>丢弃某条事件（未结算就扔掉，会收回它的临时行动牌）。</summary>
        bool Abandon(string instanceId);

        /// <summary>把已结算的事件立刻清出列表。返回清掉的条数。</summary>
        int ClearResolved();
    }
}
