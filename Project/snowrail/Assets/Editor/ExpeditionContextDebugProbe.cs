using System.IO;
using System.Text;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>针对失败上下文做细粒度诊断：可站范围/节点/绕行端点是否踩水。</summary>
    public static class ExpeditionContextDebugProbe
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        [MenuItem("Snowrail/探险/诊断：失败上下文")]
        public static void Run()
        {
            foreach (string name in new[] { "GravelSlope", "WindRidge", "PineForest" })
            {
                string path = Path.Combine(Root, "Project/snowrail/Assets/Art/ExpeditionTerrainContexts/" + name + ".json");
                if (!File.Exists(path)) continue;
                var ctx = PcgExplorationContext.FromJson(File.ReadAllText(path));

                int standable = 0;
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (var cell in ctx.Area.Cells)
                {
                    if (cell == null || !cell.SurfaceKnown) continue;
                    Vector2 p = ctx.MapLocalToPaper(cell.MapLocalCenter);
                    if (!ExpeditionContextSurface.CanStand(ctx, p.x, p.y, 0.45f)) continue;
                    standable++;
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y);
                }

                var rules = ExpeditionTerrainRules.Default();
                rules.Generation.MaxAttempts = 1;
                var plan = ExpeditionMapPlanner.Build(ctx, rules, out var report);
                string nodes = plan != null ? plan.Nodes.Count.ToString() : "-";
                var sb = new StringBuilder();
                sb.Append($"[诊断] {name}: suit={ctx.MapEntrySuitable} cells={ctx.Area.Cells.Count} standable={standable} " +
                          $"spanX={(maxX > minX ? (maxX - minX) : 0):F2} spanZ={(maxZ > minZ ? (maxZ - minZ) : 0):F2} " +
                          $"nodes={nodes} reason={ExpeditionContextNodes.LastReason}");
                if (plan != null)
                {
                    for (int i = 0; i < plan.Nodes.Count; i++)
                    {
                        var n = plan.Nodes[i];
                        bool water = !ExpeditionContextSurface.CanStand(ctx, n.X, n.Z, rules.Node.StandRadius);
                        sb.Append($" | {n.Id}({n.X:F2},{n.Z:F2})canStand={!water}");
                    }
                    sb.Append($" routes={plan.LinkRoutes?.Count ?? 0}");
                }
                if (report != null) sb.Append(" || " + report.Summary());
                Debug.Log(sb.ToString());
            }
        }
    }
}
