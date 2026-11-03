// =============================================================================
//  ExpeditionPCGRuleCheck.cs —— 编辑器里跑 200 个种子，逐条核对地形规则
//  菜单：Tools/Snowrail/探险/校验 PCG 规则（200 种子）
//
//  ★ 它直接调用纯算法的 ExpeditionMapPlanner / ExpeditionTerrainValidator，
//    不进 Play、不建场景、不碰 GPU —— 所以几秒钟就能把生成规则扫一遍。
//  输出：Console 汇总 + Project 根目录 Logs/pcg_rules_report.txt
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionPCGRuleCheck
    {
        private const int DefaultSeeds = 200;

        [MenuItem("Tools/Snowrail/探险/校验 PCG 规则（200 种子）")]
        public static void Check200() => Check(DefaultSeeds);

        [MenuItem("Tools/Snowrail/探险/校验 PCG 规则（50 种子·快）")]
        public static void Check50() => Check(50);

        public static void Check(int count)
        {
            var rules = FindRulesInOpenScene() ?? ExpeditionTerrainRules.Default();
            rules.Sanitize();

            int passed = 0, failed = 0, maxAttempt = 0;
            var byRule = new Dictionary<string, int>();
            double shareSum = 0, shareMin = 1, shareMax = 0;
            int treeSum = 0, treeMin = int.MaxValue, treeMax = 0;
            var failures = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int seed0 = 20261024;

            for (int i = 0; i < count; i++)
            {
                int seed = seed0 + i * 7919;
                ExpeditionMapReport report;
                ExpeditionMapPlanner.Build(seed, rules, out report);
                if (report == null) { failed++; continue; }

                if (report.Passed) passed++; else failed++;
                maxAttempt = Math.Max(maxAttempt, report.Attempt + 1);
                shareMin = Math.Min(shareMin, report.ForestShare);
                shareMax = Math.Max(shareMax, report.ForestShare);
                shareSum += report.ForestShare;
                treeSum += report.TreeCount;
                treeMin = Math.Min(treeMin, report.TreeCount);
                treeMax = Math.Max(treeMax, report.TreeCount);

                for (int v = 0; v < report.Violations.Count; v++)
                {
                    string id = report.Violations[v].RuleId;
                    int n; byRule.TryGetValue(id, out n);
                    byRule[id] = n + 1;
                }
                if (!report.Passed && failures.Length < 4000)
                    failures.AppendLine("seed=" + seed + " " + report.Summary());
            }

            double avgMs = sw.Elapsed.TotalMilliseconds / Math.Max(1, count);
            var sb = new StringBuilder();
            sb.AppendLine("=== PCG 规则校验 ===");
            sb.AppendLine("种子数 " + count + "｜通过 " + passed + "｜失败 " + failed
                          + "｜平均重试 " + (maxAttempt > 0 ? "≤" + maxAttempt : "-") + " 次");
            sb.AppendLine("林地占比 min/avg/max = " + shareMin.ToString("F3") + " / "
                          + (shareSum / Math.Max(1, count)).ToString("F3") + " / " + shareMax.ToString("F3"));
            sb.AppendLine("树数 min/avg/max = " + treeMin + " / "
                          + (treeSum / (double)Math.Max(1, count)).ToString("F1") + " / " + treeMax);
            sb.AppendLine("平均耗时 " + avgMs.ToString("F1") + " ms / 张（含重试）");
            if (byRule.Count > 0)
            {
                sb.AppendLine("违规统计：");
                foreach (var kv in byRule) sb.AppendLine("  " + kv.Key + " × " + kv.Value);
            }
            if (failures.Length > 0)
            {
                sb.AppendLine("失败样例：");
                sb.Append(failures);
            }
            sb.AppendLine(passed == count
                ? "结论：全部通过（硬约束 0 违规）。"
                : "结论：有失败种子，见上；先看 R02/R03（硬约束）再看 R05/R06（数量/间距）。");

            string text = sb.ToString();
            Debug.Log(text);
            try
            {
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "Logs");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "pcg_rules_report.txt"), text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PCG 校验] 写报告失败：" + e.Message);
            }

            if (failed > 0)
                EditorUtility.DisplayDialog("PCG 规则校验",
                    passed + " / " + count + " 通过，详见 Console 或 Logs/pcg_rules_report.txt", "好");
        }

        /// <summary>如果当前打开的是 PCG 场景，就用场景里调过的规则，而不是代码默认值。</summary>
        private static ExpeditionTerrainRules FindRulesInOpenScene()
        {
            var gen = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            return gen != null ? gen.Rules : null;
        }
    }
}
