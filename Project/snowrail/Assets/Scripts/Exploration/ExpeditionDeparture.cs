using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 沙盘侧的「下车」入口：先把下车点附近的沙盘事实捕获成 PcgExplorationContext，
    /// 放进跨场景槽，再切到探险场景。探险生成器读槽后按地形出图；拿不到上下文才退回随机预览。
    /// </summary>
    public static class ExpeditionDeparture
    {
        public const int DefaultRadiusCells = 8;
        public const string ContentRevision = "expedition-v1";

        /// <summary>只捕获、不切场景（编辑器/调试用）。</summary>
        public static bool TryCapture(Vector3 landingWorld, int radiusCells = DefaultRadiusCells,
                                      float dioramaWidth = 25.46f, int visitSeed = 0)
        {
            // The current regional sandbox and the older bootstrap share context v1.
            // When a regional world exists, failure must not silently capture another map.
            var atlas = Object.FindObjectOfType<RegionAtlasWorld>();
            if (atlas != null)
            {
                atlas.Initialize();
                if (ExpeditionStationMap.TryCapture(atlas, landingWorld, visitSeed, out var station))
                {
                    ExpeditionContextSlot.SetStation(station, landingWorld);
                    return true;
                }
                float width = Mathf.Sqrt(3f) * atlas.Plan.hexRadius;
                float scale = dioramaWidth / Mathf.Max(1f, (2 * radiusCells + 1) * width);
                if (!AtlasExplorationBundle.TryCapture(atlas, landingWorld, radiusCells,
                    Vector2.zero, Vector2.up, scale, ContentRevision, visitSeed,
                    out var captured, out var error) || captured.context == null || !captured.context.MapEntrySuitable)
                {
                    Debug.LogWarning("[Expedition] 地区沙盘拒绝下车上下文：" +
                        (error ?? captured?.context?.Area.Rejection));
                    return false;
                }
                ExpeditionContextSlot.Set(captured, landingWorld, "region-atlas-capture");
                return true;
            }

            var bootstrap = Object.FindObjectOfType<PcgWorldBootstrap>();
            if (bootstrap == null || !bootstrap.IsReady || bootstrap.LocalArea == null)
            {
                Debug.LogError("[Expedition] 沙盘尚未生成：不能捕获下车上下文。");
                return false;
            }

            float cellWidth = bootstrap.mapSystem != null && bootstrap.mapSystem.Data != null
                ? bootstrap.mapSystem.Data.CellW : 1f;
            float paperUnitsPerMapUnit = dioramaWidth / Mathf.Max(1f, (2 * radiusCells + 1) * cellWidth);

            PcgExplorationContext context;
            try
            {
                context = bootstrap.LocalArea.CaptureExploration(landingWorld, radiusCells,
                    Vector2.zero, Vector2.up, paperUnitsPerMapUnit, ContentRevision,
                    visitSeed != 0 ? visitSeed : (System.Environment.TickCount & 0x7FFFFFFF));
            }
            catch (System.Exception error)
            {
                Debug.LogError("[Expedition] 捕获下车上下文失败：" + error.Message);
                return false;
            }

            if (!context.MapEntrySuitable)
            {
                Debug.LogWarning("[Expedition] 该位置不适合下车：" + context.Area.Rejection);
                return false;
            }

            // 下车点本身合法，但快照可能碎到排不下节点图：提前拒绝，别让玩家进去看报错。
            var feasibility = ExpeditionFeasibility.Check(context);
            if (!feasibility.Feasible)
            {
                Debug.LogWarning("[Expedition] 该位置地形过碎，无法展开探险：" + feasibility.Reason);
                return false;
            }

            ExpeditionContextSlot.Set(context, landingWorld, "map-capture");
            return true;
        }

        /// <summary>捕获上下文 + 进入探险。from 是下车所在格（逻辑身份，不参与地形生成）。</summary>
        public static bool CaptureAndEnter(Vector3 landingWorld, HexCoord from,
                                           int radiusCells = DefaultRadiusCells, float dioramaWidth = 25.46f)
        {
            if (!TryCapture(landingWorld, radiusCells, dioramaWidth)) return false;

            var system = Services.Exploration;
            if (system == null)
            {
                Debug.LogError("[Expedition] 没有注册 IExplorationSystem：先进入含 ExplorationSystem 的探险场景。");
                return false;
            }
            return system.EnterExpedition(from);
        }
    }
}
