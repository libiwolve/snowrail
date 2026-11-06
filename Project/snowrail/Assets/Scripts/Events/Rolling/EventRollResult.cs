// =============================================================================
// EventRollResult.cs - 一次摇取的结果（纯数据）
//
// 【为什么保留全量候选表】摇不到时只报"摇不到"没法排查：
//   作者需要知道"是我这格写了 0，还是库根本是空的"。
//   所以候选表里每份剧情都留一条，带权重与排除原因。
//
// 【★ 含 EventStory 引用】为了让调用方直接拿到选中/被排除的那份剧本，
//   候选里存引用而不是只存 id（id 还要再查库，没必要）。
//
// 【纯 C#】不 using UnityEngine。
// =============================================================================
using System.Collections.Generic;
using System.Text;

namespace Snowrail.Events
{
    /// <summary>为什么没进候选。</summary>
    public enum RollExcludeReason
    {
        /// <summary>入选（权重 &gt; 0）。</summary>
        None = 0,

        /// <summary>四维乘积 ≤ 0（含 base/某一维写了 0，或算出 NaN/Infinity）。</summary>
        ZeroWeight = 1,
    }

    /// <summary>候选表里的一行。</summary>
    public sealed class EventRollCandidate
    {
        /// <summary>对应的剧本。</summary>
        public EventStory Story;

        /// <summary>剧本 id（日志用；StoryId 可能与其他行重复，仅作显示）。</summary>
        public string StoryId;

        /// <summary>本次算出来的权重。</summary>
        public float Weight;

        /// <summary>排除原因（<see cref="RollExcludeReason.None"/> = 入选）。</summary>
        public RollExcludeReason Excluded;

        /// <summary>权重算出了 NaN / Infinity，被压成 0（多为配置写坏，值得单独看一眼）。</summary>
        public bool Abnormal;

        /// <summary>是否进了候选。</summary>
        public bool Included => Excluded == RollExcludeReason.None;
    }

    /// <summary>一次摇取的结果。</summary>
    public sealed class EventRollResult
    {
        /// <summary>选中的剧本；摇不到时为 null。</summary>
        public EventStory Story;

        /// <summary>候选总权重（所有 Included 行之和）。</summary>
        public float TotalWeight;

        /// <summary>每份剧情一行（含被排除的）。</summary>
        public List<EventRollCandidate> Candidates = new List<EventRollCandidate>();

        /// <summary>失败原因（人话）；成功时为 null。</summary>
        public string Reason;

        /// <summary>摇到了没有。</summary>
        public bool HasHit => Story != null;

        /// <summary>入选的份数。</summary>
        public int IncludedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Candidates.Count; i++)
                {
                    if (Candidates[i].Included) count++;
                }
                return count;
            }
        }

        /// <summary>排除原因汇总，例如 <c>权重 0×8</c>。</summary>
        public string DescribeExcluded()
        {
            int zero = 0;
            for (int i = 0; i < Candidates.Count; i++)
            {
                if (Candidates[i].Excluded == RollExcludeReason.ZeroWeight) zero++;
            }
            return zero > 0 ? "权重 0×" + zero : "无";
        }

        /// <summary>调试用的多行明细（自检菜单与排查时打印）。</summary>
        public string DescribeCandidates()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Candidates.Count; i++)
            {
                EventRollCandidate c = Candidates[i];
                sb.Append(c.StoryId);
                if (c.Included) sb.Append("  w=").Append(c.Weight.ToString("0.###"));
                else sb.Append("  排除=").Append(c.Excluded);

                if (c.Abnormal) sb.Append("  ★异常值");
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
