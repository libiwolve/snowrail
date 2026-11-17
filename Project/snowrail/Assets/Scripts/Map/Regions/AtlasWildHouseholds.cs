using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasWildHouseholds
    {
        public static AtlasSite[] Populate(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.wildHouseholds;if(!cfg)throw new InvalidOperationException("缺少荒野住户配置。");cfg.Validate();if(!cfg.enabledLayer)return Array.Empty<AtlasSite>();
            if(plan.sites.Any(s=>s.inhabitedHousehold))throw new InvalidOperationException("住户层已经接入，不能重复追加。");
            var nature=plan.nature;var rules=profile.nature;var field=new RegionAtlasField(plan,profile);
            var used=new HashSet<int>();var added=new List<AtlasSite>();var jobs=new HashSet<string>();
            foreach(var site in plan.sites.Where(s=>s.scale=="Dwelling")){used.Add(site.regionIndex);site.inhabitedHousehold=true;}
            // Keep populated areas and long stretches of empty country distinct. Do not put a station at a home.
            for(int slot=0;slot<cfg.maximumNew;slot++){
                var band=slot%2==0?cfg.nearRail:cfg.backcountry;
                var pool=nature.cells.Where(c=>!c.Wet&&c.suitability>=rules.minimumSuitability&&c.slope<=rules.maximumSiteSlope&&c.waterDistance<=rules.settlement.waterRange)
                    .OrderByDescending(c=>c.suitability*.55f+c.support*.2f+RegionExpeditionGenerator.Random01(plan.seed,c.id,slot,1201)*.7f).ThenBy(c=>c.id);
                AtlasSite chosen=null;
                foreach(var c in pool){
                    if(!plan.Coordinates(c.position,out int ri,out int col,out int row)||used.Contains(ri)||col<10||row<10||col>=plan.cellColumns-10||row>=plan.cellRows-10)continue;
                    if(plan.sites.Any(s=>Flat(s.position,c.position)<cfg.settlementSpacing)||plan.traces.Any(t=>Flat(t.position,c.position)<t.radius+14)||plan.reports.Any(t=>Flat(t.position,c.position)<18)||plan.sanctuaries.Any(t=>t.regionIndex==ri&&Flat(t.position,c.position)<70)||plan.springs.Any(t=>Flat(t.position,c.position)<35))continue;
                    int water=AtlasSettlementPlanner.FindWater(nature,c.id);if(water<0||plan.fallout?.zones.Any(z=>z.Fouled(water)||z.InPlume(c.position)||z.InCore(c.position))==true)continue;
                    var sources=AtlasSettlementPlanner.NearbySources(nature,c.id,rules.supportRadius);if(sources.Length==0)continue;string job=AtlasSettlementPlanner.Livelihood(nature,sources,c);
                    // A slight preference for different livelihoods; never invent a source to force variety.
                    if(chosen!=null&&jobs.Contains(job))continue;
                    float distance=AtlasLateTraceSpace.RailDistance(plan,c.position);if(distance<band.x||distance>band.y)continue;
                    float radius=profile.Template("Dwelling",job,c.id).radius;
                    if(!AtlasLateTraceSpace.Available(plan,c.position,radius+2)||!AtlasTracePlanner.Footprint(plan,field,c.position,radius+1,cfg.maximumRelief,out _,out float y))continue;
                    var pos=new Vector3(c.position.x,y,c.position.z);string name=job=="forestry"?"林边薪柴户":job=="fishing"?"冰岸渔家":job=="coal"?"山脚炭户":"荒原守炉人家";
                    chosen=new AtlasSite{id="household-n"+c.id,name=name,scale="Dwelling",livelihood=job,regionIndex=ri,position=pos,railPosition=pos,radius=radius,natureCell=c.id,waterSource=water,resourceSources=sources,suitability=c.suitability,supplyPotential=c.support,inhabitedHousehold=true,supplemental=true,supplementalRailLine=-1};
                    if(!jobs.Contains(job))break;
                }
                if(chosen==null)continue;added.Add(chosen);jobs.Add(chosen.livelihood);used.Add(chosen.regionIndex);plan.sites=plan.sites.Append(chosen).ToArray();
            }
            // No pre-war service to the new post-war homes. Keep the network's unserved index in sync.
            if(plan.UsesRailNetwork)plan.railNetwork.unservedSiteIds=plan.railNetwork.unservedSiteIds.Concat(added.Select(s=>s.id)).Distinct().OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            return added.ToArray();
        }
        static float Flat(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
    }
}
