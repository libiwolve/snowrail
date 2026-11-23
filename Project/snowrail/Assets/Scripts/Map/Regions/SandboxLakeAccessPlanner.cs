using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Explicit map architecture over unchanged terrain. No exploration navigation or rail mutation.
 public static class SandboxLakeAccessPlanner {
  public static SandboxLakeAccess Build(RegionAtlasPlan plan,RegionAtlasField field,SandboxOpeningProfile art,AtlasSite home,Vector3 bank,IEnumerable<SandboxOpeningAnchor> anchors){
   if(!art.lakeWalkWood||!art.lakeWalkSnow||art.lakeAccessOffsets.Length<2||art.lakeAccessWidth<.6f||art.lakeCrossingHalfSpan<1||art.lakeStepRun<.25f||art.lakeStepRise<.1f)throw new InvalidOperationException("湖岸木阶缺少配置或材质。");
   var rail=plan.railNetwork.edges.Single(e=>e.id==art.lakeAccessRail);
   var target=home.position+new Vector3(art.lakeCrossingOffset.x,0,art.lakeCrossingOffset.y);
   float arc=RegionAtlasPlan.ClosestArc(rail.points,target),length=RegionAtlasPlan.Length(rail.points);
   if(arc<8||arc>length-8||plan.railNetwork.hazards.Any(h=>h.edgeId==rail.id&&arc>h.fromArc-5&&arc<h.toArc+5))throw new InvalidOperationException("人行过轨口太靠近岔口或损坏段。");
   var crossing=AtlasRailGeometry.At(rail.points,arc);
   var tangent=(AtlasRailGeometry.At(rail.points,arc+.3f)-AtlasRailGeometry.At(rail.points,arc-.3f)).normalized;
   if(Mathf.Abs(tangent.y)>.15f)throw new InvalidOperationException("过轨口纵坡过陡。");
   var side=Vector3.Cross(Vector3.up,tangent).normalized;if(Vector3.Dot(bank-crossing,side)<0)side=-side;
   crossing.y+=.05f; // Above sleepers (+.045), below the existing rail tops (+.060).
   var access=new SandboxLakeAccess{crossing=crossing,railForward=tangent,railEdgeId=rail.id,width=art.lakeAccessWidth,halfSpan=art.lakeCrossingHalfSpan};
   var piers=new List<SandboxAccessPier>();
   foreach(float x in new[]{-access.halfSpan+.12f,-1.2f,1.2f,access.halfSpan-.12f})foreach(float z in new[]{-access.width*.34f,access.width*.34f}){
    var top=crossing+side*x+tangent*z;var bottom=top;
    if(!plan.Coordinates(bottom,out int ri,out int col,out int row))throw new InvalidOperationException("过轨口支脚越界。");
    var cell=field.Sample(ri,col,row);if(cell.water)throw new InvalidOperationException("过轨口支脚落水。");
    bottom.y=cell.height-.15f;if(top.y-bottom.y>art.lakeMaximumLift+.15f)throw new InvalidOperationException("过轨口支撑过高。");if(top.y-bottom.y>.1f)piers.Add(new SandboxAccessPier{top=top,bottom=bottom});
   }
   access.piers=piers.ToArray();
   var controls=art.lakeAccessOffsets.Select(p=>home.position+new Vector3(p.x,0,p.y)).ToList();
   controls.Add(crossing-side*access.halfSpan);
   access.flights=new[]{Flight(controls.ToArray(),false),Flight(new[]{crossing+side*access.halfSpan,bank},true)};
   return access;

   SandboxAccessFlight Flight(Vector3[] input,bool startFixed){
    var points=new List<Vector3>();
    for(int k=1;k<input.Length;k++){
     int count=Mathf.Max(1,Mathf.CeilToInt(SandboxDemoRouteBuilder.Flat(input[k-1],input[k])/art.lakeStepRun));
     for(int i=0;i<count;i++)points.Add(Vector3.Lerp(input[k-1],input[k],i/(float)count));
    }
    points.Add(input.Last());var feet=new Vector2[points.Count];var desired=new float[points.Count];var distance=new float[points.Count];
    for(int i=0;i<points.Count;i++){
     var p=points[i];var forward=points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(0,i-1)];forward.y=0;forward.Normalize();var right=Vector3.Cross(Vector3.up,forward);
     float high=float.NegativeInfinity;float left=0,rightHeight=0;
     for(int s=-2;s<=2;s++){
      var probe=p+right*(s*art.lakeAccessWidth*.25f);
      if(!plan.Coordinates(probe,out int ri,out int col,out int row))throw new InvalidOperationException("木阶越界。");
      var c=field.Sample(ri,col,row);
      if(c.water||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.impactId))throw new InvalidOperationException("木阶侵入水面或地物："+probe);
      if(field.RailDistance(probe)<1.1f)throw new InvalidOperationException("木阶侵入铁路净空，请使用指定过轨口。");
      high=Mathf.Max(high,c.height);if(s==-2)left=c.height;if(s==2)rightHeight=c.height;
     }
     if(anchors.Any(a=>a.role!="lake"&&a.role!="warning"&&a.role!="fence"&&SandboxDemoRouteBuilder.Flat(a.position,p)<a.radius+art.lakeAccessWidth*.5f))throw new InvalidOperationException("木阶侵入建筑占地："+p);
     feet[i]=new Vector2(left,rightHeight);desired[i]=high+.12f;
     if(i>0)distance[i]=distance[i-1]+SandboxDemoRouteBuilder.Flat(points[i-1],p);
    }
    // Minimal upper envelope: tread slope stays bounded while no tread sinks into a hex terrace.
    float slope=art.lakeStepRise/art.lakeStepRun;var top=(float[])desired.Clone();
    for(int i=0;i<top.Length;i++)for(int j=0;j<top.Length;j++)top[i]=Mathf.Max(top[i],desired[j]-slope*Mathf.Abs(distance[i]-distance[j]));
    int fixedIndex=startFixed?0:top.Length-1;float fixedY=crossing.y;
    if(top[fixedIndex]>fixedY+.015f)throw new InvalidOperationException("过轨木阶无法在轨顶下衔接，需调整控制点。");
    for(int i=0;i<top.Length;i++)top[i]=Mathf.Max(top[i],fixedY-slope*Mathf.Abs(distance[i]-distance[fixedIndex]));
    // Quantization creates real flat steps, not a ramp painted with tread stripes.
    for(int i=0;i<points.Count;i++){
     float y=fixedY+Mathf.Ceil((top[i]-fixedY)/art.lakeStepRise-.0001f)*art.lakeStepRise;
     if(i==fixedIndex)y=fixedY;
     if(y-Mathf.Min(feet[i].x,feet[i].y)>art.lakeMaximumLift)throw new InvalidOperationException("木阶支撑过高："+points[i]);
     var p=points[i];p.y=y;points[i]=p;
    }
    for(int i=1;i<points.Count;i++)if(Mathf.Abs(points[i].y-points[i-1].y)>art.lakeStepRise+.001f)throw new InvalidOperationException("木阶单步高差超标。");
    return new SandboxAccessFlight{treads=points.ToArray(),feet=feet};
   }
  }
 }
}
