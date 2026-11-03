// =============================================================================
//  ExpeditionLandmarks.cs —— 节点地标的「占位」几何（纯数据，不引用 UnityEngine）
//  归属：Scripts/Exploration/
//
//  一个节点在画面上占三块地方：
//    ① 令牌：纸色圆 + 墨环（半径 0.40 / 端点 0.50）；
//    ② POI 建筑插画：立在令牌北侧 0.25，**墨迹**矩形（宽窄取决于选中的那张图）；
//    ③ 地名名牌：令牌南侧 0.66，1.78 × 0.334。
//  2026-10-26 之前，禁放区只认一个半径 1.0 的圆：于是树丛会长进建筑里、
//  岩石压住名牌、山体贴图盖在令牌上。这里把三块地方显式量出来，当成**地标禁放区**，
//  道具/山湖/雪堆都按它避让（规则 R13）。
//
//  ★ 尺寸常量是「表现层唯一真相」：生成器摆令牌/POI/名牌也用这里的值，
//    两边不会各写一套数字。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    /// <summary>一个节点在地图本地坐标里占的三块矩形/圆。</summary>
    public struct ExpeditionLandmarkSpec
    {
        public string NodeId;
        public float X;
        public float Z;
        /// <summary>令牌半径（纸色圆底 + 墨环）。</summary>
        public float MarkerRadius;

        /// <summary>POI 建筑：墨迹矩形（水平中心 / 半宽 / 墨迹底 z / 墨迹高）。</summary>
        public float PoiCenterX;
        public float PoiHalfWidth;
        public float PoiBaseZ;
        public float PoiInkHeight;

        /// <summary>地名名牌：以节点为中心的扁矩形，整体在令牌南侧。</summary>
        public float LabelCenterX;
        public float LabelCenterZ;
        public float LabelHalfWidth;
        public float LabelHalfHeight;

        public float PoiTopZ { get { return PoiBaseZ + PoiInkHeight; } }
    }

    public static class ExpeditionLandmarks
    {
        // ---- 表现层尺寸（生成器与禁放区共用）----
        public const float MarkerRadiusNormal = 0.40f;
        public const float MarkerRadiusEndpoint = 0.50f;
        public const float MarkerY = 0.032f;

        public const float PoiHeightNormal = 1.40f;
        public const float PoiHeightEndpoint = 1.85f;
        /// <summary>POI 精灵底边在令牌北侧多远（贴图底边，不是墨迹底）。</summary>
        public const float PoiBaseOffsetZ = 0.25f;
        public const float PoiY = 0.030f;

        public const float LabelWidth = 1.78f;
        public const float LabelHeight = 0.334f;
        public const float LabelOffsetZ = -0.66f;
        public const float LabelY = 0.038f;

        // ---- 禁放余量 ----
        /// <summary>道具的「脚」离令牌墨环至少留这么宽（否则像从令牌里长出来）。</summary>
        public const float PropMarkerGap = 0.12f;
        /// <summary>道具/建筑之间的最小缝。</summary>
        public const float PropRectGap = 0.08f;
        /// <summary>山/湖贴图离节点令牌的最小距离（节点不该站在山坡上）。</summary>
        public const float FeatureMarkerGap = 0.35f;

        /// <summary>按节点 + biome + POI 种类算出所有地标占位。</summary>
        public static List<ExpeditionLandmarkSpec> Build(
            IList<ExpeditionNodeSpec> nodes,
            ExpeditionBiome[] biomes,
            byte[] poiKinds,
            ExpeditionTerrainRules rules)
        {
            var result = new List<ExpeditionLandmarkSpec>(nodes != null ? nodes.Count : 0);
            if (nodes == null) return result;

            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                bool endpoint = n.IsStart || n.IsGoal;
                int poi = poiKinds != null && i < poiKinds.Length ? poiKinds[i] : ExpeditionPoiKinds.Camp;
                var art = ExpeditionArtMetrics.Poi(poi);
                float quad = endpoint ? PoiHeightEndpoint : PoiHeightNormal;

                result.Add(new ExpeditionLandmarkSpec
                {
                    NodeId = n.Id,
                    X = n.X,
                    Z = n.Z,
                    MarkerRadius = endpoint ? MarkerRadiusEndpoint : MarkerRadiusNormal,
                    PoiCenterX = n.X + art.CenterShift(quad),
                    PoiHalfWidth = art.FootprintHalfWidth(quad),
                    PoiBaseZ = n.Z + PoiBaseOffsetZ + art.GroundShift(quad),
                    PoiInkHeight = art.InkWorldHeight(quad),
                    LabelCenterX = n.X,
                    LabelCenterZ = n.Z + LabelOffsetZ,
                    LabelHalfWidth = LabelWidth * 0.5f,
                    LabelHalfHeight = LabelHeight * 0.5f,
                });
            }
            return result;
        }

        // ------------------------------------------------------------------
        //  道具：只查「脚」的位置（树/树丛的树冠允许压到房子后面，
        //  渲染按 z 排序，前后关系是对的；但树干不能插在令牌/房子/名牌里）
        // ------------------------------------------------------------------
        public static bool BlocksPropBase(List<ExpeditionLandmarkSpec> landmarks, float x, float z)
        {
            if (landmarks == null) return false;
            for (int i = 0; i < landmarks.Count; i++)
            {
                var l = landmarks[i];
                float dx = l.X - x, dz = l.Z - z;
                float markerR = l.MarkerRadius + PropMarkerGap;
                if (dx * dx + dz * dz < markerR * markerR) return true;

                if (x > l.PoiCenterX - l.PoiHalfWidth - PropRectGap
                    && x < l.PoiCenterX + l.PoiHalfWidth + PropRectGap
                    && z > l.PoiBaseZ - PropRectGap
                    && z < l.PoiTopZ + PropRectGap) return true;

                if (Math.Abs(x - l.LabelCenterX) < l.LabelHalfWidth + PropRectGap
                    && Math.Abs(z - l.LabelCenterZ) < l.LabelHalfHeight + PropRectGap) return true;
            }
            return false;
        }

        /// <summary>岩石/小屋这类「有实体宽度」的道具：按墨迹矩形避让。</summary>
        public static bool BlocksPropRect(List<ExpeditionLandmarkSpec> landmarks, float x, float z,
                                          float halfWidth, float height)
        {
            if (landmarks == null) return false;
            if (halfWidth < 0f) halfWidth = 0f;
            float x0 = x - halfWidth, x1 = x + halfWidth;
            float z0 = z, z1 = z + height;

            for (int i = 0; i < landmarks.Count; i++)
            {
                var l = landmarks[i];
                float dx = l.X - x, dz = l.Z - z;
                float markerR = l.MarkerRadius + PropMarkerGap + halfWidth;
                if (dx * dx + dz * dz < markerR * markerR) return true;

                if (x1 > l.PoiCenterX - l.PoiHalfWidth - PropRectGap
                    && x0 < l.PoiCenterX + l.PoiHalfWidth + PropRectGap
                    && z1 > l.PoiBaseZ - PropRectGap
                    && z0 < l.PoiTopZ + PropRectGap) return true;

                if (Math.Abs(x - l.LabelCenterX) < l.LabelHalfWidth + PropRectGap + halfWidth
                    && z1 > l.LabelCenterZ - l.LabelHalfHeight - PropRectGap
                    && z0 < l.LabelCenterZ + l.LabelHalfHeight + PropRectGap) return true;
            }
            return false;
        }

        /// <summary>山/湖贴图的墨迹矩形：只要盖住节点令牌（含余量）就不行。</summary>
        public static bool BlocksFeatureRect(List<ExpeditionLandmarkSpec> landmarks,
                                             float x0, float x1, float z0, float z1)
        {
            if (landmarks == null) return false;
            for (int i = 0; i < landmarks.Count; i++)
            {
                var l = landmarks[i];
                float m = l.MarkerRadius + FeatureMarkerGap;
                if (l.X > x0 - m && l.X < x1 + m && l.Z > z0 - m && l.Z < z1 + m) return true;
            }
            return false;
        }
    }
}
