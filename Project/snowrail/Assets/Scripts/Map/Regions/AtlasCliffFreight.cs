using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasCliffFreight
    {
        [Serializable] public sealed class Option {
            public string nodeId,siteId;public Vector3[] points;public Vector3 lip,valley;public float arc,drop;
        }
        public static Option[] Options(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.networkHazards;cfg.Validate();if(!cfg.enableCliffFreight)return Array.Empty<Option>();
            var network=plan.railNetwork;var found=new List<Option>();
            var closed=network.hazards.Select(h=>h.edgeId).ToHashSet();var reachable=new HashSet<string>{network.nodes.Single(n=>n.siteId==network.startSiteId).id};
            bool added;do{added=false;foreach(var e in network.edges.Where(e=>!closed.Contains(e.id))){if(reachable.Contains(e.fromNodeId))added|=reachable.Add(e.toNodeId);if(reachable.Contains(e.toNodeId))added|=reachable.Add(e.fromNodeId);}}while(added);
            foreach(var site in plan.sites.Where(s=>network.unservedSiteIds.Contains(s.id)&&s.resourceSources.Length>0&&s.livelihood=="forestry")){
                var nodes=network.nodes.Where(n=>reachable.Contains(n.id)&&n.siteId!=network.startSiteId&&n.siteId!=network.endSiteId&&network.edges.Count(e=>e.fromNodeId==n.id||e.toNodeId==n.id)==2);
                foreach(var node in nodes.OrderBy(n=>Flat(n.position,site.railPosition)).Take(cfg.cliffSourceCandidates)){
                    if(Flat(node.position,site.railPosition)>cfg.cliffRouteReach)continue;
                    Vector3[] raw;try{raw=AtlasTransportPlanner.NetworkConnection(plan,profile.routeRules,node.position,site.railPosition);}catch(InvalidOperationException){continue;}
                    var rail=AtlasRailGeometry.RoundLimited(2,raw);float length=RegionAtlasPlan.Length(rail);Option best=null;
                    if(Enumerable.Range(1,rail.Length-1).Any(i=>!AtlasTransportPlanner.ClearsSettlements(plan,rail[i-1],rail[i])))continue;
                    foreach(var q in rail){if(plan.traces.Any(t=>Flat(t.position,q)<t.radius+1.8f)||plan.impacts.Any(t=>Flat(t.position,q)<t.radius+3)){rail=null;break;}}
                    if(rail==null)continue;
                    // Do not overlay an existing railway outside the immediate fork throat.
                    bool overlaps=false;for(float d=10;d<length;d+=1.4f){var q=AtlasRailGeometry.At(rail,d);
                        if(network.edges.Any(e=>e.points.Any(v=>Flat(v,q)<2))){overlaps=true;break;}}
                    if(overlaps)continue;
                    for(float arc=36;arc<length-24;arc+=4){
                        var lip=AtlasRailGeometry.At(rail,arc);var src=plan.nature.At(lip);if(src.Wet)continue;
                        if(network.edges.Any(e=>e.points.Any(q=>Flat(q,lip)<18)))continue;
                        if(plan.sites.Any(s=>Flat(lip,s.position)<s.radius+20)||plan.traces.Any(t=>Flat(lip,t.position)<t.radius+20))continue;
                        var dir=AtlasRailGeometry.At(rail,arc+1)-AtlasRailGeometry.At(rail,arc-1);var right=Vector3.Cross(Vector3.up,dir).normalized;
                        foreach(int side in new[]{-1,1})foreach(float offset in new[]{10f,14f,18f}){
                            var low=lip+right*(side*offset);if(!plan.Coordinates(low,out _,out _,out _))continue;low.y=plan.nature.Height(low);
                            float drop=lip.y-low.y;if(drop<cfg.cliffMinimumDrop||best!=null&&best.drop>=drop)continue;
                            best=new Option{nodeId=node.id,siteId=site.id,points=rail,lip=lip,valley=low,arc=arc,drop=drop};
                        }
                    }
                    if(best!=null)found.Add(best);
                }
            }
            return found.OrderByDescending(o=>o.drop).ThenBy(o=>o.siteId,StringComparer.Ordinal).ToArray();
        }
        public static AtlasNetworkHazard Connect(RegionAtlasPlan plan,RegionAtlasProfile profile,Option o){
            var net=plan.railNetwork;var from=net.nodes.Single(n=>n.id==o.nodeId);var site=plan.sites.Single(s=>s.id==o.siteId);
            string edgeId="timber-freight-"+site.id,nodeId="timber-terminal-"+site.id,demandId="timber-haul-"+site.id;
            var edge=new AtlasRailEdge{id=edgeId,fromNodeId=from.id,toNodeId=nodeId,role=AtlasRailRole.Industrial,points=o.points,demandIds=new[]{demandId}};
            net.edges=net.edges.Append(edge).ToArray();net.nodes=net.nodes.Append(new AtlasRailNode{id=nodeId,siteId=site.id,position=site.railPosition}).ToArray();
            net.demands=net.demands.Append(new AtlasRailDemand{id=demandId,fromSiteId=from.siteId,toSiteId=site.id,role=edge.role,reason="战前林材集运线",length=RegionAtlasPlan.Length(o.points),edgeIds=new[]{edgeId}}).ToArray();
            net.unservedSiteIds=net.unservedSiteIds.Where(id=>id!=site.id).ToArray();net.siteValues.Single(v=>v.siteId==site.id).selected=true;
            if(!plan.Coordinates(o.lip,out int ri,out _,out _))throw new InvalidOperationException("崖口越过地图。");
            float half=profile.networkHazards.cliffGap*.5f;
            var hazard=new AtlasNetworkHazard{id="washout-"+edgeId,kind=AtlasNetworkHazardKind.Cliff,edgeId=edgeId,sourceId="nature-"+plan.nature.At(o.valley).id,
                position=o.lip,cliffToe=o.valley,natureCell=plan.nature.At(o.lip).id,regionIndex=ri,fromArc=o.arc-half,toArc=o.arc+half,potentiallyFatal=true};
            net.hazards=net.hazards.Append(hazard).ToArray();AtlasNetworkJunctions.Populate(plan,profile.networkLayout);
            plan.overpasses=AtlasOverpassPlanner.Select(plan,profile.overpasses);
            plan.reports=AtlasReportPlanner.Select(plan,profile);plan.turnouts=AtlasTurnouts.Select(plan,profile);
            plan.linePoles=AtlasLinePoles.Select(plan,profile).Where(p=>!plan.tunnels.Any(t=>AtlasTracePlanner.Horizontal(p.foot,(t.start+t.end)*.5f)<profile.tunnels.halfLength+profile.tunnels.rampLength+profile.tunnels.shoulderWidth)).ToArray();
            return hazard;
        }
        // The shelf failed toward the existing lower slope. Preserve the dry valley floor and cut steep hex banks.
        public static bool TryGrade(AtlasNetworkHazard h,Vector3 p,ref float height){
            var delta=h.cliffToe-h.position;delta.y=0;float reach=delta.magnitude;if(reach<1)return false;var downhill=delta/reach;
            var q=p-h.position;float cross=Vector3.Dot(q,Vector3.Cross(Vector3.up,downhill)),across=Vector3.Dot(q,downhill);
            float half=(h.toArc-h.fromArc)*.5f;float width=half*(.86f+.15f*Mathf.Clamp01(across/reach))+.5f*Mathf.Sin(across*.6f);
            if(Mathf.Abs(cross)>width||across< -3.5f||across>reach)return false;
            float blend=Mathf.Clamp01((width-Mathf.Abs(cross))/.9f)*Mathf.Clamp01((across+3.5f)/1.3f);
            float bottom=h.cliffToe.y+.16f*Mathf.Abs(cross)+.12f*Mathf.Max(0,-across);float target=Mathf.Lerp(height,Mathf.Min(height,bottom),blend);
            if(target>=height-.05f)return false;height=target;return true;
        }
        static float Flat(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
    }
}
