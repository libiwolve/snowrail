using System.IO;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>规划器降级阶梯自检：默认规则应严格档通过；把站台半径调到不可能时应降级后仍出图。</summary>
    public static class ExpeditionPlannerDegradeCheck
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [MenuItem("Snowrail/探险/自检：规划器降级阶梯")]
        public static void Run()
        {
            string path = Path.Combine(Root, "Docs/Examples/ExplorationContextV1/timber-approach.json");
            if (!File.Exists(path)) { Debug.LogError("[降级自检] 缺少样例：" + path); return; }
            var context = PcgExplorationContext.FromJson(File.ReadAllText(path));

            var strictRules = ExpeditionTerrainRules.Default();
            strictRules.Generation.MaxAttempts = 1;
            var strictPlan = ExpeditionMapPlanner.Build(context, strictRules, out var strictReport);
            bool strictOk = strictPlan != null && strictReport != null && strictReport.Profile == "strict";
            Debug.Log($"[降级自检] 严格档：plan={(strictPlan != null)} 档={strictReport?.Profile} pass={strictReport?.Passed}");

            var tightRules = ExpeditionTerrainRules.Default();
            tightRules.Generation.MaxAttempts = 1;
            // 间距拉到不可能（Sanitize 后仍是合法上界），严格档必然排不下。
            tightRules.Node.SameLayerSpacing = 12f;
            tightRules.Node.AnyNodeSpacing = 12f;
            var tightPlan = ExpeditionMapPlanner.Build(context, tightRules, out var tightReport);
            bool degradeOk = tightPlan != null && tightReport != null &&
                             tightReport.Profile != "strict" && tightReport.Passed;
            Debug.Log($"[降级自检] 不可能档：plan={(tightPlan != null)} 档={tightReport?.Profile} pass={tightReport?.Passed}");

            // 最坏档：strict 8 次全失败 + 3 个降级档各 4 次，共 20 次生成，量一次耗时。
            var worstRules = ExpeditionTerrainRules.Default();
            worstRules.Generation.MaxAttempts = 8;
            worstRules.Node.SameLayerSpacing = 12f;
            worstRules.Node.AnyNodeSpacing = 12f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var worstPlan = ExpeditionMapPlanner.Build(context, worstRules, out var worstReport);
            sw.Stop();
            Debug.Log($"[降级自检] 最坏档耗时：{sw.ElapsedMilliseconds} ms（plan={(worstPlan != null)} 档={worstReport?.Profile}）");

            Debug.Log(strictOk && degradeOk ? "[降级自检] PASS" : "[降级自检] FAIL");
        }
    }
}
