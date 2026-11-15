using System;
using System.Linq;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Regions
{
    // Included in exploration bundle v3; also callable independently. References describe map facts,
    // not player knowledge, actual inventories or a verified route to the potential partner.
    [Serializable] public sealed class AtlasTradeContext
    {
        public string format="snowrail.trade-context";public int schemaVersion=1;
        public string worldId,areaId;
        public AtlasTradePlace[] places=Array.Empty<AtlasTradePlace>();
        public static AtlasTradeContext Capture(RegionAtlasWorld world,PcgExplorationContext area){
            if(area.Area.TerrainRevision!=world.Plan.worldId)throw new ArgumentException("贸易上下文与世界不一致。");
            var plan=world.Plan;var ids=area.Area.Places.Select(p=>p.PlaceId).ToHashSet();
            return new AtlasTradeContext{worldId=plan.worldId,areaId=area.Area.AreaId,places=plan.sites
                .Where(s=>ids.Contains(plan.worldId+"/"+s.id)&&(!string.IsNullOrEmpty(s.fishTradeRole)||s.commodityTrade!=null&&!string.IsNullOrEmpty(s.commodityTrade.commodity)))
                .Select(s=>{
                    bool fish=!string.IsNullOrEmpty(s.fishTradeRole);var t=s.commodityTrade;
                    int resource=Array.IndexOf(plan.nature.resourceIds,fish?"fish":t.commodity);
                    return new AtlasTradePlace{siteId=s.id,placeId=plan.worldId+"/"+s.id,commodity=fish?"fish":t.commodity,
                        role=fish?s.fishTradeRole:t.role,potentialPartnerId=fish?s.tradePartnerId:t.partnerSiteId,
                        sourceCells=fish?s.resourceSources.Where(i=>resource>=0&&(plan.nature.cells[i].resources&(1<<resource))!=0).ToArray():(int[])t.sourceCells.Clone(),
                        haulCells=(int[])(fish?s.fishHaulCells:t.haulCells).Clone(),supplySuspended=AtlasFalloutRules.Closure(plan,s.id)!=null};
                }).ToArray()};
        }
    }
    [Serializable] public sealed class AtlasTradePlace
    {
        public string siteId,placeId,commodity,role,potentialPartnerId;
        // Global coarse resource IDs and global fine-cell local haul path; not restricted to snapshot bounds.
        public int[] sourceCells,haulCells;
        public bool supplySuspended;
        public string inventoryStatus="Unknown",partnerRouteStatus="NotVerified";
    }
}
