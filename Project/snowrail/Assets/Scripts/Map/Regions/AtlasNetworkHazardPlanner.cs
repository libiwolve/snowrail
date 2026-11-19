using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasNetworkHazardPlanner
    {
        sealed class Candidate {public AtlasRailEdge edge;public Vector3 point,uphill;public int region,cell;public float arc,length,score;}
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasNetworkHazardProfile cfg){
            cfg.Validate();if(!plan.UsesRailNetwork)throw new InvalidOperationException("灾后网络阻断需要实际运输网络。");
            var network=plan.railNetwork;var hazards=network.hazards.ToList();var field=new RegionAtlasField(plan,profile);
            foreach(var kind in new[]{AtlasNetworkHazardKind.CollapsedBridge,AtlasNetworkHazardKind.Landslide}){
                int maximum=kind==AtlasNetworkHazardKind.CollapsedBridge?cfg.collapsedBridges:cfg.landslides;
                float span=kind==AtlasNetworkHazardKind.CollapsedBridge?cfg.bridgeGap:cfg.slideLength;
                var candidates=new List<Candidate>();
                foreach(var edge in network.edges){
                    if(hazards.Any(h=>h.edgeId==edge.id)||!GoalReachable(network,hazards.Select(h=>h.edgeId).Append(edge.id)))continue;
                    float length=RegionAtlasPlan.Length(edge.points);
                    for(float arc=cfg.junctionClearance+span*.5f;arc<length-cfg.junctionClearance-span*.5f;arc+=2){
                        var point=AtlasRailGeometry.At(edge.points,arc);
                        if(!plan.Coordinates(point,out int ri,out int col,out int row))continue;
                        if(plan.sites.Any(s=>Flat(s.position,point)<s.radius+span+10)||plan.traces.Any(t=>Flat(t.position,point)<t.radius+span+4)||
                            plan.impacts.Any(i=>Flat(i.position,point)<i.radius+cfg.spacing)||plan.sanctuaries.Any(s=>Flat(s.position,point)<50)||plan.springs.Any(s=>Flat(s.position,point)<30))continue;
                        var source=plan.nature.At(point);var fact=field.Sample(ri,col,row);Vector3 uphill=point;float score=0;
                        if(kind==AtlasNetworkHazardKind.CollapsedBridge){
                            if(!fact.water)continue;bool wet=true;
                            for(float offset=-span*.5f;offset<=span*.5f;offset+=1){var p=AtlasRailGeometry.At(edge.points,arc+offset);
                                if(!plan.Coordinates(p,out int r,out int c,out int z)||r!=ri||!field.Sample(r,c,z).water){wet=false;break;}}
                            if(!wet)continue;score=point.y-fact.groundHeight+(edge.role==AtlasRailRole.Link?4:0);
                        }else{
                            if(fact.water||source.slope<cfg.minimumSlope)continue;
                            var high=plan.nature.cells.Where(c=>!c.Wet&&Flat(c.position,point)<=cfg.uphillReach).OrderByDescending(c=>c.position.y).ThenBy(c=>c.id).First();
                            float rise=high.position.y-point.y;if(rise<cfg.minimumUphillRise)continue;uphill=high.position;
                            if(!plan.Coordinates(uphill,out int ur,out _,out _)||ur!=ri)continue;score=rise+source.slope*5;
                        }
                        candidates.Add(new Candidate{edge=edge,point=point,uphill=uphill,region=ri,cell=source.id,arc=arc,length=span,score=score});
                    }
                }
                int count=0;foreach(var c in candidates.OrderByDescending(c=>c.score).ThenBy(c=>c.edge.id,StringComparer.Ordinal).ThenBy(c=>c.arc)){
                    if(count>=maximum)break;
                    if(hazards.Any(h=>h.edgeId==c.edge.id||Flat(Center(network,h),c.point)<cfg.spacing)||!GoalReachable(network,hazards.Select(h=>h.edgeId).Append(c.edge.id)))continue;
                    hazards.Add(new AtlasNetworkHazard{id="hazard-"+kind+"-"+c.edge.id+"-"+Mathf.RoundToInt(c.arc),edgeId=c.edge.id,sourceId="nature-"+c.cell,kind=kind,
                        fromArc=c.arc-c.length*.5f,toArc=c.arc+c.length*.5f,position=c.point,uphillSource=c.uphill,regionIndex=c.region,natureCell=c.cell,potentiallyFatal=kind==AtlasNetworkHazardKind.CollapsedBridge});count++;
                }
                network.hazards=hazards.ToArray();
            }
        }
        public static bool GoalReachable(AtlasRailNetwork n,IEnumerable<string> blocked){
            var closed=blocked.ToHashSet();string start=n.nodes.Single(x=>x.siteId==n.startSiteId).id,goal=n.nodes.Single(x=>x.siteId==n.endSiteId).id;
            var reached=new HashSet<string>{start};var queue=new Queue<string>();queue.Enqueue(start);
            while(queue.Count>0){string at=queue.Dequeue();if(at==goal)return true;
                foreach(var edge in n.edges){if(closed.Contains(edge.id))continue;string next=edge.fromNodeId==at?edge.toNodeId:edge.toNodeId==at?edge.fromNodeId:null;if(next!=null&&reached.Add(next))queue.Enqueue(next);}}
            return false;
        }
        static Vector3 Center(AtlasRailNetwork n,AtlasNetworkHazard h)=>AtlasRailGeometry.At(n.edges.Single(e=>e.id==h.edgeId).points,(h.fromArc+h.toArc)*.5f);
        static float Flat(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
    }
}
