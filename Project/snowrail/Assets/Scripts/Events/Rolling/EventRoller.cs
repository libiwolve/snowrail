// =============================================================================
// EventRoller.cs - 摇取：从全部剧情里按权重抽一份
//
// 【流程】
//   ① 遍历全部剧情（★ 全集，不是"先按条件筛出来的子集"）
//   ② 逐份算权重；权重 0 → 记进候选表标 ZeroWeight，不进总权重
//   ③ 总权重为 0 → 返回 NoCandidate + 原因（★ 不兜底随便抽一份）
//   ④ r = rng() * 总权重，按累加命中
//   ⑤ 返回候选表（含被排除的），供日志/自检排查
//
// 【随机源注入】收 Func<float>（返回 [0,1)）：
//   · 生产：() => UnityEngine.Random.value
//   · 自检：固定 seed 的 System.Random
//   ★ 不直接调 UnityEngine.Random —— 否则分布验证不可复现。
//
// 【纯 C#】不 using UnityEngine。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>加权随机摇取。</summary>
    public static class EventRoller
    {
        /// <summary>
        /// 摇一份剧情。摇不到时返回 <c>Reason</c> 非 null 的结果（Story 为 null）。
        /// </summary>
        /// <param name="stories">全部剧情（<c>StoryLibrary.Stories</c>）。</param>
        /// <param name="snapshot">本次世界快照。</param>
        /// <param name="random01">返回 [0,1) 的随机源；null 时按 0 处理（等于总取第一份）。</param>
        public static EventRollResult Roll(IReadOnlyList<EventStory> stories, EventWorldSnapshot snapshot,
                                           Func<float> random01)
        {
            var result = new EventRollResult();

            if (stories == null || stories.Count == 0)
            {
                result.Reason = "剧情库是空的。";
                return result;
            }

            double total = 0.0;
            for (int i = 0; i < stories.Count; i++)
            {
                EventStory story = stories[i];
                if (story == null) continue;

                float weight = EventWeightCalculator.Calc(story.RollingWeight, snapshot, out bool abnormal);

                result.Candidates.Add(new EventRollCandidate
                {
                    Story = story,
                    StoryId = story.StoryId,
                    Weight = weight,
                    Excluded = weight > 0f ? RollExcludeReason.None : RollExcludeReason.ZeroWeight,
                    Abnormal = abnormal,
                });

                if (weight > 0f) total += weight;
            }

            result.TotalWeight = (float)total;

            if (!(total > 0.0))
            {
                result.Reason = "所有剧情的权重都是 0（本次不摇出任何事件）。";
                return result;
            }

            float sample = random01 != null ? random01() : 0f;
            if (float.IsNaN(sample) || sample < 0f) sample = 0f;
            if (sample >= 1f) sample = 0.99999994f;

            double target = sample * total;
            double acc = 0.0;

            for (int i = 0; i < result.Candidates.Count; i++)
            {
                EventRollCandidate candidate = result.Candidates[i];
                if (!candidate.Included) continue;

                acc += candidate.Weight;
                if (target < acc)
                {
                    result.Story = candidate.Story;
                    return result;
                }
            }

            // 用 double 累加 + sample < 1 保证上面的循环一定能命中；到这里说明候选表被外部改过。
            result.Reason = "抽签失败：累加没有命中任何候选（候选表被改动过？）。";
            return result;
        }
    }
}
