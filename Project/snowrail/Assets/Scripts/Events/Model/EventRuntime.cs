// =============================================================================
// EventRuntime.cs - T10 事件图的运行时单实例状态
//
// 【它和 EventPath / EventGraphView 的分工】
//   EventPath      = 一条链**走到哪儿了**（纯轨迹，可序列化）
//   EventGraphView = 给 UI 看的一帧快照（纯数据，一次性）
//   EventRuntime   = 上面两个的持有者 + 时间/阶段/奖励（**有生命周期的那个**）
//
// 【为什么单独一个类】老 EventSystem 把状态、转移、计时、奖励全塞在一个
//   939 行的 EventInstance 里，结果是"想单独测一下转移"都做不到。
//   这里把"状态 + 转移"抽出来，EventSystem 只剩"注册表 + 调时间"。
//
// 【时间口径（用户裁定 Q7）】IdleSeconds 只在 Published 阶段累加；
//   玩家一 Focus（开始处理）就停止计时，之后再久也不清理。
//   30 秒是**测试值**，落在 EventSystem.DefaultTimeToLiveSeconds，随时可改。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>一条事件链在运行时的全部可变状态。由 EventSystem 持有并驱动。</summary>
    public sealed class EventRuntime
    {
        // ── 身份（构造后不变） ────────────────────────────────────────────

        /// <summary>事件实例 id（唯一，用于 UI / 存档 / 日志引用）。</summary>
        public readonly string InstanceId;

        /// <summary>起点节点 id。</summary>
        public readonly string EntryNodeId;

        /// <summary>来源节点 id（丙：探险节点；随机事件为 null）。</summary>
        public readonly string SourceNodeId;

        /// <summary>起点蓝图牌（随机事件用；纯图事件可以为 null）。</summary>
        public readonly CardData BlueprintCard;

        /// <summary>生成时的世界时刻，供 UI 显示"什么时候发生的"。</summary>
        public readonly float StartedAtHour;

        // ── 走过的路 ─────────────────────────────────────────────────────

        /// <summary>走过的路（含当前节点）。</summary>
        public EventPath Path { get; } = new EventPath();

        // ── 阶段与时间 ───────────────────────────────────────────────────

        /// <summary>当前阶段。</summary>
        public EventStatus Status { get; private set; } = EventStatus.Published;

        /// <summary>发布以来经过的真实秒数（只用于显示）。</summary>
        public float AgeSeconds { get; private set; }

        /// <summary>
        /// 无操作计时。★ 只在 <see cref="EventStatus.Published"/> 阶段累加：
        /// 玩家一开始处理事件（Focus）就停表，之后再久也不清理（用户裁定 Q7）。
        /// </summary>
        public float IdleSeconds { get; private set; }

        /// <summary>已结算后停留的秒数，用于自动清屏。</summary>
        public float ResolvedSeconds { get; private set; }

        /// <summary>存活时长（秒）。&lt;= 0 表示不过期。</summary>
        public float TimeToLive { get; }

        /// <summary>还剩多少秒被清理；&lt;= 0 表示不过期。</summary>
        public float RemainingSeconds => TimeToLive > 0f ? Math.Max(0f, TimeToLive - IdleSeconds) : -1f;

        // ── 回应锁定 ─────────────────────────────────────────────────────

        /// <summary>
        /// 当前节点是否已经回应过。★ 用户裁定 Q5-A：每个节点只回应一次，
        /// 回应完就锁住，箭头随之亮起；不许在同一个节点反复放牌刷条件。
        /// </summary>
        public bool ResponseLocked { get; private set; }

        /// <summary>这一步实际放了什么（回应锁定时记录，供箭头判定与日志）。</summary>
        public readonly List<EventSlotPlacement> Placements = new List<EventSlotPlacement>();

        // ── 奖励 ─────────────────────────────────────────────────────────

        private readonly List<CardData> _pendingRewards = new List<CardData>();

        /// <summary>还没被领走的奖励牌。</summary>
        public IReadOnlyList<CardData> PendingRewards => _pendingRewards;

        /// <summary>取走过的那条路走过的节点数（含当前节点）。</summary>
        public int StepCount => Path.Count;

        /// <summary>当前节点 id；没开始则 null。</summary>
        public string CurrentNodeId => Path.Current != null ? Path.Current.NodeId : null;

        // ------------------------------------------------------------------

        public EventRuntime(string instanceId, string entryNodeId, CardData blueprintCard,
                            string sourceNodeId, float startedAtHour, float timeToLive)
        {
            if (string.IsNullOrEmpty(instanceId))
                throw new ArgumentException("事件实例 id 不能为空。", nameof(instanceId));

            InstanceId = instanceId;
            EntryNodeId = entryNodeId;
            BlueprintCard = blueprintCard;
            SourceNodeId = sourceNodeId;
            StartedAtHour = startedAtHour;
            TimeToLive = timeToLive;
        }

        // ------------------------------------------------------------------
        //  时间
        // ------------------------------------------------------------------

        /// <summary>推进时间。★ 只有 Published 阶段算无操作计时。</summary>
        public void Advance(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            AgeSeconds += deltaSeconds;

            if (Status == EventStatus.Published)
            {
                IdleSeconds += deltaSeconds;
            }
            else if (Status == EventStatus.Resolved)
            {
                ResolvedSeconds += deltaSeconds;
            }
        }

        /// <summary>玩家碰了一下这张事件牌（聚焦 / 点开），无操作计时归零。</summary>
        public void Touch()
        {
            IdleSeconds = 0f;
        }

        /// <summary>该不该被清理：Published 且无操作计时超过存活时长。</summary>
        public bool IsExpired => Status == EventStatus.Published && TimeToLive > 0f && IdleSeconds >= TimeToLive;

        // ------------------------------------------------------------------
        //  阶段转移
        // ------------------------------------------------------------------

        /// <summary>玩家开始处理这条事件。Published → Responding。</summary>
        public bool BeginResponding()
        {
            if (Status != EventStatus.Published) return false;
            Status = EventStatus.Responding;
            Touch();
            return true;
        }

        /// <summary>
        /// 锁定当前节点的回应。回应一次即锁（Q5-A）；已经锁过则返回 false。
        /// 传入的 placements 会替换掉已有的。
        /// </summary>
        public bool LockResponse(IReadOnlyList<EventSlotPlacement> placements)
        {
            if (ResponseLocked) return false;
            if (Status != EventStatus.Responding) return false;

            Placements.Clear();
            if (placements != null)
            {
                for (int i = 0; i < placements.Count; i++)
                {
                    Placements.Add(placements[i]);
                }
            }
            ResponseLocked = true;
            Touch();
            return true;
        }

        /// <summary>把当前节点的回应锁定状态清掉（往前走出新节点后调用）。</summary>
        public void UnlockResponseForNewNode()
        {
            ResponseLocked = false;
            Placements.Clear();
        }

        /// <summary>
        /// 停靠：让出焦点、回到"待玩家处理"。焦点被别的事件抢走时调用。
        /// ★ 不是回溯：已经回应过的节点不会因此解锁（<see cref="ResponseLocked"/> 保持原样），
        ///   重进这条事件时还是停在同一个节点上。
        /// </summary>
        public bool ParkToPublished()
        {
            if (Status != EventStatus.Responding) return false;

            Status = EventStatus.Published;
            Touch();       // 回到 Published，无操作计时从头算（不然一停下就被清理）
            return true;
        }

        /// <summary>当前节点已填的槽位（下标 → 图纸 id），供 <see cref="EventEvaluator.IsEdgeAvailable"/> 用。</summary>
        /// <param name="resolvedCards">Placements 解析出来的图纸（顺序对齐），可为 null。</param>
        public Dictionary<int, string> FilledSlots(CardData[] resolvedCards)
        {
            var map = new Dictionary<int, string>();
            for (int i = 0; i < Placements.Count; i++)
            {
                EventSlotPlacement p = Placements[i];
                CardData card = resolvedCards != null && i < resolvedCards.Length ? resolvedCards[i] : null;
                // 图纸 id 优先从解析结果拿；解析不到就退化成 Placement 里记的图纸 id。
                // 两种情况都拿不到真图纸时，箭头条件判的就是一个不存在的 id → 不匹配 → 走兜底，
                // 不会静默走错分支。
                map[p.SlotIndex] = card != null && card.IsValid ? card.Id : p.CardDataId;
            }
            return map;
        }

        // ------------------------------------------------------------------
        //  奖励
        // ------------------------------------------------------------------

        /// <summary>把奖励牌挂到这条事件上（重复的会跳过）。</summary>
        public void AddRewards(IReadOnlyList<CardData> cards)
        {
            if (cards == null) return;
            for (int i = 0; i < cards.Count; i++)
            {
                CardData c = cards[i];
                if (c == null || !c.IsValid) continue;
                if (_pendingRewards.Contains(c)) continue;
                _pendingRewards.Add(c);
            }
        }

        /// <summary>领走一张奖励。成功返回 true。</summary>
        public bool TakeReward(CardData card)
        {
            if (card == null) return false;
            return _pendingRewards.Remove(card);
        }

        /// <summary>按图纸 id 领走一张奖励。</summary>
        public bool TakeReward(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return false;
            for (int i = 0; i < _pendingRewards.Count; i++)
            {
                if (_pendingRewards[i] != null && _pendingRewards[i].Id == cardId)
                {
                    _pendingRewards.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>把奖励清空（结算完成 / 放弃）。</summary>
        public void ClearRewards()
        {
            _pendingRewards.Clear();
        }

        // ------------------------------------------------------------------
        //  阶段
        // ------------------------------------------------------------------

        /// <summary>标记进入"发奖励"阶段。</summary>
        public void EnterRewardsOffered()
        {
            Status = EventStatus.RewardsOffered;
            Touch();
        }

        /// <summary>标记整条链结束。★ 幂等：重复调用不改变已 Resolved 的状态。</summary>
        public void MarkResolved()
        {
            if (Status == EventStatus.Resolved) return;
            Status = EventStatus.Resolved;
            ResolvedSeconds = 0f;
        }

        // ------------------------------------------------------------------
        //  展示
        // ------------------------------------------------------------------

        /// <summary>标题：蓝图牌名 → 当前节点标签 → 兜底文字。</summary>
        public string DisplayTitle
        {
            get
            {
                if (BlueprintCard != null && !string.IsNullOrEmpty(BlueprintCard.DisplayName))
                    return BlueprintCard.DisplayName;
                if (BlueprintCard != null && !string.IsNullOrEmpty(BlueprintCard.Id))
                    return BlueprintCard.Id;
                return string.IsNullOrEmpty(EntryNodeId) ? "事件" : EntryNodeId;
            }
        }

        /// <summary>给日志用的一行摘要。</summary>
        public string Describe()
        {
            return $"[{InstanceId}] {Status} · {Path.Describe()} · 奖励 {_pendingRewards.Count} 张"
                 + (ResponseLocked ? " · 已回应" : string.Empty);
        }

        public override string ToString() => Describe();
    }
}
