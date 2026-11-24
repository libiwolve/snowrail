using System.IO;
using System.Linq;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>连线避障自检：统计各上下文生成的绕行连线数量；Geothermal 等含水上下文应出现绕行。</summary>
    public static class ExpeditionLinkRouteCheck
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [MenuItem("Snowrail/探险/自检：连线绕行")]
        public static void Run()
        {
            string folder = Path.Combine(Root, "Project/snowrail/Assets/Art/ExpeditionTerrainContexts");
            if (!Directory.Exists(folder)) { Debug.LogError("[连线自检] 缺少上下文目录"); return; }

            int routedTotal = 0, passed = 0, total = 0;
            foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                var context = PcgExplorationContext.FromJson(File.ReadAllText(file));
                if (!context.MapEntrySuitable) continue;
                var rules = ExpeditionTerrainRules.Default();
                rules.Generation.MaxAttempts = 8;
                var plan = ExpeditionMapPlanner.Build(context, rules, out var report);
                total++;
                if (plan == null)
                {
                    Debug.LogWarning($"[连线自检] {name}: 规划失败 → {report?.Summary()}｜节点原因：{ExpeditionContextNodes.LastReason}");
                    continue;
                }
                int routes = plan.LinkRoutes != null ? plan.LinkRoutes.Count : 0;
                routedTotal += routes;
                if (report != null && report.Passed) passed++;
                Debug.Log($"[连线自检] {name}: pass={report?.Passed} 档={report?.Profile} 绕行={routes} 节点={plan.Nodes.Count}");
            }
            Debug.Log($"[连线自检] 上下文={total} 通过={passed} 绕行总数={routedTotal}");
            Debug.Log(passed > 0 ? "[连线自检] PASS" : "[连线自检] FAIL");
        }
    }
}
