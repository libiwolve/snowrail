using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public sealed class AtlasPacingSegment
    {
        public string fromSiteId,toSiteId;
        public string arrivalExitEdgeId;
        public float distance;
        public string[] edgeIds;
        public Vector3 arrival;
    }
    // Calibrate one reachable station interval using the same trimmed edges and turns as navigation.
    // No player route is selected; this read-only reference never grants route knowledge.
    public static class AtlasNetworkPacing
    {
        sealed class Step {public string node,incoming;public float distance;public string[] edges;}
        public static AtlasPacingSegment Reference(RegionAtlasPlan plan){
            if(!plan.UsesRailNetwork)throw new ArgumentException("站间标尺需要网络世界。");
            var n=plan.railNetwork;var start=n.nodes.Single(v=>v.siteId==n.startSiteId);
            var blocked=n.hazards.Select(h=>h.edgeId).ToHashSet();
            var sites=plan.sites.Where(s=>s.scale!="Dwelling"&&AtlasFalloutRules.Closure(plan,s.id)==null).ToDictionary(s=>s.id);
            var frontier=new List<Step>{new Step{node=start.id,distance=0,edges=Array.Empty<string>()}};
            var visited=new HashSet<string>();AtlasPacingSegment best=null;
            while(frontier.Count>0){
                frontier.Sort((a,b)=>{int c=a.distance.CompareTo(b.distance);return c!=0?c:StringComparer.Ordinal.Compare(a.node+"/"+a.incoming,b.node+"/"+b.incoming);});
                var step=frontier[0];frontier.RemoveAt(0);
                if(best!=null&&step.distance>best.distance)break;
                if(!visited.Add(step.node+"/"+step.incoming))continue;
                var node=n.nodes.Single(v=>v.id==step.node);
                if(step.node!=start.id&&!string.IsNullOrEmpty(node.siteId)&&sites.TryGetValue(node.siteId,out var site)){
                    var incoming=n.edges.Single(e=>e.id==step.incoming);
                    var edge=AtlasNetworkJunctions.Edge(n,incoming);
                    Vector3 arrival=incoming.toNodeId==node.id?edge.Last():edge.First();float extra=0;string arrivalExit=null;
                    var junction=n.junctions.FirstOrDefault(j=>j.nodeId==node.id);
                    if(junction!=null){
                        float nearest=float.PositiveInfinity;
                        foreach(var exit in n.edges.Where(e=>e.id!=incoming.id&&(e.fromNodeId==node.id||e.toNodeId==node.id))){
                            var turn=AtlasNetworkJunctions.Turn(n,node.id,incoming.id,exit.id);
                            float arc=RegionAtlasPlan.ClosestArc(turn,site.railPosition);
                            var point=AtlasRailGeometry.At(turn,arc);float separation=Vector3.SqrMagnitude(point-site.railPosition);
                            if(separation<nearest){nearest=separation;extra=arc;arrival=point;arrivalExit=exit.id;}
                        }
                    }
                    float distance=step.distance+extra;
                    if(best==null||distance<best.distance)best=new AtlasPacingSegment{fromSiteId=start.siteId,toSiteId=site.id,distance=distance,edgeIds=step.edges,arrival=arrival,arrivalExitEdgeId=arrivalExit};
                    continue; // A reference cannot pass through another usable station.
                }
                foreach(var edge in n.edges.Where(e=>e.id!=step.incoming&&!blocked.Contains(e.id)&&(e.fromNodeId==node.id||e.toNodeId==node.id)).OrderBy(e=>e.id,StringComparer.Ordinal)){
                    float turn=0;if(step.incoming!=null){var points=AtlasNetworkJunctions.Turn(n,node.id,step.incoming,edge.id);if(points!=null)turn=RegionAtlasPlan.Length(points);}
                    frontier.Add(new Step{node=edge.fromNodeId==node.id?edge.toNodeId:edge.fromNodeId,incoming=edge.id,
                        distance=step.distance+turn+RegionAtlasPlan.Length(AtlasNetworkJunctions.Edge(n,edge)),edges=step.edges.Append(edge.id).ToArray()});
                }
            }
            if(best==null||best.distance<=0)throw new InvalidOperationException("出发站没有可作为站间标尺的可达有人聚落。");
            return best;
        }
    }
}
