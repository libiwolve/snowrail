using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTransportPlanner
    {
        public static void Connect(RegionAtlasPlan plan,RegionAtlasProfile profile)
        {
            var sites=plan.sites.ToDictionary(s=>s.id);var nature=plan.nature;
            foreach(var leg in plan.legs){var start=sites[leg.startSiteId];var end=sites[leg.endSiteId];var north=sites[leg.northSiteId];var south=sites[leg.southSiteId];var spur=sites[leg.spurSiteId];
                var direction=end.railPosition-start.railPosition;direction.y=0;direction.Normalize();
                leg.entry=start.railPosition-direction*12;leg.fork=start.railPosition+direction*12;
                leg.merge=end.railPosition-direction*12;leg.exit=end.railPosition+direction*12;
                leg.approach=AtlasRailGeometry.Round(leg.entry,start.railPosition,leg.fork);
                leg.north=Join(Path(plan,leg.fork,north.railPosition,null),Path(plan,north.railPosition,leg.merge,null));
                // Secondary routes pay a cost for reusing the same corridor, rather than being drawn as a fixed oval.
                var avoided=new HashSet<int>(leg.north.Select(v=>nature.IndexAt(v)));
                leg.south=Join(Path(plan,leg.fork,south.railPosition,avoided),Path(plan,south.railPosition,leg.merge,avoided));
                leg.spur=Path(plan,leg.fork,spur.railPosition,avoided);
                leg.departure=AtlasRailGeometry.Round(leg.merge,end.railPosition,leg.exit);leg.connector=Array.Empty<Vector3>();
                leg.gapLength=profile.routeRules.gapLength;leg.stopBeforeGap=profile.routeRules.stopBeforeGap;
                leg.northLabel=north.name+"方向";leg.southLabel=south.name+"方向";leg.spurLabel=spur.name+"支线";
            }
            for(int i=0;i<plan.legs.Length-1;i++)plan.legs[i].connector=Path(plan,plan.legs[i].exit,plan.legs[i+1].entry,null);
            // Destruction is a later overlay. It never generates resources or justifies the original settlement.
            foreach(var leg in plan.legs){
                if(Array.IndexOf(profile.routeRules.blockedNorthBlocks,leg.order)>=0)PlaceBreak(plan,leg,0,profile.routeRules.breakFraction);
                if(Array.IndexOf(profile.routeRules.blockedSouthBlocks,leg.order)>=0)PlaceBreak(plan,leg,1,profile.routeRules.breakFraction);
            }
        }
        static void PlaceBreak(RegionAtlasPlan plan,AtlasLeg leg,int choice,float fraction)
        {
            var line=leg.Branch(choice);float length=RegionAtlasPlan.Length(line),target=length*fraction;
            var protectedLines=plan.legs.SelectMany(l=>new[]{l.approach,l.departure,l.connector,l.spur,l.Branch(1-choice)}).Where(a=>a.Length>1).ToArray();
            for(int attempt=0;attempt<35;attempt++){float arc=target-attempt*4;if(arc<leg.gapLength+leg.stopBeforeGap+20)break;var p=AtlasRailGeometry.At(line,arc);
                if(plan.sites.Any(s=>Vector3.Distance(s.position,p)<s.radius+leg.gapLength))continue;
                if(protectedLines.Any(other=>Distance(other,p)<leg.gapLength+3))continue;
                if(choice==0){leg.northBreak=arc;leg.northBreakPosition=p;}else{leg.southBreak=arc;leg.southBreakPosition=p;}return;}
            // No isolated segment is available: keep the route intact instead of destroying both alternatives.
        }
        static float Distance(Vector3[] line,Vector3 p)=>Vector3.Distance(AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,p)),p);
        static Vector3[] Join(Vector3[] a,Vector3[] b)=>a.Concat(b.Skip(1)).ToArray();
        static Vector3[] Path(RegionAtlasPlan plan,Vector3 from,Vector3 to,HashSet<int> avoided)
        {
            var nature=plan.nature;int start=nature.IndexAt(from),goal=nature.IndexAt(to),count=nature.cells.Length;
            var cost=Enumerable.Repeat(float.PositiveInfinity,count).ToArray();var parent=Enumerable.Repeat(-1,count).ToArray();var open=new SortedSet<(float,int)>();var closed=new bool[count];
            cost[start]=0;open.Add((0,start));
            while(open.Count>0){var item=open.Min;open.Remove(item);int i=item.Item2;if(closed[i])continue;closed[i]=true;if(i==goal)break;
                foreach(int j in nature.cells[i].neighbours){if(closed[j])continue;var cell=nature.cells[j];float distance=Vector3.Distance(nature.cells[i].position,cell.position);
                    float grade=Mathf.Abs(nature.cells[i].position.y-cell.position.y)/Mathf.Max(.01f,distance);
                    float next=cost[i]+distance*(1+grade*12+(cell.Wet?8:0)+(avoided!=null&&avoided.Contains(j)?3:0));
                    foreach(var s in plan.sites)if(Vector3.Distance(cell.position,s.position)<s.radius+1)next+=35;
                    if(next>=cost[j])continue;cost[j]=next;parent[j]=i;open.Add((next+Vector3.Distance(cell.position,nature.cells[goal].position),j));}}
            if(start!=goal&&parent[goal]<0)throw new InvalidOperationException("无法连接自然选址的交通需求。");
            var points=new List<Vector3>();for(int at=goal;at>=0;at=parent[at]){var c=nature.cells[at];points.Add(c.position+Vector3.up*(c.Wet?1.4f:0));if(at==start)break;}
            points.Reverse();points[0]=from;if(points.Count==1)points.Add(to);else points[points.Count-1]=to;
            return AtlasRailGeometry.Round(points.ToArray());
        }
    }
}
