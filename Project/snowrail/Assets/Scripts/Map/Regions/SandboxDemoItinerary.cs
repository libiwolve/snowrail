using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // A recommended itinerary is a set of ordinary switch choices, not a second train controller.
 public sealed class SandboxDemoItinerary {
  public AtlasNetworkChoice[] choices;
  public AtlasNetworkRoute route;
  public float departureArc,lakeArc;

  public static SandboxDemoItinerary Build(RegionAtlasPlan plan,SandboxDemoRouteProfile config,float stopClearance,bool outer=false){
   var n=plan.railNetwork;
   if(n.endSiteId!=config.destinationSiteId)throw new InvalidOperationException("演示终点尚未写入独立世界。");
   var start=n.nodes.Single(v=>v.siteId==n.startSiteId);
   var departure=n.nodes.Single(v=>v.siteId==config.departureSiteId);
   var path=new List<string>();
   // A starting district may use the network's existing entry lead for its rear cars.
   // Do not travel out and back along an approach when this station is already the origin.
   if(start.id!=departure.id){
    var approach=n.edges.Single(e=>e.id==config.approachEdgeId);
    if(approach.fromNodeId!=departure.id&&approach.toNodeId!=departure.id)throw new InvalidOperationException("发车入线不连接首站。");
    string before=approach.fromNodeId==departure.id?approach.toNodeId:approach.fromNodeId;
    path=FindApproach(n,start.id,before,departure.id);path.Add(approach.id);
   }
   foreach(var id in config.journeyEdges){
    if(id==config.choiceEdgeId&&SandboxDemoBranch.Exists(plan)){
     path.Add(config.choiceReverse?SandboxDemoBranch.Continuation:id);
     path.Add(outer?SandboxDemoBranch.Alternative:SandboxDemoBranch.Main);
     path.Add(config.choiceReverse?id:SandboxDemoBranch.Continuation);
    }else path.Add(id);
   }
   var blocked=n.hazards.Select(h=>h.edgeId).ToHashSet();
   var exits=new Dictionary<string,string>();string node=start.id,incoming="";
   foreach(string id in path){
    var edge=n.edges.Single(e=>e.id==id);
    if(blocked.Contains(id)||(edge.fromNodeId!=node&&edge.toNodeId!=node))throw new InvalidOperationException("演示线路损坏或不连续："+id);
    exits.Add(node+"/"+incoming,id);incoming=id;node=edge.fromNodeId==node?edge.toNodeId:edge.fromNodeId;
   }
   if(n.nodes.Single(v=>v.id==node).siteId!=config.destinationSiteId)throw new InvalidOperationException("演示线路未到达下一站。");
   var choices=new List<AtlasNetworkChoice>();AtlasNetworkRoute route=null;
   for(int i=0;i<=path.Count;i++){
    route=AtlasNetworkNavigation.Build(n,choices,stopClearance);
    if(route.end!=AtlasNetworkEnd.Decision)break;
    var d=route.decisions.Last();
    if(!exits.TryGetValue(d.nodeId+"/"+(d.incomingEdgeId??""),out string exit))throw new InvalidOperationException("演示线路缺少岔口选择。");
    choices=AtlasNetworkNavigation.Choose(choices,d,exit);
   }
   if(route==null||route.end!=AtlasNetworkEnd.Destination)throw new InvalidOperationException("演示线路无法抵达目的地。");
   var station=plan.sites.Single(s=>s.id==config.departureSiteId);
   var lake=plan.iceFishing.Single(f=>f.id==SandboxDemoRouteBuilder.FishingId);
   float at=RegionAtlasPlan.ClosestArc(route.points,station.railPosition);
   at+=plan.opening?.repairShed?.departureAdvance??0;
   float fishing=RegionAtlasPlan.ClosestArc(route.points,lake.bank);
   bool lakeValid=config.fishingAtDestination?
    SandboxDemoRouteBuilder.Flat(AtlasRailGeometry.At(route.points,route.stopArc),lake.bank)<=config.destinationLakeReach:
    fishing>at&&fishing<route.stopArc;
   if(!lakeValid||Vector3.Distance(AtlasRailGeometry.At(route.points,at),station.railPosition)>12)
    throw new InvalidOperationException("首站与湖岸不在实际行车顺序内。");
   return new SandboxDemoItinerary{choices=choices.ToArray(),route=route,departureArc=at,lakeArc=config.fishingAtDestination?route.stopArc:fishing};
  }
  static List<string> FindApproach(AtlasRailNetwork n,string start,string goal,string avoid){
   var queue=new Queue<(string node,List<string> edges)>();queue.Enqueue((start,new List<string>()));
   var seen=new HashSet<string>{start};var blocked=n.hazards.Select(h=>h.edgeId).ToHashSet();
   while(queue.Count>0){
    var step=queue.Dequeue();if(step.node==goal)return step.edges;
    foreach(var edge in n.edges.Where(e=>!blocked.Contains(e.id)&&(e.fromNodeId==step.node||e.toNodeId==step.node)).OrderBy(e=>e.id,StringComparer.Ordinal)){
     string next=edge.fromNodeId==step.node?edge.toNodeId:edge.fromNodeId;
     if(next==avoid||!seen.Add(next))continue;
     queue.Enqueue((next,step.edges.Append(edge.id).ToList()));
    }
   }
   throw new InvalidOperationException("首站后方没有可容纳编组的既有进站线。");
  }
 }
}
