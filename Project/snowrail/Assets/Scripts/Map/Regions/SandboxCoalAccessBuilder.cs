using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // An explicit geography overlay; no train controllers or player knowledge.
 // Call on a cloned plan before computing its new world identity.
 public static class SandboxCoalAccessBuilder {
  public static void Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,SandboxCoalAccessProfile config){
   if(!config||!profile)throw new ArgumentNullException("煤场配方或地区配置缺失。");
   if(config.junctionCut<1||config.departureHandle<=0||config.arrivalHandle<=0||config.approachGrade<=0||config.approachGrade>.3f||config.minimumApproachRadius<3||config.minimumJunctionRadius<1||config.poleClearance<1.4f)throw new ArgumentException("煤场接轨参数超出生成约束。");
   var n=plan.railNetwork;
   if(n.nodes.Any(v=>v.id==config.newNode)||n.edges.Any(e=>e.id==config.connectorEdge))throw new InvalidOperationException("煤场已经独立接轨，不能重复迁移。");
   var parent=n.edges.Single(e=>e.id==config.parentEdge);var coal=n.edges.Single(e=>e.id==config.coalEdge);
   var oldJunction=n.junctions.Single(j=>j.nodeId==config.junctionNode);
   if(parent.fromNodeId!=config.junctionNode||coal.fromNodeId!=config.junctionNode||oldJunction.turns.Length!=6)throw new InvalidOperationException("煤场接轨源拓扑与配方不一致。");
   float parentLength=RegionAtlasPlan.Length(parent.points),coalLength=RegionAtlasPlan.Length(coal.points);
   if(config.parentSplit<=oldJunction.cut+config.junctionCut+2||config.parentSplit+config.junctionCut+2>=parentLength||config.coalRejoin<=config.junctionCut+2||config.coalRejoin>=coalLength-2)throw new InvalidOperationException("独立道岔缺少实际共轨段。");
   if(n.hazards.Any(h=>(h.edgeId==parent.id&&h.fromArc<config.parentSplit+config.junctionCut+4)||(h.edgeId==coal.id&&h.fromArc<config.coalRejoin+4)))throw new InvalidOperationException("新接轨范围触及原灾害段。");
   var oldParent=parent.points;var oldCoal=coal.points;
   var start=AtlasRailGeometry.At(oldParent,config.parentSplit);var end=AtlasRailGeometry.At(oldCoal,config.coalRejoin);
   var heading=Quaternion.Euler(0,config.departureBearing,0)*Vector3.forward;
   var tangent=(AtlasRailGeometry.At(oldCoal,config.coalRejoin+.05f)-AtlasRailGeometry.At(oldCoal,config.coalRejoin-.05f)).normalized;
   var approach=Bezier(start,start+heading*config.departureHandle,end-tangent*config.arrivalHandle,end);
   float distance=0;var distances=new float[approach.Length];for(int i=1;i<approach.Length;i++){distance+=SandboxDemoRouteBuilder.Flat(approach[i-1],approach[i]);distances[i]=distance;}
   // The new branch starts level in its authored departure heading, then
   // returns with the old coal line's slope. Linear height would kink where
   // the descending approach rejoins the slightly rising loading track.
   float endSlope=tangent.y/Mathf.Max(.0001f,new Vector2(tangent.x,tangent.z).magnitude);
   for(int i=1;i<approach.Length-1;i++){
    float t=distances[i]/distance,t2=t*t,t3=t2*t;
    approach[i].y=(2*t3-3*t2+1)*start.y+(-2*t3+3*t2)*end.y+(t3-t2)*distance*endSlope;
   }
   if(SandboxDemoRailCurve.MinimumRadius(approach)<config.minimumApproachRadius||Grade(approach)>config.approachGrade+.0001f)throw new InvalidOperationException("煤场新引线弯道或坡度不合格。");
   var prefix=AtlasNetworkJunctions.Slice(oldParent,0,config.parentSplit);var suffix=AtlasNetworkJunctions.Slice(oldParent,config.parentSplit,parentLength);
   var spur=approach.Concat(AtlasNetworkJunctions.Slice(oldCoal,config.coalRejoin,coalLength).Skip(1)).ToArray();
   foreach(var line in new[]{prefix,approach})for(int i=1;i<line.Length;i++)
    if(!plan.Coordinates(line[i],out _,out _,out _)||!AtlasTransportPlanner.ClearsSettlements(plan,line[i-1],line[i])||plan.linePoles.Any(p=>SandboxDemoRouteBuilder.Distance(p.foot,line[i-1],line[i])<config.poleClearance))throw new InvalidOperationException("煤场引线越界或侵入聚落/电杆。");
   var connector=new AtlasRailEdge{id=config.connectorEdge,fromNodeId=config.junctionNode,toNodeId=config.newNode,points=prefix,role=parent.role,demandIds=parent.demandIds.Concat(coal.demandIds).Distinct().ToArray()};
   var tail=new AtlasRailEdge{id=parent.id,fromNodeId=config.newNode,toNodeId=parent.toNodeId,points=suffix,role=parent.role,demandIds=parent.demandIds};
   var industrial=new AtlasRailEdge{id=coal.id,fromNodeId=config.newNode,toNodeId=coal.toNodeId,points=spur,role=coal.role,demandIds=coal.demandIds};
   var incident=new[]{connector,tail,industrial}.OrderBy(e=>e.id,StringComparer.Ordinal).ToArray();
   var turns=new System.Collections.Generic.List<AtlasRailTurn>();
   for(int a=0;a<incident.Length;a++)for(int b=a+1;b<incident.Length;b++){
    Port(incident[a],config.newNode,config.junctionCut,out var p,out var ta);Port(incident[b],config.newNode,config.junctionCut,out var q,out var tb);
    Vector3[] chosen=null;float radius=-1;
    for(int h=4;h<=36;h++){
     float handle=config.junctionCut*h*.05f;var line=Bezier(p,p-ta*handle,q-tb*handle,q);float value=SandboxDemoRailCurve.MinimumRadius(line);
     if(value>radius){radius=value;chosen=line;}
    }
    if(radius<config.minimumJunctionRadius)throw new InvalidOperationException("煤场三向道岔转弯空间不足。");
    turns.Add(new AtlasRailTurn{firstEdgeId=incident[a].id,secondEdgeId=incident[b].id,points=chosen});
   }
   var next=new AtlasRailJunction{nodeId=config.newNode,cut=config.junctionCut,turns=turns.ToArray()};
   var retained=new AtlasRailJunction{nodeId=oldJunction.nodeId,cut=oldJunction.cut,turns=oldJunction.turns.Where(t=>t.firstEdgeId!=coal.id&&t.secondEdgeId!=coal.id).Select(t=>new AtlasRailTurn{firstEdgeId=t.firstEdgeId==parent.id?connector.id:t.firstEdgeId,secondEdgeId=t.secondEdgeId==parent.id?connector.id:t.secondEdgeId,points=(Vector3[])t.points.Clone()}).ToArray()};
   float gradeLimit=Mathf.Max(Grade(oldParent),config.approachGrade);
   AtlasJunctionRailHeight.Align(retained,gradeLimit);AtlasJunctionRailHeight.Align(next,gradeLimit);
   foreach(var turn in next.turns)for(int i=1;i<turn.points.Length;i++){
    var a=turn.points[i-1];var b=turn.points[i];
    if(!AtlasTransportPlanner.ClearsSettlements(plan,a,b)||plan.linePoles.Any(p=>SandboxDemoRouteBuilder.Distance(p.foot,a,b)<config.poleClearance))throw new InvalidOperationException("新道岔侵入聚落或线路电杆。");
   }
   // Everything above is local. Publish only after geometric acceptance.
   n.nodes=n.nodes.Append(new AtlasRailNode{id=config.newNode,position=start}).ToArray();
   n.edges=n.edges.Select(e=>e==parent?tail:e==coal?industrial:e).Append(connector).ToArray();
   n.junctions=n.junctions.Where(j=>j!=oldJunction).Concat(new[]{retained,next}).ToArray();
   foreach(var h in n.hazards.Where(h=>h.edgeId==parent.id)){h.fromArc-=config.parentSplit;h.toArc-=config.parentSplit;}
   foreach(var demand in n.demands){
    var ids=demand.edgeIds??Array.Empty<string>();
    if(!ids.Contains(parent.id)&&!ids.Contains(coal.id))continue;
    // This authored overlay expects the existing station-to-yard / station-to-
    // military demand order. Route identities stay stable beyond the new link.
    demand.edgeIds=ids.SelectMany(id=>id==parent.id||id==coal.id?new[]{connector.id,id}:new[]{id}).ToArray();
    demand.length=demand.edgeIds.Sum(id=>RegionAtlasPlan.Length(n.edges.Single(e=>e.id==id).points));
   }
   var field=new RegionAtlasField(plan,profile);
   foreach(var siding in plan.mineSidings.Where(s=>s.points!=null&&Vector3.Distance(s.points.Last(),oldCoal.Last())<.01f)){
    siding.points=(Vector3[])spur.Clone();siding.sourceLine=-1;siding.sourceVertex=prefix.Length-1;
    var outward=(prefix.Last()-prefix[prefix.Length-2]);outward.y=0;outward.Normalize();
    siding.switchStand=start+Vector3.Cross(Vector3.up,outward)*2.2f;siding.switchStand.y=field.HeightAt(siding.switchStand);siding.standYaw=Quaternion.LookRotation(outward).eulerAngles.y;
   }
  }
  static Vector3[] Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
   var points=new Vector3[81];for(int i=0;i<points.Length;i++){float t=i/(float)(points.Length-1),u=1-t;points[i]=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}return points;
  }
  static void Port(AtlasRailEdge edge,string node,float cut,out Vector3 point,out Vector3 tangent){
   bool forward=edge.fromNodeId==node;float arc=forward?cut:RegionAtlasPlan.Length(edge.points)-cut;
   point=AtlasRailGeometry.At(edge.points,arc);tangent=(AtlasRailGeometry.At(edge.points,arc+.05f)-AtlasRailGeometry.At(edge.points,arc-.05f)).normalized*(forward?1:-1);
  }
  static float Grade(Vector3[] line){float value=0;for(int i=1;i<line.Length;i++)value=Mathf.Max(value,Mathf.Abs(line[i].y-line[i-1].y)/Mathf.Max(.00001f,SandboxDemoRouteBuilder.Flat(line[i],line[i-1])));return value;}
 }
}
