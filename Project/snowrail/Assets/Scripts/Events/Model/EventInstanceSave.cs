// =============================================================================
// EventInstanceSave.cs - T10 事件实例的可序列化快照（纯数据）
//
// 【为什么要现在写】GameState 本身就是存档结构（变更记录-2026-09-17.md Q1：
//   "GameState 就是存档结构，JsonUtility 直接序列化"）。而现在的 EventInstance
//   是 internal 且直接持有 CardData 引用，**没法序列化**——真做存档时才发现，
//   就得连模型一起返工。
//
// 【本轮不接存档】只是把结构准备好（和骨架里其它地方的做法一致）。
//   把"能不能存"这件事提前钉死，比事后补便宜得多。
//
// 【为什么存 id 不存引用】存档要能跨版本读：策划改了 EventNode 的 Label、
//   挪了节点顺序、甚至删了一个节点，老存档也不该直接崩。
//   存 id + 一个"读不回来就跳过"的容错策略，是唯一能长期活的方案。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>一条事件链的存档片段。</summary>
    [Serializable]
    public struct EventInstanceSave
    {
        /// <summary>事件实例 id（<c>IEventSnapshot.InstanceId</c>）。</summary>
        public string InstanceId;

        /// <summary>起点蓝图牌的 id（随机事件用；图事件可以为空）。</summary>
        public string BlueprintCardId;

        /// <summary>来源节点 id（丙：探险节点的 id）。</summary>
        public string SourceNodeId;

        /// <summary>走过的那条路：每一步的节点 id。</summary>
        public string[] PathNodeIds;

        /// <summary>走过的那条路：每一步放的牌（图纸 id），下标与 PathNodeIds 对齐。</summary>
        public string[] PathCardDataIds;

        /// <summary>走过的那条路：每一步走的箭头标签，下标与 PathNodeIds 对齐；链尾为空串。</summary>
        public string[] PathEdgeLabels;

        /// <summary>阶段（存成 int，避免枚举顺序一变老档读错）。</summary>
        public int Status;

        /// <summary>无操作计时（超时清理用）。</summary>
        public float IdleSeconds;

        /// <summary>设置了多久的存活时长；&lt;= 0 表示不过期。</summary>
        public float TimeToLive;

        /// <summary>还没领走的奖励牌的图纸 id。</summary>
        public string[] PendingRewardCardIds;

        /// <summary>便利构造：从一条路径拼出 id 数组。</summary>
        public static string[] NodeIdsOf(IReadOnlyList<EventStep> steps)
        {
            if (steps == null || steps.Count == 0) return Array.Empty<string>();
            var ids = new string[steps.Count];
            for (int i = 0; i < steps.Count; i++) ids[i] = steps[i] != null ? steps[i].NodeId : string.Empty;
            return ids;
        }

        /// <summary>便利构造：从一条路径拼出每一步的箭头标签。</summary>
        public static string[] EdgeLabelsOf(IReadOnlyList<EventStep> steps)
        {
            if (steps == null || steps.Count == 0) return Array.Empty<string>();
            var labels = new string[steps.Count];
            for (int i = 0; i < steps.Count; i++)
                labels[i] = steps[i] != null && steps[i].TakenEdgeLabel != null ? steps[i].TakenEdgeLabel : string.Empty;
            return labels;
        }
    }

    /// <summary>整条事件系统的存档片段（挂在 GameState 上时用这一个就够）。</summary>
    [Serializable]
    public struct EventSystemSave
    {
        /// <summary>所有还活着的事件。</summary>
        public EventInstanceSave[] Instances;

        /// <summary>当前焦点的那条（没有则空串）。</summary>
        public string FocusedInstanceId;

        /// <summary>实例 id 的自增种子（读档后不能让新事件和老事件撞 id）。</summary>
        public int IdSeed;
    }
}
