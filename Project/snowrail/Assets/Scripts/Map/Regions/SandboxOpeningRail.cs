using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // The demo leaves a working station throat before joining the outlying detour.
 public static class SandboxOpeningRail {
  public static void Apply(RegionAtlasPlan plan,SandboxDemoRouteProfile config){
   var network=plan.railNetwork;var station=network.nodes.Single(n=>n.siteId==config.departureSiteId);
   var junction=SandboxDemoRailCurve.Junction(plan,station.id,config.opening.stationTurnCut,config.maximumGrade);
   var incoming=network.edges.Single(e=>e.id==config.approachEdgeId);var outgoing=network.edges.Single(e=>e.id==SandboxDemoRouteBuilder.EdgeId);
   Port(incoming,station.id,junction.cut,out var a,out var ta);Port(outgoing,station.id,junction.cut,out var b,out var tb);
   var centre=station.position;var direction=(b-a);direction.y=0;direction.Normalize();
   float handle=config.opening.stationTurnHandle;
   var first=Bezier(a,a-ta*handle,centre-direction*handle,centre);
   var second=Bezier(centre,centre+direction*handle,b-tb*handle,b);
   var line=first.Concat(second.Skip(1)).ToArray();SandboxDemoRailCurve.Grade(line,config.maximumGrade);
   if(SandboxDemoRailCurve.MinimumRadius(line)<config.minimumTurnRadius)throw new InvalidOperationException("工业区进出弯半径不足。");
   if(Vector3.Angle(line[1]-line[0],-ta)>2||Vector3.Angle(line[line.Length-1]-line[line.Length-2],tb)>2)throw new InvalidOperationException("工业区进出弯接缝方向不连续。");
   if(line.Any(p=>Mathf.Abs(plan.nature.Height(p)-p.y)>config.maximumEarthwork))throw new InvalidOperationException("工业区进出弯超出路基土方预算。");
   for(int i=1;i<line.Length;i++)if(!plan.Coordinates(line[i],out _,out _,out _)||!AtlasTransportPlanner.ClearsSettlements(plan,line[i-1],line[i]))throw new InvalidOperationException("工业区进出弯侵入聚落或越界。");
   var turn=junction.turns.Single(t=>(t.firstEdgeId==incoming.id&&t.secondEdgeId==outgoing.id)||(t.firstEdgeId==outgoing.id&&t.secondEdgeId==incoming.id));
   turn.points=turn.firstEdgeId==incoming.id?line:line.Reverse().ToArray();
   network.junctions=network.junctions.Where(j=>j.nodeId!=station.id).Append(junction).ToArray();
  }
  static Vector3[] Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
   var line=new Vector3[161];for(int i=0;i<line.Length;i++){float t=i/(float)(line.Length-1),u=1-t;line[i]=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}return line;
  }
  static void Port(AtlasRailEdge edge,string node,float cut,out Vector3 point,out Vector3 outward){
   bool forward=edge.fromNodeId==node;float arc=forward?cut:RegionAtlasPlan.Length(edge.points)-cut;point=AtlasRailGeometry.At(edge.points,arc);
   outward=(AtlasRailGeometry.At(edge.points,arc+.05f)-AtlasRailGeometry.At(edge.points,arc-.05f)).normalized*(forward?1:-1);
  }
 }
}
