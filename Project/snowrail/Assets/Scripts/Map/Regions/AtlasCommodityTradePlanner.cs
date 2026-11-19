using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasCommodityTradePlanner
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.commodityTrade;if(!cfg.enabledLayer)return;
            int resource=Array.IndexOf(plan.nature.resourceIds,cfg.commodity);
            if(resource<0)throw new InvalidOperationException("收购商品不在自然资源定义中："+cfg.commodity);
            int count=plan.sites.Count(s=>s.commodityTrade!=null&&!string.IsNullOrEmpty(s.commodityTrade.commodity));
            foreach(var s in plan.sites.Where(s=>s.livelihood==cfg.livelihood&&(s.scale=="Village"||s.scale=="Town"))
                .OrderBy(s=>s.scale=="Village"?0:1).ThenBy(s=>s.natureCell)){
                if(count>=cfg.maximumSites)break;
                if(s.commodityTrade!=null&&!string.IsNullOrEmpty(s.commodityTrade.commodity)||AtlasFalloutRules.Closure(plan,s.id)!=null||
                    AtlasTracePlanner.Horizontal(s.position,s.railPosition)>cfg.stationReach)continue;
                var sources=s.resourceSources.Where(i=>(plan.nature.cells[i].resources&(1<<resource))!=0&&
                    !(plan.fallout?.zones.Any(z=>z.InPlume(plan.nature.cells[i].position)||z.InCore(plan.nature.cells[i].position))??false)).ToArray();
                if(sources.Length==0)continue;
                var partner=plan.sites.Where(t=>t!=s&&t.livelihood!=s.livelihood&&t.livelihood!="shelter"&&t.resourceSources.Length>0&&
                    AtlasFalloutRules.Closure(plan,t.id)==null&&AtlasTracePlanner.Horizontal(s.position,t.position)<=cfg.partnerReach)
                    .OrderBy(t=>AtlasTracePlanner.Horizontal(s.position,t.position)).ThenBy(t=>t.natureCell).FirstOrDefault();
                if(partner==null)continue;
                var line=AtlasStationAccess.ServingLine(plan,s.id);if(line==null)continue;
                var field=new RegionAtlasField(plan,profile);var haul=AtlasShortHaul.Find(plan,field,s,line,cfg.haulLength);if(haul==null)continue;
                var module=AtlasTradeApron.Find(plan,profile,field,s,cfg.collectionYard);if(module==null)continue;
                s.commodityTrade=new AtlasCommodityTrade{commodity=cfg.commodity,role="ResourceCollectionYard",partnerSiteId=partner.id,
                    sourceCells=sources,haulCells=haul,offset=module.offset,yaw=module.yaw};count++;
            }
        }
    }
}
