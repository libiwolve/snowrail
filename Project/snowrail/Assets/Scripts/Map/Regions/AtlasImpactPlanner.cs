using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasImpactPlanner
    {
        public static AtlasImpact[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.impact;if(!cfg.enabledLayer)return Array.Empty<AtlasImpact>();
            var field=new RegionAtlasField(plan,profile);float outer=cfg.radius+5;
            var candidates=new List<(int leg,AtlasNaturalCell cell,float score)>();
            for(int li=0;li<plan.legs.Length;li++){
                var end=plan.legs[li].spur.Last();
                foreach(var c in plan.nature.cells){float d=Distance(c.position,end);if(c.Wet||d<cfg.spurExtension.x||d>cfg.spurExtension.y)continue;
                    if(plan.sites.Any(s=>Distance(s.position,c.position)<s.radius+outer+2)||plan.traces.Any(s=>Distance(s.position,c.position)<s.radius+outer+2))continue;
                    if(plan.sanctuaries.Any(s=>Distance(s.position,c.position)<50)||plan.springs.Any(s=>Distance(s.position,c.position)<outer+16))continue;
                    if(plan.RailLines().Any(line=>DistanceToLine(line,c.position)<outer+2))continue;
                    var near=plan.nature.cells.Where(n=>Distance(n.position,c.position)<outer).ToArray();
                    if(near.Any(n=>n.Wet))continue;float relief=near.Max(n=>n.bed)-near.Min(n=>n.bed);if(relief>cfg.maximumRelief)continue;
                    candidates.Add((li,c,relief+d*.01f));
                }
            }
            foreach(var candidate in candidates.OrderBy(c=>c.score).ThenBy(c=>c.cell.id)){
                var leg=plan.legs[candidate.leg];var oldEnd=leg.spur.Last();var p=candidate.cell.position;
                if(!plan.Coordinates(p,out int ri,out int col,out int row))continue;
                var before=new List<(int id,float old,Vector3 point)>();bool fits=true;int span=Mathf.CeilToInt(outer/plan.hexRadius)+2;
                for(int dr=-span;dr<=span&&fits;dr++)for(int dc=-span;dc<=span;dc++){
                    var point=plan.CellPosition(ri,col+dc,row+dr,0);if(Distance(point,p)>outer)continue;
                    if(!plan.Coordinates(point,out int region,out int c,out int r)||region!=ri){fits=false;break;}
                    var cell=field.Sample(ri,c,r);if(cell.water||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)){fits=false;break;}
                    int id=(plan.regions[ri].z*plan.cellRows+r)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+c;
                    before.Add((id,cell.height,point));
                }
                if(!fits||before.Count==0)continue;
                float top=before.Average(v=>v.old);p.y=top;
                var forward=p-oldEnd;forward.y=0;forward.Normalize();var end=p-forward*5;end.y=top;
                // One dead military extension on an existing selectable spur; no extra decision forced on the mainline.
                var extension=Connect(plan,oldEnd,end,leg.spur);
                if(extension==null)continue;
                foreach(var v in extension){if(!plan.Coordinates(v,out int r,out int c,out int z)||field.Sample(r,c,z).water||plan.InRailGap(v)) {fits=false;break;}}
                if(!fits)continue;
                var original=leg.spur;leg.spur=original.Concat(extension.Skip(1)).ToArray();
                leg.spurBreak=RegionAtlasPlan.Length(leg.spur)-5;leg.spurBreakPosition=AtlasRailGeometry.At(leg.spur,leg.spurBreak);
                leg.spurLabel=plan.sites.First(s=>s.id==leg.spurSiteId).name+"—旧军事基地支线";
                var freshField=new RegionAtlasField(plan,profile);var records=before.OrderBy(v=>v.id).ToArray();
                var heights=records.Select(v=>{
                    float d=Distance(v.point,p);float rim=Mathf.Max(0,1-Mathf.Abs(d-cfg.radius)/2.8f)*cfg.rimHeight;
                    float bowl=top-cfg.depth+cfg.depth*Mathf.Pow(Mathf.Clamp01(d/cfg.radius),1.8f);
                    float y=d<cfg.radius?Mathf.Min(v.old,bowl):v.old;
                    y+=rim;
                    // Keep retained track visible up to the actual gap; the blast rim must not bury the approach.
                    if(freshField.RailDistance(v.point,out float rail)<2.5f)y=Mathf.Min(y,rail-(plan.InRailGap(v.point)?2f:.65f));
                    return y;
                }).ToArray();
                var right=Vector3.Cross(Vector3.up,forward);var baseP=p+right*(cfg.radius-1);baseP.y=top;
                int center=(plan.regions[ri].z*plan.cellRows+row)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+col;
                return new[]{new AtlasImpact{id="impact-military-"+candidate.cell.id,sourceSiteId=leg.spurSiteId,regionIndex=ri,natureCell=candidate.cell.id,legIndex=candidate.leg,
                    position=p,railEnd=end,stopPosition=leg.DriveLine(2).Last(),basePosition=baseP,yaw=Quaternion.LookRotation(forward).eulerAngles.y,
                    radius=cfg.radius,depth=cfg.depth,centerCell=center,footprint=records.Select(v=>v.id).ToArray(),heights=heights}};
            }
            return Array.Empty<AtlasImpact>();
        }
        // Local engineering path. Existing rails are obstacles except at the registered spur endpoint.
        static Vector3[] Connect(RegionAtlasPlan plan,Vector3 from,Vector3 to,Vector3[] parentSpur){
            var nature=plan.nature;int start=nature.IndexAt(from),goal=nature.IndexAt(to),n=nature.cells.Length;
            var cost=Enumerable.Repeat(float.PositiveInfinity,n).ToArray();var parent=Enumerable.Repeat(-1,n).ToArray();
            var closed=new bool[n];var open=new SortedSet<(float,int)>();var usable=new Dictionary<int,bool>();var lines=plan.RailLines().ToArray();
            bool Clear(Vector3 p){
                if(Distance(p,from)>180||plan.nature.At(p).Wet||plan.InRailGap(p))return false;
                if(plan.sites.Any(s=>Distance(s.position,p)<s.radius+1)||plan.traces.Any(s=>Distance(s.position,p)<s.radius+1))return false;
                if(plan.sanctuaries.Any(s=>Distance(s.position,p)<28)||plan.springs.Any(s=>Distance(s.position,p)<12))return false;
                return !lines.Any(line=>!(ReferenceEquals(line,parentSpur)&&Distance(p,from)<=10)&&DistanceToLine(line,p)<2.5f);
            }
            bool Node(int i){if(!usable.TryGetValue(i,out bool ok)){ok=Clear(nature.cells[i].position);usable[i]=ok;}return ok;}
            Vector3 Position(int i)=>i==start?from:i==goal?to:nature.cells[i].position+Vector3.up*.5f;
            cost[start]=0;open.Add((0,start));
            while(open.Count>0){var item=open.Min;open.Remove(item);int i=item.Item2;if(closed[i])continue;closed[i]=true;if(i==goal)break;
                foreach(int j in nature.cells[i].neighbours){if(closed[j]||!Node(j))continue;var a=Position(i);var b=Position(j);
                    if(!AtlasTransportPlanner.ClearsSettlements(plan,a,b))continue;
                    if(!Clear(Vector3.Lerp(a,b,.25f))||!Clear(Vector3.Lerp(a,b,.5f))||!Clear(Vector3.Lerp(a,b,.75f)))continue;
                    float next=cost[i]+Vector3.Distance(a,b)+Mathf.Abs(a.y-b.y)*5;if(next>=cost[j])continue;
                    cost[j]=next;parent[j]=i;open.Add((next+Distance(b,to),j));
                }
            }
            if(start!=goal&&parent[goal]<0)return null;
            var control=new List<Vector3>();for(int i=goal;i>=0;i=parent[i]){control.Add(Position(i));if(i==start)break;}control.Reverse();
            var result=new List<Vector3>{from};for(int i=1;i<control.Count;i++){
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(control[i-1],control[i])/.7f));
                for(int j=1;j<=steps;j++)result.Add(Vector3.Lerp(control[i-1],control[i],j/(float)steps));
            }
            if(result.Count<2||RegionAtlasPlan.Length(result.ToArray())>240)return null;
            return result.ToArray();
        }
        static float Distance(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
        static float DistanceToLine(Vector3[] line,Vector3 p)=>Distance(AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,p)),p);
    }
}
