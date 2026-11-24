using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions {
 // Bake scenery that can be seen from either demo route, not only the rail's own region.
 // Residency is independent of discovery: this never writes exploration memory.
 public static class SandboxDemoPreload {
  public static int[] Regions(RegionAtlasPlan plan,SandboxDemoRouteProfile config,float stopClearance,float trainSpan,SandboxAtmosphereProfile weather){
   if(!weather||weather.weatherVisibility==null||weather.weatherVisibility.Length==0||config.visibilityCells<=0)
    throw new InvalidOperationException("演示预加载缺少天气视距配置。");
   float radius=Mathf.Sqrt(3)*plan.hexRadius*config.visibilityCells*weather.weatherVisibility.Max();
   // Include the forward beam, its offset, and hex corners between consecutive samples.
   float reach=weather.ForwardReach(radius)+(weather.trainEffects?weather.trainEffects.lampPosition.magnitude:0)+plan.hexRadius*2;
   var regions=new SortedSet<int>();
   foreach(bool outer in SandboxDemoBranch.Exists(plan)?new[]{false,true}:new[]{false}){
    var trip=SandboxDemoItinerary.Build(plan,config,stopClearance,outer);
    float first=Mathf.Max(0,trip.departureArc-trainSpan);
    for(float at=first;;at=Mathf.Min(at+.5f,trip.route.stopArc)){
     var p=AtlasRailGeometry.At(trip.route.points,at);
     if(!plan.Coordinates(p,out int index,out _,out _))throw new InvalidOperationException("演示预加载路线超出地图。");
     regions.Add(index);
     foreach(var r in plan.regions){
      float x=Mathf.Clamp(p.x,r.origin.x-plan.hexRadius,r.origin.x+plan.Width+plan.hexRadius);
      float z=Mathf.Clamp(p.z,r.origin.z-plan.hexRadius,r.origin.z+plan.Depth+plan.hexRadius);
      if((p.x-x)*(p.x-x)+(p.z-z)*(p.z-z)<=reach*reach)regions.Add(r.index);
     }
     if(at>=trip.route.stopArc)break;
    }
   }
   return regions.ToArray();
  }
 }
}
