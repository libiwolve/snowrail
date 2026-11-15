using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTracePlanner
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile)
            =>Populate(plan,profile,false);
        public static void PopulateAfterFixedPlaces(RegionAtlasPlan plan,RegionAtlasProfile profile)
            =>Populate(plan,profile,true);
        public static void PopulateAfterSettlements(RegionAtlasPlan plan,RegionAtlasProfile profile)
            =>Populate(plan,profile,true,true);
        static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile,bool afterFixedPlaces,bool afterSettlements=false)
        {
            var settings=profile.traces;if(!settings.enabled){plan.traces=Array.Empty<AtlasTrace>();return;}
            var field=new RegionAtlasField(plan,profile);var result=afterFixedPlaces?plan.traces.ToList():new List<AtlasTrace>();
            foreach(bool remaining in new[]{false,true})
            foreach(var region in plan.regions)
            {
                int placed=result.Count(t=>t.regionIndex==region.index);
                var rules=settings.rules.Where(r=>r.condition!=AtlasTraceCondition.FreightTerminus&&r.condition!=AtlasTraceCondition.CoalTownYard&&r.afterFixedPlaces==afterFixedPlaces&&r.afterSettlements==afterSettlements&&r.useRemainingSpace==remaining).OrderByDescending(r=>r.priority).ThenBy(r=>Random(plan.seed,region.index,Salt(r.id))).ToArray();
                foreach(var rule in rules)
                {
                    int taken=0;int salt=Salt(rule.id);
                    if(Random(plan.seed,region.index,salt+19)>rule.probability)continue;
                    var candidates=plan.nature.cells.Where(c=>!c.Wet&&c.slope<=rule.maximumSlope&&
                        plan.Coordinates(c.position,out int ri,out _,out _)&&ri==region.index)
                        .OrderBy(c=>Random(plan.seed,c.id,salt)).ToArray();
                    foreach(var c in candidates)
                    {
                        if(placed>=settings.maximumPerRegion||taken>=rule.maximumPerRegion)break;
                        if(result.Any(t=>Horizontal(t.position,c.position)<Mathf.Max(settings.minimumSpacing,t.radius+rule.radius+5)))continue;
                        var settlement=plan.sites.OrderBy(s=>Horizontal(s.position,c.position)).First();
                        float siteDistance=Horizontal(settlement.position,c.position);
                        if(plan.sites.Any(s=>Horizontal(s.position,c.position)<s.radius+rule.radius+8))continue;
                        if(siteDistance<rule.settlementDistance.x||siteDistance>rule.settlementDistance.y)continue;
                        if(afterSettlements&&!AtlasLateTraceSpace.Available(plan,c.position,rule.radius))continue;
                        float rail=afterSettlements?AtlasLateTraceSpace.RailDistance(plan,c.position):field.RailDistance(c.position);
                        if(rail<rule.railDistance.x||rail>rule.railDistance.y||plan.InRailGap(c.position))continue;
                        int upslope=Uphill(plan.nature,c.id,rule.uphillSearchRings);float high=plan.nature.cells[upslope].bed-c.bed;
                        if(rule.condition==AtlasTraceCondition.SnowRunout&&(high<rule.minimumUphillRelief||c.precipitation<.3f))continue;
                        if(rule.condition==AtlasTraceCondition.FishingShore&&(settlement.livelihood!="fishing"||c.waterDistance>rule.maximumWaterDistance))continue;
                        if(rule.condition==AtlasTraceCondition.ExposedRidge&&(c.bed<rule.minimumAltitude||c.neighbours.Count(i=>plan.nature.cells[i].bed<c.bed)<3))continue;
                        int resourceSource=-1,waterSource=-1;
                        int[] tributaries=Array.Empty<int>();
                        if(rule.condition==AtlasTraceCondition.CoalProspect){
                            int coal=Array.IndexOf(plan.nature.resourceIds,"coal");
                            if(coal<0||settlement.livelihood!="coal")continue;
                            resourceSource=new[]{c.id}.Concat(c.neighbours).Where(i=>!plan.nature.cells[i].Wet&&(plan.nature.cells[i].resources&(1<<coal))!=0).DefaultIfEmpty(-1).First();
                            if(resourceSource<0)continue;
                        }
                        if(rule.condition==AtlasTraceCondition.RiverConfluence){
                            waterSource=c.neighbours.Where(i=>{
                                var river=plan.nature.cells[i];return river.river&&!river.lake&&river.ice>=2&&river.channelWidth>=rule.minimumRiverRadius&&
                                    river.neighbours.Count(n=>plan.nature.cells[n].river&&!plan.nature.cells[n].lake&&plan.nature.cells[n].downstream==i)>=2;
                            }).OrderByDescending(i=>plan.nature.cells[i].flow).ThenBy(i=>i).DefaultIfEmpty(-1).First();
                            if(waterSource<0)continue;
                            tributaries=plan.nature.cells[waterSource].neighbours.Where(i=>plan.nature.cells[i].river&&!plan.nature.cells[i].lake&&plan.nature.cells[i].downstream==waterSource).OrderBy(i=>i).ToArray();
                        }
                        if(rule.condition==AtlasTraceCondition.ForestWorksite||rule.condition==AtlasTraceCondition.ForestLookout){
                            int wood=Array.IndexOf(plan.nature.resourceIds,"wood");
                            if(wood<0||c.forest<rule.minimumForest||settlement.livelihood!="forestry")continue;
                            resourceSource=c.neighbours.Concat(new[]{c.id}).Where(i=>(plan.nature.cells[i].resources&(1<<wood))!=0).DefaultIfEmpty(-1).First();
                            if(resourceSource<0)continue;
                            if(rule.condition==AtlasTraceCondition.ForestLookout&&(c.bed<rule.minimumAltitude||
                                c.neighbours.Count(i=>plan.nature.cells[i].bed<c.bed)<3))continue;
                        }
                        if(rule.condition==AtlasTraceCondition.WaterIntake){
                            waterSource=settlement.waterSource;
                            if(c.waterDistance>rule.maximumWaterDistance||waterSource<0||
                                Horizontal(c.position,plan.nature.cells[waterSource].position)>rule.maximumWaterDistance*plan.nature.radius*Mathf.Sqrt(3))continue;
                        }
                        if(!Footprint(plan,field,c.position,rule.radius,rule.maximumFootprintRelief,out var footprint,out float y))continue;
                        int seed=Salt(plan.seed+":"+c.id+":"+rule.id);
                        result.Add(new AtlasTrace{id="trace-"+rule.id+"-"+c.id,ruleId=rule.id,name=rule.displayName,scenario=rule.scenario,
                            explorationHooks=(string[])rule.explorationHooks.Clone(),relatedSiteId=settlement.id,regionIndex=region.index,natureCell=c.id,
                            position=new Vector3(c.position.x,y,c.position.z),radius=rule.radius,variant=seed%rule.variants.Length,contentSeed=seed,
                            yaw=rule.faceUphillSource&&upslope!=c.id?Quaternion.LookRotation(plan.nature.cells[upslope].position-c.position).eulerAngles.y:
                                rule.condition==AtlasTraceCondition.RiverConfluence?Quaternion.LookRotation(plan.nature.cells[waterSource].position-c.position).eulerAngles.y:Random(plan.seed,c.id,salt+27)*360,
                            tributarySourceCells=tributaries,railDistance=rail,settlementDistance=siteDistance,uphillRelief=high,
                            altitude=c.bed,slope=c.slope,waterDistance=c.waterDistance,resourceSourceCell=resourceSource,waterSourceCell=waterSource,uphillSourceCell=upslope,footprintCells=footprint});
                        placed++;taken++;
                    }
                }
            }
            plan.traces=result.ToArray();
        }
        // Follow rising ground out from the site: evidence of an upslope source, not a simulated avalanche.
        static int Uphill(AtlasNature nature,int start,int rings){
            var seen=new HashSet<int>{start};var queue=new Queue<(int,int)>();queue.Enqueue((start,0));int highest=start;
            while(queue.Count>0){var (i,depth)=queue.Dequeue();
                if(nature.cells[i].bed>nature.cells[highest].bed)highest=i;
                if(depth>=rings)continue;
                foreach(int n in nature.cells[i].neighbours)
                    if(nature.cells[n].bed>=nature.cells[i].bed&&seen.Add(n))queue.Enqueue((n,depth+1));
            }
            return highest;
        }
        internal static bool Footprint(RegionAtlasPlan p,RegionAtlasField field,Vector3 center,float radius,float relief,out int[] ids,out float height)
        {
            var list=new List<int>();float lo=float.PositiveInfinity,hi=float.NegativeInfinity;int owner=-1;
            p.Coordinates(center,out int region,out int col,out int row);
            int span=Mathf.CeilToInt(radius/p.hexRadius)+2;
            for(int dr=-span;dr<=span;dr++)for(int dc=-span;dc<=span;dc++){
                var point=p.CellPosition(region,col+dc,row+dr,0);if(Horizontal(center,point)>radius+p.hexRadius)continue;
                if(!p.Coordinates(point,out int ri,out int cc,out int rr)||ri!=region){ids=null;height=0;return false;}
                var cell=field.Sample(ri,cc,rr);
                if(cell.water||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.reportId)||
                    !string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.sanctuaryId)||cell.sanctuaryRoad||cell.sanctuaryRidge||
                    !string.IsNullOrEmpty(cell.routeDamageId)||p.InRailGap(point)||field.RailDistance(point)<3){ids=null;height=0;return false;}
                lo=Mathf.Min(lo,cell.height);hi=Mathf.Max(hi,cell.height);
                var r=p.regions[ri];list.Add((r.z*p.cellRows+rr)*p.regionColumns*p.cellColumns+r.x*p.cellColumns+cc);owner=ri;
            }
            ids=list.Distinct().OrderBy(i=>i).ToArray();height=(lo+hi)*.5f;
            return owner>=0&&hi-lo<=relief;
        }
        public static float Horizontal(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        static float Random(int seed,int index,int salt)=>RegionExpeditionGenerator.Random01(seed,index,0,salt);
        static int Salt(string value){unchecked{uint h=2166136261;foreach(char c in value)h=(h^c)*16777619;return (int)(h&0x7fffffff);}}
    }
}
