using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Exploration;
using Snowrail.Map.PCG;

namespace Snowrail.EditorTools
{
    /// <summary>
    /// 离线校验：用 Docs/Examples/ExplorationContextV1 的真实快照跑「沙盘事实 → 探险图」。
    /// 只读 JSON，不打开场景、不改资源。菜单：Snowrail/探险/校验下车上下文生成。
    /// </summary>
    public static class ExpeditionContextCheck
    {
        [MenuItem("Snowrail/探险/校验下车上下文生成")]
        public static void Run()
        {
            // Unity 的当前目录是工程根（Project/snowrail），样例在仓库根的 Docs 下。
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Docs/Examples/ExplorationContextV1"));
            if (!Directory.Exists(dir))
            {
                Debug.LogError("[上下文校验] 找不到样例目录：" + dir);
                return;
            }

            var files = Directory.GetFiles(dir, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            int ok = 0, failed = 0;
            foreach (var file in files)
            {
                string name = Path.GetFileName(file);
                try
                {
                    string json = File.ReadAllText(file);
                    if (json.IndexOf("snowrail.exploration-context", StringComparison.Ordinal) < 0)
                    {
                        Debug.Log($"[上下文校验] {name}: 不是探险上下文（跳过，例如 schema 校验报告）。");
                        continue;
                    }
                    var context = PcgExplorationContext.FromJson(json);
                    var plan = ExpeditionMapPlanner.Build(context, ExpeditionTerrainRules.Default(), out var report);
                    if (plan == null)
                    {
                        Debug.LogWarning($"[上下文校验] {name}: 地图拒绝（{context.Area.Rejection}）——按契约应显式失败。");
                        failed++;
                        continue;
                    }
                    var counts = new Dictionary<ExpeditionBiome, int>();
                    for (int i = 0; i < plan.Theme.Length; i++)
                    {
                        var b = (ExpeditionBiome)plan.Theme[i];
                        counts.TryGetValue(b, out int n);
                        counts[b] = n + 1;
                    }
                    var sb = new System.Text.StringBuilder();
                    foreach (var kv in counts) sb.Append(ExpeditionBiomeCatalog.DisplayName(kv.Key)).Append(' ').Append(kv.Value).Append(" 格；");
                    var nodeThemes = new System.Text.StringBuilder();
                    for (int i = 0; i < plan.NodeTheme.Length; i++)
                        nodeThemes.Append(ExpeditionBiomeCatalog.DisplayName(plan.NodeTheme[i])).Append(i + 1 == plan.NodeTheme.Length ? "" : " / ");

                    Debug.Log($"[上下文校验] {name}: Passed={report.Passed} 硬违规={report.HardViolationCount} " +
                              $"节点={plan.Nodes.Count} 偏差格={(plan.Theme.Length > 0 ? "见下方分布" : "-")}\n" +
                              $"  地表分布：{sb}\n  节点地形：{nodeThemes}\n  {report.Summary()}");
                    for (int i = 0; i < report.Violations.Count && i < 6; i++)
                        Debug.LogWarning($"[上下文校验] {name} 违规：{report.Violations[i]}");
                    if(report.Passed)ok++;else failed++;
                }
                catch (Exception error)
                {
                    Debug.LogError($"[上下文校验] {name} 失败：{error.Message}");
                    failed++;
                }
            }
            // 下车点建筑素材是手写的 Resources 资产，必须确认脚本绑定与 prefab 引用都活着。
            var art = Resources.Load<ExpeditionLandingArt>("Expedition/LandingArt");
            if (art == null)
            {
                Debug.LogError("[上下文校验] 下车点建筑素材没加载到：Resources/Expedition/LandingArt。");
            }
            else
            {
                int missing = 0;
                for (int i = 0; i < art.buildings.Length; i++) if (art.buildings[i] == null) missing++;
                Debug.Log($"[上下文校验] 下车点建筑素材：{art.buildings.Length} 个 prefab（空引用 {missing}），scale={art.scale}，max={art.maxBuildings}。");
            }

            // 六类事件地标：引用、尺寸、轴向（模型正面朝 -Z）必须和 manifest 对得上。
            var poiArt = Resources.Load<ExpeditionPoiArt>("Expedition/EventLandmarks");
            if (poiArt == null)
            {
                Debug.LogError("[上下文校验] 事件地标素材没加载到：Resources/Expedition/EventLandmarks。");
            }
            else
            {
                int missing = 0;
                var report = new System.Text.StringBuilder();
                for (int i = 0; i < poiArt.prefabs.Length; i++)
                {
                    var prefab = poiArt.prefabs[i];
                    if (prefab == null) { missing++; report.Append("[").Append(i).Append("]=空;"); continue; }
                    var instance = UnityEngine.Object.Instantiate(prefab);
                    var renderers = instance.GetComponentsInChildren<Renderer>(true);
                    bool has = false;
                    Bounds bounds = new Bounds();
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        if (renderers[r] == null) continue;
                        if (!has) { bounds = renderers[r].bounds; has = true; }
                        else bounds.Encapsulate(renderers[r].bounds);
                    }
                    Vector3 size = has ? bounds.size : Vector3.zero;
                    report.Append(prefab.name).Append(" ").Append(size.x.ToString("F3"))
                          .Append("×").Append(size.y.ToString("F3")).Append("×").Append(size.z.ToString("F3")).Append("; ");
                    UnityEngine.Object.DestroyImmediate(instance);
                }
                Debug.Log($"[上下文校验] 事件地标素材：{poiArt.prefabs.Length} 个 prefab（空引用 {missing}），尺寸(宽×高×深)：{report}");
            }

            Debug.Log($"[上下文校验] 完成：通过 {ok}，失败/拒绝 {failed}。");
        }
    }
}
