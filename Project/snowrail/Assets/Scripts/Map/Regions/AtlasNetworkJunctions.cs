using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Original edge arcs retain hazard identities. Physical edges and connecting turns are
    // shared by terrain, rail rendering and navigation, never a train-only visual correction.
    public static class AtlasNetworkJunctions
    {
        public static float Cut(AtlasRailNetwork network,string nodeId)=>
            (network.junctions??Array.Empty<AtlasRailJunction>()).FirstOrDefault(j=>j.nodeId==nodeId)?.cut??0;
        public static Vector3[] Edge(AtlasRailNetwork network,AtlasRailEdge edge)=>
            Slice(edge.points,Cut(network,edge.fromNodeId),RegionAtlasPlan.Length(edge.points)-Cut(network,edge.toNodeId));
        public static Vector3[] Turn(AtlasRailNetwork network,string node,string incoming,string outgoing){
            var junction=(network.junctions??Array.Empty<AtlasRailJunction>()).FirstOrDefault(j=>j.nodeId==node);
            if(junction==null)return null;
            var turn=junction.turns.Single(t=>t.firstEdgeId==incoming&&t.secondEdgeId==outgoing||t.secondEdgeId==incoming&&t.firstEdgeId==outgoing);
            if(turn.firstEdgeId==incoming)return turn.points;
            var points=(Vector3[])turn.points.Clone();Array.Reverse(points);return points;
        }
        public static IEnumerable<Vector3[]> Lines(AtlasRailNetwork network){
            yield return network.entryLead;
            foreach(var edge in network.edges)yield return Edge(network,edge);
            foreach(var junction in network.junctions??Array.Empty<AtlasRailJunction>())foreach(var turn in junction.turns)yield return turn.points;
        }
        public static Vector3[] Slice(Vector3[] points,float from,float to){
            if(from<=0&&to>=RegionAtlasPlan.Length(points)-.0001f)return points;
            if(to<=from)throw new InvalidOperationException("相邻岔口没有保留实际共轨段。");
            var result=new List<Vector3>{AtlasRailGeometry.At(points,from)};float arc=0;
            for(int i=1;i<points.Length;i++){arc+=Vector3.Distance(points[i-1],points[i]);if(arc>from+.0001f&&arc<to-.0001f)result.Add(points[i]);}
            result.Add(AtlasRailGeometry.At(points,to));return result.ToArray();
        }
        public static void Populate(RegionAtlasPlan plan,AtlasRailNetworkProfile config){
            config.Validate();var network=plan.railNetwork;var result=new List<AtlasRailJunction>();
            foreach(var node in network.nodes){
                var edges=network.edges.Where(e=>e.fromNodeId==node.id||e.toNodeId==node.id).OrderBy(e=>e.id,StringComparer.Ordinal).ToArray();
                if(edges.Length<3)continue;
                if(node.siteId==network.startSiteId||node.siteId==network.endSiteId)throw new InvalidOperationException("起终点岔口需单独接入站线，不能截断发车引线。");
                float maximum=Mathf.Min(config.junctionCurveCut,edges.Min(e=>RegionAtlasPlan.Length(e.points))*.25f);
                AtlasRailJunction found=null;
                foreach(float factor in new[]{1f,.75f,.5f,.25f}){
                    float cut=maximum*factor;var turns=new List<AtlasRailTurn>();bool valid=true;
                    for(int a=0;a<edges.Length&&valid;a++)for(int b=a+1;b<edges.Length;b++){
                        Port(edges[a],node.id,cut,out var p0,out var t0);Port(edges[b],node.id,cut,out var p3,out var t1);
                        float handle=cut*.7f;var p1=p0-t0*handle;var p2=p3-t1*handle;
                        int count=Mathf.Max(16,Mathf.CeilToInt(cut*8));var curve=new Vector3[count+1];
                        for(int i=0;i<=count;i++){float t=i/(float)count,u=1-t;curve[i]=u*u*u*p0+3*u*u*t*p1+3*u*t*t*p2+t*t*t*p3;}
                        if(curve.Any(p=>!plan.Coordinates(p,out _,out _,out _))||Enumerable.Range(1,count).Any(i=>!AtlasTransportPlanner.ClearsSettlements(plan,curve[i-1],curve[i]))){valid=false;break;}
                        turns.Add(new AtlasRailTurn{firstEdgeId=edges[a].id,secondEdgeId=edges[b].id,points=curve});
                    }
                    if(valid){found=new AtlasRailJunction{nodeId=node.id,cut=maximum*factor,turns=turns.ToArray()};break;}
                }
                if(found==null)throw new InvalidOperationException("岔口曲线侵入既有聚落："+node.id);
                result.Add(found);
            }
            network.junctions=result.ToArray();
            foreach(var junction in result){
                var node=network.nodes.Single(n=>n.id==junction.nodeId);var site=plan.sites.FirstOrDefault(s=>s.id==node.siteId);
                if(site==null)continue;
                site.railPosition=junction.turns.Select(t=>AtlasRailGeometry.At(t.points,RegionAtlasPlan.ClosestArc(t.points,site.railPosition)))
                    .OrderBy(p=>Vector3.SqrMagnitude(p-site.railPosition)).First();
            }
        }
        static void Port(AtlasRailEdge edge,string node,float cut,out Vector3 point,out Vector3 outward){
            bool forward=edge.fromNodeId==node;float arc=forward?cut:RegionAtlasPlan.Length(edge.points)-cut;
            point=AtlasRailGeometry.At(edge.points,arc);
            outward=(AtlasRailGeometry.At(edge.points,arc+.05f)-AtlasRailGeometry.At(edge.points,arc-.05f)).normalized*(forward?1:-1);
        }
        // A degree-two station is a route boundary too, even though it asks for no route choice.
        // Generation and explicit migrations call this; loading a saved world never mutates it.
        public static int RoundThroughStations(RegionAtlasPlan plan,AtlasRailNetworkProfile config){
            config.Validate();if(!config.roundThroughStations)return 0;
            int count=0;
            foreach(var node in plan.railNetwork.nodes.OrderBy(n=>n.id,StringComparer.Ordinal))
                if(RoundThroughStation(plan,config,node.id))count++;
            return count;
        }
        public static bool RoundThroughStation(RegionAtlasPlan plan,AtlasRailNetworkProfile config,string nodeId){
            config.Validate();
            var n=plan.railNetwork;var node=n.nodes.Single(v=>v.id==nodeId);
            n.junctions=n.junctions??Array.Empty<AtlasRailJunction>();
            var edges=n.edges.Where(e=>e.fromNodeId==nodeId||e.toNodeId==nodeId).OrderBy(e=>e.id,StringComparer.Ordinal).ToArray();
            if(edges.Length!=2||string.IsNullOrEmpty(node.siteId)||node.siteId==n.startSiteId||node.siteId==n.endSiteId||n.junctions.Any(j=>j.nodeId==nodeId))return false;
            Port(edges[0],nodeId,.1f,out _,out var outwardA);Port(edges[1],nodeId,.1f,out _,out var outwardB);
            if(Vector3.Angle(-outwardA,outwardB)<config.throughStationMinimumAngle)return false;
            float maximum=Mathf.Min(config.throughStationCut,edges.Min(e=>RegionAtlasPlan.Length(e.points))*.25f);
            foreach(float factor in new[]{1f,.75f,.5f,.25f}){
                float cut=maximum*factor;
                if(edges.Any(e=>n.hazards.Any(h=>h.edgeId==e.id&&(e.fromNodeId==nodeId?h.fromArc<cut+3:h.toArc>RegionAtlasPlan.Length(e.points)-cut-3))))continue;
                Port(edges[0],nodeId,cut,out var a,out var ta);Port(edges[1],nodeId,cut,out var d,out var td);
                var b=a-ta*cut*.7f;var c=d-td*cut*.7f;
                int count=Mathf.Max(16,Mathf.CeilToInt(cut*8));var curve=new Vector3[count+1];
                for(int i=0;i<=count;i++){float t=i/(float)count,u=1-t;curve[i]=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}
                if(curve.Any(v=>!plan.Coordinates(v,out _,out _,out _))||Enumerable.Range(1,count).Any(i=>!AtlasTransportPlanner.ClearsSettlements(plan,curve[i-1],curve[i])))continue;
                // Existing furniture is already selected when this final geometry stage runs.
                // Reject a bend rather than moving a saved ruin, pole, report or tunnel mouth.
                if(curve.Any(v=>plan.traces.Any(t=>Flat(v,t.position)<t.radius+2.8f)||
                    plan.linePoles.Any(p=>Flat(v,p.foot)<1.4f)||
                    plan.reports.Any(r=>Flat(v,r.position)<2.8f)))continue;
                if(plan.tunnels.Any(t=>edges.Any(e=>e.id==t.edgeId)&&
                    curve.Any(v=>Flat(v,t.start)<4||Flat(v,t.end)<4)))continue;
                var turn=new AtlasRailTurn{firstEdgeId=edges[0].id,secondEdgeId=edges[1].id,points=curve};
                n.junctions=n.junctions.Append(new AtlasRailJunction{nodeId=nodeId,cut=cut,turns=new[]{turn}}).ToArray();
                var site=plan.sites.Single(s=>s.id==node.siteId);
                site.railPosition=AtlasRailGeometry.At(curve,RegionAtlasPlan.ClosestArc(curve,site.railPosition));return true;
            }
            return false;
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        // A second nearby decision can stop the train before the first selected switch.
        // Expose that unresolved choice now, rather than trapping the UI on the earlier choice.
        public static AtlasNetworkDecision Upcoming(AtlasNetworkRoute route,float progress){
            var next=route.decisions.FirstOrDefault(d=>d.arc-3>=progress);if(next==null)return null;
            var pending=route.decisions.FirstOrDefault(d=>string.IsNullOrEmpty(d.selectedEdgeId));
            return pending!=null&&route.end==AtlasNetworkEnd.Decision&&route.stopArc<next.arc-3?pending:next;
        }
    }
}
