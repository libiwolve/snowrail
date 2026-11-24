using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions {
 [Serializable] public sealed class SandboxOpeningWarning {
  public string placeId,settlementId,knowledge;
  public Vector3 position;
  public float distance;
  public PcgRadiationBand trainRadiation;
 }
 // Read-only fact query for the event owner. No publishing, focus, rewards or deduplication here.
 public static class SandboxOpeningLandmark {
  public static bool TryRead(RegionAtlasWorld world,Vector3 trainPosition,float range,ISet<string> confirmed,out SandboxOpeningWarning warning){
   warning=null;
   if(!world||world.Plan==null||world.Plan.opening==null||range<=0)return false;
   var layout=world.Plan.opening;if(string.IsNullOrEmpty(layout.settlementId))return false;
   string id=world.Plan.worldId+"/"+layout.settlementId+"/radiation-boundary";
   bool external=confirmed!=null&&confirmed.Contains(id);SandboxOpeningAnchor nearest=null;float distance=range;
   foreach(var a in layout.anchors){
    if(a.role!="warning")continue;
    float d=SandboxDemoRouteBuilder.Flat(trainPosition,a.position);if(d>distance)continue;
    if(!world.Plan.Coordinates(a.position,out int ri,out int col,out int row))continue;
    if(!external&&!world.IsKnown(ri,col,row))continue;
    nearest=a;distance=d;
   }
   if(nearest==null)return false;
   warning=new SandboxOpeningWarning{placeId=id,settlementId=layout.settlementId,knowledge=external?"ConfirmedPlace":"RevealedArea",position=nearest.position,distance=distance,
    trainRadiation=AtlasFalloutRules.Read(world.Plan,trainPosition,-1,false,out _,out _)};
   return true;
  }
 }
}
