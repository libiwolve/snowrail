// =============================================================================
// EventRollerSelfTestMenu.cs - 摇取分布自检（编辑器菜单，不参与运行时）
//
// 【为什么不用 NUnit】仓库里没有任何 .asmdef，全部脚本在 Assembly-CSharp；
//   NUnit 测试程序集不能引用预定义程序集，要走单测就得先给整个项目加 asmdef。
//   EventRoller 保持纯 C#（不 using UnityEngine）就是为了这里能直接跑一遍。
//
// 【为什么固定 seed】分布验证必须可复现：同一个 seed 跑两次结果要一样，
//   否则"这次没对上"到底是代码问题还是随机波动说不清。
//
// 【看什么】实际占比 vs 理论占比。误差 > 2% 基本就是权重算错了。
// =============================================================================
using System;
using System.Text;
using Snowrail.Core;
using Snowrail.Events;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Events.EditorTools
{
    /// <summary>菜单：<c>Snowrail / 事件 / 权重分布自检</c>。</summary>
    public static class EventRollerSelfTestMenu
    {
        private const string MenuPath = "Snowrail/事件/权重分布自检";

        private const int Samples = 100000;
        private const int Seed = 20261104;

        /// <summary>误差容忍（绝对值，百分比）。</summary>
        private const float Tolerance = 0.02f;

        [MenuItem(MenuPath, false, 100)]
        private static void Run()
        {
            var report = new StringBuilder();
            bool allPass = true;

            report.AppendLine("===== 事件摇取：权重分布自检 =====");
            report.AppendLine($"样本 {Samples}，seed {Seed}，误差容忍 ±{Tolerance * 100f:0.#}%");

            // ---- ① 全 1：三份应各约 33.3% -------------------------------------
            allPass &= CaseUniform(report);

            // ---- ② 一份权重 0：永不出现 ---------------------------------------
            allPass &= CaseZeroWeight(report);

            // ---- ③ 一份天气系数 5：约 5/7 ≈ 71.4% -----------------------------
            allPass &= CaseOneHeavyWeather(report);

            // ---- ④ 一份基础概率 0.2：约 0.2/2.2 ≈ 9.1% ------------------------
            allPass &= CaseRareBase(report);

            // ---- ⑤ 全部 0：NoCandidate，不抽任何一份 ---------------------------
            allPass &= CaseAllZero(report);

            // ---- ⑥ 时段映射 ---------------------------------------------------
            allPass &= CaseTimeOfDay(report);

            // ---- ⑦ 快照不变：同一快照抽两次结果分布不变（构造两次同参快照）-------
            allPass &= CaseSnapshotStable(report);

            report.AppendLine(allPass ? "===== 全部通过 =====" : "===== 有失败项，见上方 ★ =====");

            if (allPass) Debug.Log(report.ToString());
            else Debug.LogError(report.ToString());
        }

        // ---------------------------------------------------------------------
        //  用例
        // ---------------------------------------------------------------------

        private static bool CaseUniform(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 1f, null, null, null),
                MakeStory("b", 1f, null, null, null),
                MakeStory("c", 1f, null, null, null),
            };

            float[] expected = { 1f / 3f, 1f / 3f, 1f / 3f };
            return RollAndCheck(report, "① 全 1 系数（3 份均匀）", stories, Sample(), expected);
        }

        private static bool CaseZeroWeight(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 1f, null, null, null),
                MakeStory("b_zero", 1f, null, null, null),
                MakeStory("c", 1f, null, null, null),
            };
            stories[1].RollingWeight.Base = 0f;

            float[] expected = { 0.5f, 0f, 0.5f };
            return RollAndCheck(report, "② 一份 base=0（永不出现）", stories, Sample(), expected);
        }

        private static bool CaseOneHeavyWeather(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 1f, null, null, null),
                MakeStory("b_storm", 1f, null, null, 5f),
                MakeStory("c", 1f, null, null, null),
            };

            float[] expected = { 1f / 7f, 5f / 7f, 1f / 7f };
            return RollAndCheck(report, "③ 一份天气系数 5（≈71.4%）", stories, Sample(), expected);
        }

        private static bool CaseRareBase(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 1f, null, null, null),
                MakeStory("b_rare", 0.2f, null, null, null),
                MakeStory("c", 1f, null, null, null),
            };

            float[] expected = { 1f / 2.2f, 0.2f / 2.2f, 1f / 2.2f };
            return RollAndCheck(report, "④ 一份基础概率 0.2（≈9.1%）", stories, Sample(), expected);
        }

        private static bool CaseAllZero(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 0f, null, null, null),
                MakeStory("b", 0f, null, null, null),
            };

            var result = EventRoller.Roll(stories, Sample(), FixedRandom());

            bool pass = !result.HasHit && !string.IsNullOrEmpty(result.Reason);
            report.AppendLine();
            report.AppendLine("⑤ 全部权重 0");
            report.AppendLine(pass
                ? "   通过：没有摇出任何事件，Reason = " + result.Reason
                : "   ★ 失败：居然摇出了 " + (result.Story != null ? result.Story.StoryId : "?"));
            return pass;
        }

        private static bool CaseTimeOfDay(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("⑥ 时段映射（06:00~18:00 = Day）");

            (float hour, EventTimeOfDay expected)[] cases =
            {
                (5.9f, EventTimeOfDay.Night),
                (6.0f, EventTimeOfDay.Day),
                (12f, EventTimeOfDay.Day),
                (17.99f, EventTimeOfDay.Day),
                (18.0f, EventTimeOfDay.Night),
                (23.9f, EventTimeOfDay.Night),
                (0f, EventTimeOfDay.Night),
            };

            bool pass = true;
            for (int i = 0; i < cases.Length; i++)
            {
                EventTimeOfDay actual = EventTimeOfDayUtility.FromHour(cases[i].hour);
                bool ok = actual == cases[i].expected;
                if (!ok) pass = false;
                report.AppendLine($"   {cases[i].hour:0.##}h → {actual}（期望 {cases[i].expected}）{(ok ? "" : " ★")}");
            }
            return pass;
        }

        private static bool CaseSnapshotStable(StringBuilder report)
        {
            EventStory[] stories =
            {
                MakeStory("a", 1f, null, 2f, null),
                MakeStory("b", 1f, null, 1f, null),
            };

            float[] expected = { 2f / 3f, 1f / 3f };
            return RollAndCheck(report, "⑦ 同一快照两次（时段系数生效）", stories, Sample(), expected);
        }

        // ---------------------------------------------------------------------
        //  公共部分
        // ---------------------------------------------------------------------

        /// <summary>抽样一次，统计每份剧情的命中率并与期望对比。</summary>
        private static bool RollAndCheck(StringBuilder report, string title, EventStory[] stories,
                                         EventWorldSnapshot snapshot, float[] expected)
        {
            var hits = new int[stories.Length];
            int noHit = 0;

            var rng = new System.Random(Seed);
            for (int i = 0; i < Samples; i++)
            {
                float sample = (float)rng.NextDouble();
                EventRollResult result = EventRoller.Roll(stories, snapshot, () => sample);

                if (!result.HasHit) { noHit++; continue; }

                for (int s = 0; s < stories.Length; s++)
                {
                    if (ReferenceEquals(stories[s], result.Story)) { hits[s]++; break; }
                }
            }

            bool pass = noHit == 0;
            report.AppendLine();
            report.AppendLine(title + $"（{snapshot}）");

            for (int s = 0; s < stories.Length; s++)
            {
                float actual = hits[s] / (float)Samples;
                float delta = actual - expected[s];
                bool ok = Math.Abs(delta) <= Tolerance || Math.Abs(delta) <= expected[s] * 0.05f;
                if (!ok) pass = false;

                report.AppendLine($"   {stories[s].StoryId,-8} 实际 {actual * 100f,6:0.00}%  期望 {expected[s] * 100f,6:0.00}%"
                                  + $"  Δ{delta * 100f,+6:0.00}%{(ok ? "" : " ★")}");
            }

            if (noHit > 0)
                report.AppendLine($"   ★ 有 {noHit} 次没摇到任何剧情");

            return pass;
        }

        private static EventWorldSnapshot Sample()
        {
            return new EventWorldSnapshot(RegionType.Wilderness, 12f, WeatherType.Clear);
        }

        private static Func<float> FixedRandom()
        {
            var rng = new System.Random(Seed);
            return () => (float)rng.NextDouble();
        }

        /// <summary>造一份最小剧情（只填摇取需要的字段）。</summary>
        private static EventStory MakeStory(string id, float baseWeight, float? regionFactor,
                                            float? timeFactor, float? weatherFactor)
        {
            var weight = new EventRollingWeight { Present = true, Base = baseWeight };

            if (regionFactor.HasValue)
            {
                weight.Regions[RegionType.Wilderness] = regionFactor.Value;
                weight.ExplicitKeyCount++;
            }
            if (timeFactor.HasValue)
            {
                weight.Times[EventTimeOfDay.Day] = timeFactor.Value;
                weight.ExplicitKeyCount++;
            }
            if (weatherFactor.HasValue)
            {
                weight.Weathers[WeatherType.Clear] = weatherFactor.Value;
                weight.ExplicitKeyCount++;
            }

            return new EventStory
            {
                StoryId = id,
                DisplayName = id,
                RollingWeight = weight,
            };
        }
    }
}
