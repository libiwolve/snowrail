using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;

namespace Snowrail.Exploration
{
    /// <summary>沙盘侧下车入口：捕获、预检、提交分开，车门只在交互时检查一次。</summary>
    public static class ExpeditionDeparture
    {
        public const int DefaultRadiusCells = 8;
        public const string ContentRevision = "expedition-v1";

        public sealed class PreparedDeparture
        {
            public AtlasExplorationBundle Bundle;
            public ExpeditionStationMap Station;
            public PcgExplorationContext Context;
            public Vector3 LandingWorld;
            public string Note;
        }

        /// <summary>只捕获并检查，不修改 ExpeditionContextSlot。</summary>
        public static bool TryPrepare(Vector3 landingWorld, out PreparedDeparture prepared, out string reason,
            int radiusCells = DefaultRadiusCells, float dioramaWidth = 25.46f, int visitSeed = 0)
        {
            prepared = null;
            reason = null;

            var atlas = Object.FindObjectOfType<RegionAtlasWorld>();
            if (atlas != null)
            {
                atlas.Initialize();

                try
                {
                    if (ExpeditionStationMap.TryCapture(atlas, landingWorld, visitSeed, out var station))
                    {
                        if (!CheckFeasibility(station.Context, out reason, false)) return false;
                        prepared = new PreparedDeparture
                        {
                            Station = station,
                            Context = station.Context,
                            LandingWorld = landingWorld,
                            Note = "opening-station",
                        };
                        return true;
                    }
                }
                catch (System.Exception error)
                {
                    reason = "固定站捕获失败：" + error.Message;
                    return false;
                }

                float width = Mathf.Sqrt(3f) * atlas.Plan.hexRadius;
                float scale = dioramaWidth / Mathf.Max(1f, (2 * radiusCells + 1) * width);
                int seed = visitSeed != 0 ? visitSeed : (System.Environment.TickCount & 0x7FFFFFFF);

                AtlasExplorationBundle bundle;
                string captureError;
                try
                {
                    if (!AtlasExplorationBundle.TryCapture(atlas, landingWorld, radiusCells,
                        Vector2.zero, Vector2.up, scale, ContentRevision, seed,
                        out bundle, out captureError))
                    {
                        reason = "无法读取下车地点：" + captureError;
                        return false;
                    }
                }
                catch (System.Exception error)
                {
                    reason = "捕获下车地点失败：" + error.Message;
                    return false;
                }

                if (bundle == null || bundle.context == null)
                {
                    reason = "下车地点没有可用上下文";
                    return false;
                }
                if (!bundle.context.MapEntrySuitable)
                {
                    reason = "地图不接受该下车点：" + bundle.context.Area.Rejection;
                    return false;
                }
                if (!CheckFeasibility(bundle.context, out reason)) return false;

                prepared = new PreparedDeparture
                {
                    Bundle = bundle,
                    Context = bundle.context,
                    LandingWorld = landingWorld,
                    Note = "region-atlas-capture",
                };
                return true;
            }

            var bootstrap = Object.FindObjectOfType<PcgWorldBootstrap>();
            if (bootstrap == null || !bootstrap.IsReady || bootstrap.LocalArea == null)
            {
                reason = "沙盘还没准备好";
                return false;
            }

            float cellWidth = bootstrap.mapSystem != null && bootstrap.mapSystem.Data != null
                ? bootstrap.mapSystem.Data.CellW : 1f;
            float paperUnits = dioramaWidth / Mathf.Max(1f, (2 * radiusCells + 1) * cellWidth);
            PcgExplorationContext context;
            try
            {
                context = bootstrap.LocalArea.CaptureExploration(landingWorld, radiusCells,
                    Vector2.zero, Vector2.up, paperUnits, ContentRevision,
                    visitSeed != 0 ? visitSeed : (System.Environment.TickCount & 0x7FFFFFFF));
            }
            catch (System.Exception error)
            {
                reason = "捕获下车地点失败：" + error.Message;
                return false;
            }

            if (context == null || !context.MapEntrySuitable)
            {
                reason = "地图不接受该下车点：" + (context?.Area?.Rejection ?? "缺少上下文");
                return false;
            }
            if (!CheckFeasibility(context, out reason)) return false;

            prepared = new PreparedDeparture
            {
                Context = context,
                LandingWorld = landingWorld,
                Note = "map-capture",
            };
            return true;
        }

        /// <summary>兼容旧调用：准备并立即写入 Slot。</summary>
        public static bool TryCapture(Vector3 landingWorld, int radiusCells = DefaultRadiusCells,
            float dioramaWidth = 25.46f, int visitSeed = 0)
        {
            if (!TryPrepare(landingWorld, out var prepared, out string reason,
                    radiusCells, dioramaWidth, visitSeed))
            {
                Debug.LogWarning("[Expedition] " + reason);
                return false;
            }

            Commit(prepared);
            return true;
        }

        /// <summary>动画结束后才提交跨场景上下文。</summary>
        public static void Commit(PreparedDeparture prepared)
        {
            if (prepared == null) return;

            if (prepared.Station != null)
                ExpeditionContextSlot.SetStation(prepared.Station, prepared.LandingWorld);
            else if (prepared.Bundle != null)
                ExpeditionContextSlot.Set(prepared.Bundle, prepared.LandingWorld, prepared.Note);
            else
                ExpeditionContextSlot.Set(prepared.Context, prepared.LandingWorld, prepared.Note);
        }

        static bool CheckFeasibility(PcgExplorationContext context, out string reason, bool roadside = true)
        {
            reason = null;
            if (roadside && ExpeditionRoadsideProfile.Load().walkEveryCell)
            {
                var config=ExpeditionRoadsideProfile.Load();
                var plan=ExpeditionRoadsideLayout.Build(context,ExpeditionTerrainRules.Default(),config,
                    null,null,null,out _,out var report);
                if(plan!=null && report.Passed)return true;
                reason="此处无法安全展开步行探险："+report.Summary();
                return false;
            }
            var feasibility = ExpeditionFeasibility.Check(context);
            if (feasibility.Feasible) return true;
            reason = "此处地形过碎，无法展开探险：" + feasibility.Reason;
            return false;
        }
    }
}
