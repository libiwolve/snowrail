using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [Serializable] public sealed class PcgAbandonedRailDocument
    {
        public string schema,coordinateConvention,terrainRevision,landscapeFingerprint,sharedSurfaceFingerprint,
            curvePointsHash,curveFileSha256,stationHash,placeFingerprint,branchFingerprint;
        public bool proposed,operational;
        public Vector3 rootOffset;
        public float railTopOffset,lengthMeters,maxSampleSpacingMeters,maxGrade,maxEightMeterGrade,minHorizontalRadius,corridorHalfWidth;
        public Vector3[] worldPoints;
        public Vector2[] bridgeSpans;
        public PcgAbandonedRailJunction junction;
        public PcgAbandonedRailEndpoint endpoint;
    }
    [Serializable] public sealed class PcgAbandonedRailJunction
    {
        public string pathId;public float sArc;public Vector3 world,tangent;public int direction;
    }
    [Serializable] public sealed class PcgAbandonedRailEndpoint
    {
        public string appearancePath;public Vector3 localOffset,world,tangent;public float surfaceHeight,railTopHeight;
    }

    [CreateAssetMenu(menuName="Snowrail/沙盘表现/废弃铁路支线")]
    public sealed class PcgAbandonedRailProfile : ScriptableObject
    {
        public bool enabled=true;
        [Tooltip("包含主线岔位和实际采样点的废弃线路源；不注册可运营路线。")]
        public TextAsset routeDocument;
        public string expectedRouteSha256;
        [Tooltip("同一路线生成的模型与逐段净空；禁止用整条路线总包围清林。")]
        public PcgSiteAppearance appearance;
        public PcgRailSurfaceProfile railSurface;
        [Tooltip("可选的工业线选址来源；修改后须重新生成对应路线，不能悄悄换终点。")]
        public PcgIndustrialSpurPlan industrialPlan;
        public string expectedIndustrialPlanHash;

        public PcgAbandonedRailDocument Read()
        {
            if(!routeDocument||!appearance||!appearance.prefab||!railSurface||
                PcgPlaceSource.Hash(routeDocument.bytes)!=expectedRouteSha256)
                throw new InvalidOperationException(name+"：废弃支线曲线、模型或版本不完整。");
            var doc=JsonUtility.FromJson<PcgAbandonedRailDocument>(routeDocument.text);
            if(doc==null||(doc.schema!="snowrail-military-rail-proposal-v1"&&doc.schema!="snowrail-industrial-spur-proposal-v1")||doc.operational||!doc.proposed||
                doc.worldPoints==null||doc.worldPoints.Length<3||doc.worldPoints.Any(v=>!Finite(v))||
                doc.junction==null||doc.endpoint==null||!Finite(doc.rootOffset)||
                float.IsNaN(doc.railTopOffset)||float.IsInfinity(doc.railTopOffset)||
                Vector3.Distance(doc.worldPoints[0],doc.junction.world)>.002f||
                Vector3.Distance(doc.worldPoints.Last(),doc.endpoint.world)>.002f)
                throw new InvalidOperationException(name+"：废弃支线端点或点数组无效。");
            if(doc.schema=="snowrail-industrial-spur-proposal-v1"&&(!industrialPlan||industrialPlan.ContentFingerprint!=expectedIndustrialPlanHash||industrialPlan.terrainRevision!=doc.terrainRevision))
                throw new InvalidOperationException(name+"：工业线选址来源已改变，需重新规划。");
            if(appearance.position!=Vector3.zero||appearance.rotation!=Vector3.zero||
                appearance.zones==null||appearance.zones.Length<2||appearance.reservedCells==null||appearance.reservedCells.Length==0)
                throw new InvalidOperationException(name+"：废弃支线必须使用地图局部坐标和分段净空。");
            railSurface.Validate();return doc;
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
    }
}
