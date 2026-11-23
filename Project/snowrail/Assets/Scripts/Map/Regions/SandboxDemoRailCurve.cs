using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Regular spacing prevents short A* segments from receiving disproportionately tight curves.
 public static class SandboxDemoRailCurve {
  public static Vector3[] Smooth(Vector3[] input,float minimumRadius,int maximumPasses){
   float length=RegionAtlasPlan.Length(input);int count=Mathf.CeilToInt(length/.5f)+1;
   var points=new Vector3[count];for(int i=0;i<count;i++)points[i]=AtlasRailGeometry.At(input,length*i/(count-1));
   var next=new Vector3[count];
   for(int pass=0;pass<=maximumPasses;pass++){
    if(pass%20==0&&MinimumRadius(points)>=minimumRadius)return points;
    next[0]=points[0];next[count-1]=points[count-1];
    for(int i=1;i<count-1;i++)next[i]=(points[i-1]+points[i]*2+points[i+1])*.25f;
    var swap=points;points=next;next=swap;
   }
   throw new InvalidOperationException("绕行弯道未达到最小半径，不能用于演示行车。");
  }
  public static float MinimumRadius(Vector3[] points){
   float radius=float.PositiveInfinity;
   for(int i=1;i<points.Length-1;i++){
    var a=points[i]-points[i-1];var b=points[i+1]-points[i];a.y=b.y=0;
    float angle=Mathf.Atan2(Vector3.Cross(a,b).magnitude,Vector3.Dot(a,b));
    if(angle>.0001f)radius=Mathf.Min(radius,(a.magnitude+b.magnitude)*.5f/angle);
   }return radius;
  }
  public static AtlasRailJunction Junction(RegionAtlasPlan plan,string node,float requestedCut,float maximumGrade){
   var network=plan.railNetwork;var edges=network.edges.Where(e=>e.fromNodeId==node||e.toNodeId==node).OrderBy(e=>e.id,StringComparer.Ordinal).ToArray();
   float cut=Mathf.Min(requestedCut,edges.Min(e=>RegionAtlasPlan.Length(e.points))*.45f);
   // Leave real shared rail between this switch and the unchanged neighbouring switch.
   foreach(var edge in edges){string other=edge.fromNodeId==node?edge.toNodeId:edge.fromNodeId;cut=Mathf.Min(cut,RegionAtlasPlan.Length(edge.points)-AtlasNetworkJunctions.Cut(network,other)-2);}
   if(cut<1)throw new InvalidOperationException("演示岔口缺少共轨段。");
   var turns=new System.Collections.Generic.List<AtlasRailTurn>();
   for(int a=0;a<edges.Length;a++)for(int b=a+1;b<edges.Length;b++){
    Port(edges[a],node,cut,out var p0,out var t0);Port(edges[b],node,cut,out var p3,out var t1);
    Vector3[] best=null;float radius=-1;
    for(int h=4;h<=24;h++){
     float handle=cut*h*.05f;var p1=p0-t0*handle;var p2=p3-t1*handle;int count=Mathf.Max(32,Mathf.CeilToInt(cut*16));var line=new Vector3[count+1];
     for(int i=0;i<=count;i++){float t=i/(float)count,u=1-t;line[i]=u*u*u*p0+3*u*u*t*p1+3*u*t*t*p2+t*t*t*p3;}
     bool demonstration=edges[a].id==SandboxDemoRouteBuilder.EdgeId&&(edges[b].id=="edge-3"||edges[b].id=="edge-11")||edges[b].id==SandboxDemoRouteBuilder.EdgeId&&(edges[a].id=="edge-3"||edges[a].id=="edge-11");
     if(demonstration){
      try{Grade(line,maximumGrade);}catch(InvalidOperationException){continue;}
      if(Vector3.Angle(line[1]-line[0],-t0)>2||Vector3.Angle(line[count]-line[count-1],t1)>2)continue;
     }
     if(line.Any(p=>!plan.Coordinates(p,out _,out _,out _))||Enumerable.Range(1,count).Any(i=>!AtlasTransportPlanner.ClearsSettlements(plan,line[i-1],line[i])))continue;
     float r=MinimumRadius(line);if(r<=radius)continue;radius=r;best=line;
    }
    if(best==null)throw new InvalidOperationException("演示岔口曲线侵入聚落。");
    turns.Add(new AtlasRailTurn{firstEdgeId=edges[a].id,secondEdgeId=edges[b].id,points=best});
   }
   return new AtlasRailJunction{nodeId=node,cut=cut,turns=turns.ToArray()};
  }
  static void Port(AtlasRailEdge edge,string node,float cut,out Vector3 point,out Vector3 outward){
   bool forward=edge.fromNodeId==node;float arc=forward?cut:RegionAtlasPlan.Length(edge.points)-cut;
   point=AtlasRailGeometry.At(edge.points,arc);outward=(AtlasRailGeometry.At(edge.points,arc+.05f)-AtlasRailGeometry.At(edge.points,arc-.05f)).normalized*(forward?1:-1);
  }
  public static void Grade(Vector3[] points,float limit){
   float start=points[0].y,end=points.Last().y,length=0;
   for(int i=1;i<points.Length;i++)length+=SandboxDemoRouteBuilder.Flat(points[i-1],points[i]);
   if(Mathf.Abs(end-start)>length*limit)throw new InvalidOperationException("端点高差无法在当前线路长度内衔接。");
   for(int i=1;i<points.Length;i++){float rise=SandboxDemoRouteBuilder.Flat(points[i-1],points[i])*limit;points[i].y=Mathf.Clamp(points[i].y,points[i-1].y-rise,points[i-1].y+rise);}
   points[points.Length-1].y=end;
   for(int i=points.Length-2;i>=0;i--){float rise=SandboxDemoRouteBuilder.Flat(points[i],points[i+1])*limit;points[i].y=Mathf.Clamp(points[i].y,points[i+1].y-rise,points[i+1].y+rise);}
   if(Mathf.Abs(points[0].y-start)>.0001f)throw new InvalidOperationException("轨面整坡改变了起点高度。");
   points[0].y=start;
  }
 }
}
