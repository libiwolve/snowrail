using System;
using System.Linq;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Keep one per consumer. SameCell has no payload: call TryReadWayside directly
    // for an exact stop position or after facts change without crossing a boundary.
    public enum AtlasWaysideChange { Unavailable, SameCell, Sampled }
    public sealed class AtlasWaysideCursor
    {
        readonly int radius;
        RegionAtlasWorld previous;
        int region,col,row;
        public AtlasWaysideCursor(int radiusCells){
            if(radiusCells<0||radiusCells>PcgLocalAreaQuery.MaximumRadiusCells)throw new ArgumentOutOfRangeException(nameof(radiusCells));
            radius=radiusCells;
        }
        public void Reset(){previous=null;}
        public AtlasWaysideChange Poll(RegionAtlasJourney journey,out AtlasWaysideReading reading,out string error){
            reading=null;error=null;
            if(!journey||!journey.world||journey.cars==null||journey.cars.Length==0||!journey.cars[0]){
                Reset();error="TrainPositionUnavailable";return AtlasWaysideChange.Unavailable;
            }
            var world=journey.world;world.Initialize();var point=journey.cars[0].position;
            if(!RegionAtlasExploration.TryLocate(world.Plan,point,radius,out int ri,out int c,out int r,out error)){
                Reset();return AtlasWaysideChange.Unavailable;
            }
            if(previous==world&&region==ri&&col==c&&row==r)return AtlasWaysideChange.SameCell;
            if(!AtlasWaysideReading.TryRead(world,point,radius,out reading,out error)){
                Reset();return AtlasWaysideChange.Unavailable;
            }
            previous=world;region=ri;col=c;row=r;return AtlasWaysideChange.Sampled;
        }
    }

    // Event and exploration authors read these local facts; they are not player notifications.
    [Serializable] public sealed class AtlasWaysideReading
    {
        public PcgLocalAreaSnapshot area;
        public string[] inhabitedHouseholds, humanTraces, railDamage;
        public string[] unusableResourcesAtCenter;
        public bool unsafeWaterAtCenter;

        public static bool TryRead(RegionAtlasWorld world,Vector3 point,int radius,out AtlasWaysideReading reading,out string error)
        {
            reading=null;
            if(!RegionAtlasExploration.TryReadArea(world,point,radius,out var area,out error))return false;
            reading=FromArea(world,area);return true;
        }

        // Reuse bundle.context.Area at a stop; no second neighbourhood selection.
        public static AtlasWaysideReading FromArea(RegionAtlasWorld world,PcgLocalAreaSnapshot area)
        {
            world.Initialize();var plan=world.Plan;
            if(area==null||area.TerrainRevision!=plan.worldId)throw new ArgumentException("沿途查询与区域快照不属于同一世界。");
            var homes=plan.sites.Where(s=>s.inhabitedHousehold).Select(s=>plan.worldId+"/"+s.id).ToHashSet();
            var center=area.Cells.Single(c=>c.CellId==area.CenterCell);
            if(!world.TryCell(center.MapLocalCenter,out _,out var cell))throw new InvalidOperationException("区域中心没有地形记录。");
            AtlasFalloutRules.Read(plan,center.MapLocalCenter,cell.natureCell,cell.water,out _,out bool unsafeWater);
            int mask=AtlasFalloutRules.UnusableResources(plan,center.MapLocalCenter,cell);
            return new AtlasWaysideReading{area=area,
                inhabitedHouseholds=area.Places.Where(p=>homes.Contains(p.PlaceId)).Select(p=>p.PlaceId).ToArray(),
                humanTraces=Ids("human-trace"),railDamage=Ids("rail-damage"),unsafeWaterAtCenter=unsafeWater,
                unusableResourcesAtCenter=plan.nature.resourceIds.Where((_,i)=>(mask&(1<<i))!=0).ToArray()};
            string[] Ids(string kind)=>area.Places.Where(p=>p.Kind==kind).Select(p=>p.PlaceId).ToArray();
        }
    }
}
