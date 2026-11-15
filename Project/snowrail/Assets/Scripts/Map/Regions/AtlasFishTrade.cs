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
                var module=new CompactSiteModule{prefab=town?cfg.townDepot:cfg.villageBuyer};
                var buildings=profile.Template(s).modules.Select(AtlasSettlementEdges.ModuleBounds).ToArray();
                var dir=s.railPosition-s.position;dir.y=0;dir.Normalize();
                // Search the apron from its rail-facing side, leaving the central walking strip free.
                for(int step=0;step<18&&string.IsNullOrEmpty(s.fishTradeRole);step++)foreach(int sign in new[]{1,-1}){
                    var axis=Quaternion.Euler(0,sign*(38+step*8),0)*dir;
                    module.yaw=Mathf.Round(Quaternion.LookRotation(-dir).eulerAngles.y/60)*60;
                    var baseBounds=AtlasSettlementEdges.ModuleBounds(new CompactSiteModule{prefab=module.prefab,yaw=module.yaw});
                    foreach(float inset in new[]{.2f,1f,1.8f,2.6f}){
                        module.offset=axis*(s.radius-new Vector2(baseBounds.extents.x,baseBounds.extents.z).magnitude-inset);
                        var b=baseBounds;b.center+=module.offset;
                        float dx=Mathf.Abs(b.center.x)+b.extents.x,dz=Mathf.Abs(b.center.z)+b.extents.z;
                        if(dx*dx+dz*dz>s.radius*s.radius||buildings.Any(bb=>Overlaps(b,bb,.22f)))continue;
                        if(plan.settlementEdges.Any(e=>e.siteId==s.id&&Overlaps(b,new Bounds(e.position-s.position,Vector3.one*2*profile.settlementEdges.footprintRadius),.12f)))continue;
                        var center=s.position+b.center;
                        if(!plan.Coordinates(center,out int ri,out _,out _)||ri!=s.regionIndex)continue;
                        bool ok=true;
                        foreach(int x in new[]{-1,0,1})foreach(int z in new[]{-1,0,1}){
                            var pos=center+new Vector3(x*b.extents.x,0,z*b.extents.z);
                            if(!plan.Coordinates(pos,out int r,out int c,out int row)||r!=ri){ok=false;continue;}
                            var cell=field.Sample(r,c,row);
                            if(cell.water||cell.siteId!=s.id||field.RailDistance(pos)<3||!string.IsNullOrEmpty(cell.traceId))ok=false;
                        }
                        if(!ok)continue;
                        s.fishTradeRole=town?Depot:Buyer;s.tradePartnerId=partner.id;s.tradeOffset=module.offset;s.tradeYaw=module.yaw;s.fishHaulCells=haul;break;
                    }
                    if(!string.IsNullOrEmpty(s.fishTradeRole))break;
                }
                Debug.Log("Fish trade: "+s.id+" dry haul="+haul.Length+" placement="+(s.fishTradeRole??"none"));
            }
        }
        static bool Overlaps(Bounds a,Bounds b,float gap)=>Mathf.Abs(a.center.x-b.center.x)<a.extents.x+b.extents.x+gap&&
            Mathf.Abs(a.center.z-b.center.z)<a.extents.z+b.extents.z+gap;
    }
}
