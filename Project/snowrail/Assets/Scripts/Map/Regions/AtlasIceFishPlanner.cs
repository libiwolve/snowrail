using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasIceFishPlanner
    {
        public static AtlasIceFish[] Select(RegionAtlasPlan p,RegionAtlasProfile profile){
            var cfg=profile.iceFish;if(!cfg.enabledLayer||cfg.maximumPlaces==0)return Array.Empty<AtlasIceFish>();
            int fish=Array.IndexOf(p.nature.resourceIds,"fish");if(fish<0)throw new InvalidOperationException("捕鱼点启用但自然资源缺少 fish。");
            var result=new List<AtlasIceFish>();var field=new RegionAtlasField(p,profile);int width=p.regionColumns*p.cellColumns;
            foreach(var site in p.sites.Where(s=>s.livelihood=="fishing"&&(s.scale=="Town"||s.scale=="Village")).OrderBy(s=>s.regionIndex).ThenBy(s=>s.natureCell)){
                if(AtlasFalloutRules.Closure(p,site.id)!=null)continue;
                var resources=site.resourceSources.Where(i=>(p.nature.cells[i].resources&(1<<fish))!=0).ToArray();if(resources.Length==0)continue;
                if(!p.Coordinates(site.position,out int sri,out int sc,out int sz))continue;
                int range=Mathf.CeilToInt(cfg.settlementReach/p.hexRadius);
                float best=float.PositiveInfinity;AtlasIceFish choice=null;
                for(int dz=-range;dz<=range;dz++)for(int dx=-range;dx<=range;dx++){
                    var q=p.CellPosition(sri,sc+dx,sz+dz,0);float dist=AtlasTracePlanner.Horizontal(q,site.position);
                    if(dist<site.radius+2||dist>cfg.settlementReach||!p.Coordinates(q,out int ri,out int c,out int z)||
                        result.Any(v=>AtlasTracePlanner.Horizontal(q,v.position)<cfg.placeSpacing))continue;
                    var f=field.Sample(ri,c,z);if(!f.water||!f.frozen||f.river||!p.nature.cells[f.natureCell].lake||
                        field.RailDistance(q)<5||!string.IsNullOrEmpty(f.springId)||!string.IsNullOrEmpty(f.impactId)||!string.IsNullOrEmpty(f.sanctuaryId)||
                        (p.fallout?.zones.Any(v=>v.Fouled(f.natureCell)||v.InPlume(q))??false))continue;
                    int source=resources.OrderBy(i=>AtlasTracePlanner.Horizontal(q,p.nature.cells[i].position)).First();
                    if(AtlasTracePlanner.Horizontal(q,p.nature.cells[source].position)>cfg.resourceReach)continue;
                    q.y=f.height;
                    if(f.height-f.groundHeight<.38f)continue;
                    for(int k=0;k<6;k++){
                        float angle=k*Mathf.PI/3;var bank=q+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*p.hexRadius*Mathf.Sqrt(3);
                        if(!p.Coordinates(bank,out int br,out int bc,out int bz)||br!=ri)continue;
                        var dry=field.Sample(br,bc,bz);
                        if(dry.water||dry.tree||!string.IsNullOrEmpty(dry.siteId)||!string.IsNullOrEmpty(dry.traceId)||
                            !string.IsNullOrEmpty(dry.impactId)||!string.IsNullOrEmpty(dry.reportId)||!string.IsNullOrEmpty(dry.routeDamageId)||
                            !string.IsNullOrEmpty(dry.sanctuaryId)||dry.sanctuaryRoad||dry.sanctuaryRidge||
                            Mathf.Abs(dry.height-f.height)>1.25f||field.RailDistance(bank)<5)continue;
                        bank.y=dry.height;
                        if(p.traces.Any(t=>AtlasTracePlanner.Horizontal(bank,t.position)<t.radius+3)||
                            p.linePoles.Any(t=>AtlasTracePlanner.Horizontal(bank,t.foot)<2))continue;
                        float score=dist+Mathf.Abs(dry.height-f.height)*5;
                        if(score>=best)continue;best=score;
                        choice=new AtlasIceFish{id="ice-fish-"+site.natureCell,siteId=site.id,regionIndex=ri,
                            centerCell=(p.regions[ri].z*p.cellRows+z)*width+p.regions[ri].x*p.cellColumns+c,
                            bankCell=(p.regions[br].z*p.cellRows+bz)*width+p.regions[br].x*p.cellColumns+bc,
                            sourceCell=f.natureCell,fishSource=source,position=q,bank=bank,radius=p.hexRadius*cfg.openingRadius,
                            yaw=Quaternion.LookRotation(bank-q).eulerAngles.y};
                    }
                }
                if(choice!=null)result.Add(choice);
                if(result.Count>=cfg.maximumPlaces)break;
            }return result.ToArray();
        }
    }
}
