using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasSettlementExpansion
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile,bool seekDepot=false){
            var cfg=profile.expansion;if(!cfg.enabledLayer)return;
            if(seekDepot&&(!profile.fishTrade.enabledLayer||!profile.fishTrade.allowAdditionalDepotTown||plan.sites.Any(s=>s.fishTradeRole==AtlasFishTrade.Depot)))return;
            var sites=plan.sites.ToList();int coal=Array.IndexOf(plan.nature.resourceIds,"coal");
            int CoalCount(int[] sources)=>coal<0?0:sources.Count(i=>(plan.nature.cells[i].resources&(1<<coal))!=0);
            int existingCoal=sites.Where(s=>s.livelihood=="coal").Select(s=>CoalCount(s.resourceSources)).DefaultIfEmpty(0).Max();
            var candidates=plan.nature.cells.Where(c=>!c.Wet&&c.suitability>=cfg.minimumSuitability&&c.slope<=profile.nature.maximumSiteSlope&&
                c.waterDistance<=profile.nature.settlement.waterRange)
                .Select(c=>new {cell=c,sources=AtlasSettlementPlanner.NearbySources(plan.nature,c.id,profile.nature.supportRadius)}).ToArray();
            var requests=new List<string>();if(cfg.majorMine)requests.Add("Mine");
            requests.AddRange(Enumerable.Repeat("Town",cfg.towns));requests.AddRange(Enumerable.Repeat("Village",cfg.villages));
            if(seekDepot){requests.Clear();requests.Add("Town");}
            foreach(string request in requests){
                var field=new RegionAtlasField(plan,profile);
                var sorted=candidates.OrderByDescending(c=>request=="Mine"?CoalCount(c.sources)*10+c.cell.support:c.cell.suitability*.65f+c.cell.support*.35f).ThenBy(c=>c.cell.id);
                foreach(var entry in sorted){
                    var c=entry.cell;int coalSources=CoalCount(entry.sources);bool major=request=="Mine";
                    if(major&&coalSources<=existingCoal)continue;
                    string scale=major?"City":request,job=major?"coal":AtlasSettlementPlanner.Livelihood(plan.nature,entry.sources,c);
                    if(seekDepot&&job!="fishing")continue;
                    float railLimit=major?cfg.mineRailDistance:cfg.maximumRailDistance;
                    if(seekDepot)railLimit=Mathf.Min(railLimit,profile.fishTrade.stationReach);
                    var template=major?cfg.mine:profile.Template(scale,job,c.id);float radius=template.radius;
                    if(seekDepot&&(plan.linePoles.Any(t=>AtlasTracePlanner.Horizontal(t.foot,c.position)<radius+6||
                        t.fallen&&AtlasTracePlanner.Horizontal(t.fallenTip,c.position)<radius+6)||
                        plan.turnouts.Any(t=>AtlasTracePlanner.Horizontal(t.position,c.position)<radius+6)||
                        (plan.fallout?.closures.Any(t=>t.hasMarker&&AtlasTracePlanner.Horizontal(t.marker,c.position)<radius+6)??false)))continue;
                    if(sites.Any(s=>AtlasTracePlanner.Horizontal(s.position,c.position)<Mathf.Max(cfg.settlementSpacing,s.radius+radius+20)))continue;
                    if(plan.traces.Any(t=>AtlasTracePlanner.Horizontal(t.position,c.position)<radius+t.radius+20))continue;
                    if(plan.reports.Any(t=>AtlasTracePlanner.Horizontal(t.position,c.position)<radius+12))continue;
                    // The terrain sampler deliberately only searches rails within 35 units.
                    // New off-track sites need an actual nearest point on the complete saved lines.
                    var access=plan.RailLines().Select((l,i)=>new{line=l,index=i}).Where(x=>x.line.Length>1)
                        .Select(x=>new{point=Nearest(x.line,c.position),x.index})
                        .OrderBy(x=>AtlasTracePlanner.Horizontal(x.point,c.position)).First();
                    var port=access.point;
                    float rail=AtlasTracePlanner.Horizontal(port,c.position);if(rail<radius+5||rail>railLimit||plan.InRailGap(c.position))continue;
                    if(!plan.Coordinates(c.position,out int region,out _,out _))continue;
                    if(!AtlasTracePlanner.Footprint(plan,field,c.position,radius,major?cfg.mineRelief:cfg.maximumRelief,out _,out float y))continue;
                    int water=AtlasSettlementPlanner.FindWater(plan.nature,c.id);if(water<0)continue;
                    if(seekDepot&&(plan.fallout?.zones.Any(z=>z.Fouled(water)||z.InPlume(c.position)||z.InCore(c.position))??false))continue;
                    // Keep fixed places and routes. A new settlement uses the nearest existing rail access.
                    if(AtlasTracePlanner.Horizontal(port,c.position)>railLimit||Mathf.Abs(port.y-y)>4||plan.InRailGap(port))continue;
                    string identity=job=="coal"?"矿业":job=="forestry"?"林业":job=="fishing"?"渔业":"荒野";
                    var site=new AtlasSite{id="site-extra-n"+c.id,name=major?"煤脉大矿场":identity+(scale=="Town"?"镇":"村"),scale=scale,livelihood=job,
                        position=new Vector3(c.position.x,y,c.position.z),railPosition=port,radius=radius,regionIndex=region,natureCell=c.id,
                        waterSource=water,resourceSources=entry.sources,suitability=c.suitability,supplyPotential=c.support,
                        supplemental=true,majorFuelDepot=major,coalSourceCount=coalSources,supplementalRailLine=access.index};
                    if(seekDepot){
                        var previous=plan.sites;plan.sites=sites.Append(site).ToArray();
                        AtlasFishTrade.Populate(plan,profile,site);
                        if(site.fishTradeRole!=AtlasFishTrade.Depot){plan.sites=previous;continue;}
                        var edges=AtlasSettlementEdges.Select(plan,profile,site);
                        plan.settlementEdges=plan.settlementEdges.Concat(edges).ToArray();return;
                    }
                    sites.Add(site);plan.sites=sites.ToArray();break;
                }
            }
        }
        static Vector3 Nearest(Vector3[] line,Vector3 point){
            float best=float.PositiveInfinity;var result=line[0];
            for(int i=1;i<line.Length;i++){
                var a=line[i-1];var d=line[i]-a;var flat=new Vector2(d.x,d.z);
                float t=Mathf.Clamp01(Vector2.Dot(new Vector2(point.x-a.x,point.z-a.z),flat)/Mathf.Max(.00001f,flat.sqrMagnitude));
                var p=a+d*t;float dist=AtlasTracePlanner.Horizontal(point,p);
                if(dist<best){best=dist;result=p;}
            }return result;
        }
    }
}
