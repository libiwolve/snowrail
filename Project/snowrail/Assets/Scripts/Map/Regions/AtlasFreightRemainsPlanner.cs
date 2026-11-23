using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Runs after military extensions and records: a destroyed branch is not an ordinary freight terminus.
    public static class AtlasFreightRemainsPlanner
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile){
            if(!profile.traces.enabled)return;
            var result=plan.traces.ToList();var field=new RegionAtlasField(plan,profile);
            foreach(var rule in profile.traces.rules.Where(r=>r.condition==AtlasTraceCondition.FreightTerminus))
            foreach(var leg in plan.legs){
                if(leg.End(2)!=AtlasRouteEnd.Terminus||RegionExpeditionGenerator.Random01(plan.seed,leg.order,0,726)>rule.probability)continue;
                var end=leg.spur[leg.spur.Length-1];
                if(!plan.Coordinates(end,out int owner,out int col,out int row))continue;
                var choices=new List<(Vector3 p,int region,int source,int[] footprint,float score)>();
                int span=Mathf.CeilToInt(rule.maximumTerminalDistance/plan.hexRadius)+2;
                for(int dr=-span;dr<=span;dr++)for(int dc=-span;dc<=span;dc++){
                    var p=plan.CellPosition(owner,col+dc,row+dr,0);float distance=AtlasTracePlanner.Horizontal(p,end);
                    if(distance>rule.maximumTerminalDistance||distance<rule.radius+3||!plan.Coordinates(p,out int region,out _,out _))continue;
                    if(result.Count(t=>t.regionIndex==region)>=profile.traces.maximumPerRegion||
                        result.Count(t=>t.regionIndex==region&&t.ruleId==rule.id)>=rule.maximumPerRegion)continue;
                    if(result.Any(t=>AtlasTracePlanner.Horizontal(t.position,p)<Mathf.Max(profile.traces.minimumSpacing,t.radius+rule.radius+5)))continue;
                    var source=plan.nature.At(p);if(source.Wet||source.slope>rule.maximumSlope)continue;
                    float rail=field.RailDistance(p);if(rail<rule.railDistance.x||rail>rule.railDistance.y)continue;
                    var site=plan.sites.OrderBy(s=>AtlasTracePlanner.Horizontal(s.position,p)).First();
                    float nearby=AtlasTracePlanner.Horizontal(site.position,p);
                    if(nearby<rule.settlementDistance.x||nearby>rule.settlementDistance.y||plan.sites.Any(s=>AtlasTracePlanner.Horizontal(s.position,p)<s.radius+rule.radius+5))continue;
                    if(!AtlasTracePlanner.Footprint(plan,field,p,rule.radius,rule.maximumFootprintRelief,out var ids,out float y))continue;
                    p.y=y;var railPoint=AtlasRailGeometry.At(leg.spur,RegionAtlasPlan.ClosestArc(leg.spur,p));
                    if(AtlasTracePlanner.Horizontal(p,railPoint)>rule.railDistance.y||Mathf.Abs(y-(railPoint.y-.65f))>rule.maximumTerminalHeightDifference)continue;
                    choices.Add((p,region,source.id,ids,distance+Mathf.Abs(y-end.y)*2));
                }
                if(choices.Count==0)continue;
                var pick=choices.OrderBy(c=>c.score).ThenBy(c=>c.p.x).ThenBy(c=>c.p.z).First();
                var nearest=plan.sites.OrderBy(s=>AtlasTracePlanner.Horizontal(s.position,pick.p)).First();
                var nature=plan.nature.cells[pick.source];var look=end-pick.p;look.y=0;
                int seed=unchecked((int)((uint)(plan.seed+leg.order*97)*2654435761u)&int.MaxValue);
                result.Add(new AtlasTrace{id="trace-"+rule.id+"-"+leg.id,ruleId=rule.id,name=rule.displayName,scenario=rule.scenario,
                    relatedLegId=leg.id,relatedSiteId=nearest.id,explorationHooks=(string[])rule.explorationHooks.Clone(),
                    regionIndex=pick.region,natureCell=pick.source,position=pick.p,radius=rule.radius,yaw=Quaternion.LookRotation(look).eulerAngles.y,
                    footprintCells=pick.footprint,contentSeed=seed,variant=seed%rule.variants.Length,railDistance=field.RailDistance(pick.p),
                    settlementDistance=AtlasTracePlanner.Horizontal(nearest.position,pick.p),altitude=nature.bed,slope=nature.slope,
                    waterDistance=nature.waterDistance,uphillSourceCell=pick.source});
                plan.traces=result.ToArray();
            }
        }
    }
}
