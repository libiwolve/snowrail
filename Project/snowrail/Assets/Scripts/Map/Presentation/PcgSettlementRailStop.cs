using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/聚落轨旁停靠点")]
    public sealed class PcgSettlementRailStop:ScriptableObject
    {
        public PcgWorldRecipe world;
        public PcgPlaceSource places;
        public string placeId,stationId,pathId,displayName;
        public string terrainRevision,curveHash,landscapeFingerprint;
        public int settlementCell;
        public Vector3 settlementPosition;
        public float stopArc,platformStart,platformEnd,floorAboveRail;
        public Vector3[] accessPath=Array.Empty<Vector3>();
        [Tooltip("实际停靠设施的地图局部包围；下车查询避开它们，通行带不按整站台封闭。")]
        public Bounds[] accessObstacles=Array.Empty<Bounds>();
        [Tooltip("停靠台与入镇路共用的外观、分段占地及排树来源。")]
        public PcgSiteAppearance appearance;

        public void Validate(PcgWorldRecipe expected,string expectedCurve,string expectedLandscape)
        {
            if(!world||world!=expected||!places||!appearance||!appearance.prefab||appearance.zones.Length==0||
                string.IsNullOrWhiteSpace(stationId)||string.IsNullOrWhiteSpace(pathId)||
                world.mapSource.Revision!=terrainRevision||curveHash!=expectedCurve||landscapeFingerprint!=expectedLandscape||
                !Finite(stopArc)||!Finite(platformStart)||!Finite(platformEnd)||!Finite(floorAboveRail)||floorAboveRail<0||
                platformStart<0||stopArc<platformStart||stopArc>platformEnd||platformEnd<=platformStart||accessPath.Length<2)
                throw new InvalidOperationException("聚落停靠点缺少同源位置、外观或步行连接："+name);
            var binding=places.bindings.Single(b=>b.placeId==placeId);
            if(accessObstacles==null||accessObstacles.Any(b=>!Finite(b.center.x)||!Finite(b.center.y)||!Finite(b.center.z)||
                !Finite(b.size.x)||!Finite(b.size.y)||!Finite(b.size.z)||b.size.x<=0||b.size.y<=0||b.size.z<=0))
                throw new InvalidOperationException("停靠设施占地无效："+name);
            if(!binding.appearance||binding.appearance.centerCell!=settlementCell||Vector3.Distance(binding.appearance.position,settlementPosition)>.002f||
                accessPath.Any(p=>!Finite(p.x)||!Finite(p.y)||!Finite(p.z)))
                throw new InvalidOperationException("聚落已迁移或停靠路径无效，请重新拟合："+placeId);
        }
        public PcgWorldStation Resolve(PcgWorldBootstrap boot,bool terminal)
        {
            Validate(boot.world,boot.expectedCurveHash,boot.expectedLandscapeFingerprint);
            if(places!=boot.places||!boot.mapSystem.Data.Layout.TryGetPlace(placeId,out var place)||place.CenterCell!=settlementCell)
                throw new InvalidOperationException("停靠点目的地尚未登记到当前地图。");
            return new PcgWorldStation(new PcgStationTable.Entry{siteId=placeId,stationId=stationId,pathId=pathId,name=displayName,
                centerCell=settlementCell,direction=1,stopS=stopArc,platformStartS=platformStart,platformEndS=platformEnd,
                platformSurfaceAboveRail=floorAboveRail,terminal=terminal,mapRevision=terrainRevision});
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }
}
