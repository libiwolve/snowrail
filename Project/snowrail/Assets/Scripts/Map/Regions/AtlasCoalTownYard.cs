using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // An industrial outlying site belongs to an existing coal town. Its terrain and exploration
    // footprint use the existing place/trace pipeline, while its track uses the saved rail graph.
    public static class AtlasCoalTownYard
    {
        public static void Populate(RegionAtlasPlan p,RegionAtlasProfile profile){
            var cfg=profile.mineSiding;
            if(!cfg.enabledLayer||!profile.traces.enabled||p.mineSidings.Length!=0||p.sites.Any(s=>s.majorFuelDepot))return;
            var rule=profile.traces.rules.SingleOrDefault(r=>r.condition==AtlasTraceCondition.CoalTownYard);
            if(!rule)return;
            int coal=Array.IndexOf(p.nature.resourceIds,"coal");if(coal<0)return;
            bool Ore(int id)=>(p.nature.cells[id].resources&(1<<coal))!=0&&!p.nature.cells[id].Wet;
            var field=new RegionAtlasField(p,profile);var lines=p.RailLines().ToArray();
            foreach(var site in p.sites.Where(s=>s.livelihood=="coal"&&(s.scale=="Town"||s.scale=="City")&&AtlasFalloutRules.Closure(p,s.id)==null)
                .OrderByDescending(s=>s.resourceSources.Count(Ore)).ThenBy(s=>s.id,StringComparer.Ordinal)){
                var line=AtlasStationAccess.ServingLine(p,site.id);int lineIndex=Array.IndexOf(lines,line);
                if(lineIndex<0)continue;
                int limit=line.Length;
                foreach(var leg in p.legs)for(int k=0;k<3;k++)if(ReferenceEquals(leg.Branch(k),line)&&leg.BreakArc(k)>0)
                    limit=leg.DriveLine(k).Length-1; // no joins past a known break
                var sites=p.nature.cells.Where(c=>!c.Wet&&c.slope<=rule.maximumSlope&&
                    Flat(c.position,site.position)>=rule.settlementDistance.x&&Flat(c.position,site.position)<=rule.settlementDistance.y)
                    .Select(c=>new{c,ore=new[]{c.id}.Concat(c.neighbours).Where(Ore).ToArray()})
                    .Where(x=>x.ore.Length>0).OrderByDescending(x=>x.ore.Length).ThenBy(x=>Flat(x.c.position,site.position)).ThenBy(x=>x.c.id);
                foreach(var item in sites){
                    var c=item.c;var pos=c.position;
                    if(!p.Coordinates(pos,out int region,out _,out _)||!AtlasLateTraceSpace.Available(p,pos,rule.radius)||
                        p.sites.Any(s=>Flat(s.position,pos)<s.radius+rule.radius+4)||
                        p.traces.Any(t=>Flat(t.position,pos)<t.radius+rule.radius+3)||
                        (p.fallout?.zones.Any(z=>z.InCore(pos)||z.InPlume(pos))??false))continue;
                    var access=line.Take(limit).OrderBy(v=>Flat(v,pos)).First();
                    float reach=Flat(access,pos);
                    if(reach<rule.railDistance.x||reach>rule.railDistance.y||Mathf.Abs(access.y-pos.y)>cfg.maxLength*cfg.maxGrade||
                        !AtlasTracePlanner.Footprint(p,field,pos,rule.radius,rule.maximumFootprintRelief,out var footprint,out float y))continue;
                    pos.y=y;int variant=c.id%rule.variants.Length;
                    for(int k=0;k<6;k++){
                        float yaw=60*k;var rot=Quaternion.Euler(0,yaw,0);
                        var bounds=AtlasSettlementEdges.ModuleBounds(new CompactSiteModule{prefab=rule.variants[variant],scale=1,yaw=yaw});
                        var dock=pos+rot*rule.loadingEnd;var heading=rot*new Vector3(cfg.arrivalHeading.x,0,cfg.arrivalHeading.y).normalized;
                        var siding=AtlasMineSidings.Find(p,profile,field,line,lineIndex,access,dock,heading,pos,rule.radius,new[]{bounds},site.id,false,limit);
                        if(siding==null)continue;
                        // Grading a work yard levels its footprint. Its own branch must still clear that final surface.
                        if(siding.points.Any(v=>Flat(v,pos)<rule.radius&&v.y<y+.12f))continue;
                        var trace=new AtlasTrace{id="coal-yard-"+site.id,ruleId=rule.id,name=rule.displayName,scenario=rule.scenario,
                            explorationHooks=(string[])rule.explorationHooks.Clone(),relatedSiteId=site.id,
                            relatedLegId=p.legs.FirstOrDefault(l=>ReferenceEquals(l.spur,line)||ReferenceEquals(l.north,line)||ReferenceEquals(l.south,line)||ReferenceEquals(l.approach,line)||ReferenceEquals(l.departure,line))?.id,
                            regionIndex=region,natureCell=c.id,resourceSourceCell=item.ore[0],uphillSourceCell=-1,waterSourceCell=-1,
                            position=pos,altitude=c.bed,slope=c.slope,yaw=yaw,waterDistance=c.waterDistance,radius=rule.radius,variant=variant,
                            railDistance=reach,settlementDistance=Flat(pos,site.position),contentSeed=unchecked(p.seed*31+c.id),footprintCells=footprint};
                        p.traces=p.traces.Append(trace).ToArray();p.mineSidings=new[]{siding};return;
                    }
                }
            }
        }
        static float Flat(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
    }
}
