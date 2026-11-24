using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;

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
