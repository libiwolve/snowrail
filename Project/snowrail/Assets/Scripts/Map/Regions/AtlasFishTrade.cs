using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasFishTrade
    {
        public const string Buyer="FishCollectionShed",Depot="FishFreightDepot";
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasSite only=null){
            var cfg=profile.fishTrade;if(!cfg.enabledLayer)return;
            var field=new RegionAtlasField(plan,profile);
            int fish=Array.IndexOf(plan.nature.resourceIds,"fish");
            if(fish<0)throw new InvalidOperationException("鱼货贸易启用但自然资源中缺少 fish。");
            foreach(var s in plan.sites.Where(s=>(only==null||s==only)&&s.supplemental&&s.livelihood=="fishing"&&(s.scale=="Town"||s.scale=="Village"))){
                if(AtlasFalloutRules.Closure(plan,s.id)!=null||AtlasTracePlanner.Horizontal(s.position,s.railPosition)>cfg.stationReach)continue;
                if(!s.resourceSources.Any(i=>(plan.nature.cells[i].resources&(1<<fish))!=0&&
                    !(plan.fallout?.zones.Any(z=>z.Fouled(i)||z.InPlume(plan.nature.cells[i].position)||z.InCore(plan.nature.cells[i].position))??false)))continue;
                var line=AtlasStationAccess.ServingLine(plan,s.id);
                if(line==null)continue;
                var haul=AtlasShortHaul.Find(plan,field,s,line,cfg.haulLength);
                if(haul==null){Debug.Log("Fish trade: no dry haul to rail at "+s.id);continue;}
                var partner=plan.sites.Where(t=>t!=s&&t.livelihood!=s.livelihood&&t.livelihood!="shelter"&&t.resourceSources.Length>0&&
                    AtlasFalloutRules.Closure(plan,t.id)==null&&AtlasTracePlanner.Horizontal(s.position,t.position)<=cfg.partnerReach)
                    .OrderBy(t=>AtlasTracePlanner.Horizontal(s.position,t.position)).ThenBy(t=>t.natureCell).FirstOrDefault();
                if(partner==null)continue;
                bool town=s.scale=="Town";
                var module=AtlasTradeApron.Find(plan,profile,field,s,town?cfg.townDepot:cfg.villageBuyer);
                if(module!=null){s.fishTradeRole=town?Depot:Buyer;s.tradePartnerId=partner.id;s.tradeOffset=module.offset;s.tradeYaw=module.yaw;s.fishHaulCells=haul;}
                Debug.Log("Fish trade: "+s.id+" dry haul="+haul.Length+" placement="+(s.fishTradeRole??"none"));
            }
        }
    }
}
