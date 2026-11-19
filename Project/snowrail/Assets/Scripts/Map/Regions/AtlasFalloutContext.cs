using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasFalloutCellContext
    {
        public int cellId;public string band,sourceId;public bool waterUnsafe;
        public string[] unusableResourceIds;
    }
    [Serializable] public sealed class AtlasFalloutContext
    {
        public string format="snowrail.fallout-context";public int schemaVersion=1;
        public string worldId,areaId,status;
        public AtlasFalloutCellContext[] cells;public AtlasSupplyClosure[] supplyClosures;
        public string[] unsupported={"dynamicWeatherTransport","dose","decay","purification","alternativeSupply","resourceYield","npcOccupancy"};
        public static AtlasFalloutContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            world.Initialize();area.Validate();var plan=world.Plan;
            if(area.Area.TerrainRevision!=plan.worldId)throw new ArgumentException("污染与探险区域来自不同世界");
            var context=new AtlasFalloutContext{worldId=plan.worldId,areaId=area.Area.AreaId,status=plan.fallout==null?"Unavailable":"StaticLocalFalloutAndWater"};
            context.cells=area.Area.Cells.Select(c=>{
                if(!world.TryCell(c.MapLocalCenter,out _,out var fact))throw new InvalidOperationException("污染查询越界");
                var band=AtlasFalloutRules.Read(plan,c.MapLocalCenter,fact.natureCell,fact.water,out var source,out bool wet);
                int mask=AtlasFalloutRules.UnusableResources(plan,c.MapLocalCenter,fact);
                return new AtlasFalloutCellContext{cellId=c.CellId,band=band.ToString(),sourceId=source,waterUnsafe=wet,
                    unusableResourceIds=plan.nature.resourceIds.Where((id,i)=>(mask&(1<<i))!=0).ToArray()};
            }).ToArray();
            context.supplyClosures=(plan.fallout?.closures??Array.Empty<AtlasSupplyClosure>()).Where(s=>area.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+s.siteId)).ToArray();
            // Consumers may edit their copy without changing the saved world's supply records.
            return JsonUtility.FromJson<AtlasFalloutContext>(JsonUtility.ToJson(context));
        }
        public string ToJson()=>JsonUtility.ToJson(this,true);
    }
}
