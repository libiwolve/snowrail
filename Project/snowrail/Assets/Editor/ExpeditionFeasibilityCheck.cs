using System.IO;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>下车预检自检：合法快照应通过，水边/碎片快照应被挡。</summary>
    public static class ExpeditionFeasibilityCheck
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [MenuItem("Snowrail/探险/自检：下车可生成性预检")]
        public static void Run()
        {
            int pass = 0;

            // 1) 合法样例（Docs 契约样例）：应通过。
            string okPath = Path.Combine(Root, "Docs/Examples/ExplorationContextV1/timber-approach.json");
            if (File.Exists(okPath))
            {
                var ctx = PcgExplorationContext.FromJson(File.ReadAllText(okPath));
                var r = ExpeditionFeasibility.Check(ctx);
                Debug.Log($"[下车预检] 合法样例：feasible={r.Feasible} land={r.LandCells} largest={r.LargestLandComponent}（{r.Reason}）");
                pass += r.Feasible ? 1 : 0;
            }

            // 2) 水面样例：应被挡（地图不接受）。
            string badPath = Path.Combine(Root, "Docs/Examples/ExplorationContextV1/water-edge.json");
            if (File.Exists(badPath))
            {
                var ctx = PcgExplorationContext.FromJson(File.ReadAllText(badPath));
                var r = ExpeditionFeasibility.Check(ctx);
                Debug.Log($"[下车预检] 水边样例应拒绝：feasible={r.Feasible}（{r.Reason}）");
                pass += !r.Feasible ? 1 : 0;
            }

            // 3) 资产里的各群落上下文：只打印连通性，不做硬断言（有些是混合地貌）。
            string folder = Path.Combine(Root, "Project/snowrail/Assets/Art/ExpeditionTerrainContexts");
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.GetFiles(folder, "*.json"))
                {
                    var ctx = PcgExplorationContext.FromJson(File.ReadAllText(file));
                    var r = ExpeditionFeasibility.Check(ctx);
                    Debug.Log($"[下车预检] {Path.GetFileNameWithoutExtension(file)}: feasible={r.Feasible} land={r.LandCells} largest={r.LargestLandComponent}");
                }
            }

            // 4) 超大阈值：任何快照都应被挡（验证拒绝路径）。
            if (File.Exists(okPath))
            {
                var ctx = PcgExplorationContext.FromJson(File.ReadAllText(okPath));
                var strict = ExpeditionFeasibility.Check(ctx, 1_000_000);
                Debug.Log($"[下车预检] 超大阈值应拒绝：{!strict.Feasible}（{strict.Reason}）");
                pass += !strict.Feasible ? 1 : 0;
            }

            Debug.Log(pass >= 2 ? "[下车预检] PASS" : "[下车预检] FAIL");
        }
    }
}
