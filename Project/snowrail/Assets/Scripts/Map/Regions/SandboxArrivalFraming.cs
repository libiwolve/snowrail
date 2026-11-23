using UnityEngine;

namespace Snowrail.Map.Regions {
 // Camera composition only. The target uses already-known physical places;
 // querying it does not observe terrain, move the train, or publish events.
 public sealed class SandboxArrivalFraming {
  readonly SandboxArrivalFrameProfile profile;
  Vector3 offset;
  public SandboxArrivalFraming(SandboxArrivalFrameProfile profile){this.profile=profile;}
  public Vector3 Step(RegionAtlasJourney journey,float size,bool following,float deltaTime){
   if(!following||!profile||!profile.enabledFraming){offset=Vector3.zero;return offset;}
   float scale=Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.closeSize,profile.fullSize,size))
    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.fadeSize,profile.farSize,size)));
   var target=Target(journey);
   offset=Vector3.Lerp(offset,target,1-Mathf.Exp(-Mathf.Max(0,deltaTime)*3/Mathf.Max(.1f,profile.settlingSeconds)));
   // Scaling the rendered offset, rather than only its target, guarantees that
   // a close-up returns to the train even during a fast wheel zoom.
   return offset*scale;
  }
  Vector3 Target(RegionAtlasJourney journey){
   if(!journey||!journey.Convoy||!journey.IsStationary||journey.Returning||journey.EventStopHeld||journey.WaitingForRegion)return Vector3.zero;
   var route=journey.NetworkRoute;
   if(route==null||route.end!=AtlasNetworkEnd.Destination||Mathf.Abs(journey.Convoy.Progress-route.stopArc)>.5f)return Vector3.zero;
   var demo=journey.GetComponent<SandboxDemoJourney>();
   if(!demo||!demo.config||!demo.isActiveAndEnabled)return Vector3.zero;
   var world=journey.world;if(!world||world.Plan==null||journey.cars==null||journey.cars.Length==0||!journey.cars[0])return Vector3.zero;
   var plan=world.Plan;Vector3 sum=Vector3.zero;int count=0;
   bool Known(Vector3 p)=>plan.Coordinates(p,out int ri,out int col,out int row)&&world.IsKnown(ri,col,row);
   foreach(var site in plan.sites)if(site.id==demo.config.destinationSiteId&&Known(site.position)){sum+=site.position;count++;break;}
   // An unseen shore must not steer the camera towards undiscovered content.
   if(count==0)return Vector3.zero;
   foreach(var fish in plan.iceFishing)if(fish.id==SandboxDemoRouteBuilder.FishingId&&Known(fish.bank)){sum+=fish.bank;count++;break;}
   var delta=sum/count-journey.cars[0].position;delta.y=0;
   return Vector3.ClampMagnitude(delta,Mathf.Max(0,profile.maximumOffset));
  }
 }
}
