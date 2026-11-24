using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 [DefaultExecutionOrder(-400),DisallowMultipleComponent]
 public sealed class SandboxDemoJourney:MonoBehaviour {
  public SandboxDemoRouteProfile config;
  public RegionAtlasJourney journey;
  public SandboxDemoItinerary Itinerary{get;private set;}
  public bool SingleChoice=>config.singleDemoChoice&&SandboxDemoBranch.Exists(journey.world.Plan);
  public bool Allows(AtlasNetworkDecision decision)=>!SingleChoice||decision.nodeId==SandboxDemoBranch.Split&&decision.incomingEdgeId==(config.choiceReverse?SandboxDemoBranch.Continuation:config.choiceEdgeId);
  public System.Collections.Generic.List<AtlasNetworkChoice> Choose(AtlasNetworkDecision decision,string edge){
   if(!Allows(decision)||(edge!=SandboxDemoBranch.Main&&edge!=SandboxDemoBranch.Alternative))throw new InvalidOperationException("不属于演示的唯一选路。");
   return SandboxDemoItinerary.Build(journey.world.Plan,config,journey.world.profile.routeRules.stopBeforeGap,edge==SandboxDemoBranch.Alternative).choices.ToList();
  }
  void Awake(){
   if(!config||!journey||!journey.world||config.cruiseSpeed<=0||config.departureAcceleration<=0||config.arrivalBraking<=0)
    throw new InvalidOperationException("两站演示缺少行程与驾驶参数。");
   var world=journey.world;world.persist=false;world.saveNamespace="-TwoStationDemo";world.Initialize();
   Itinerary=SandboxDemoItinerary.Build(world.Plan,config,world.profile.routeRules.stopBeforeGap);
   float span=journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1;
   if(Itinerary.departureArc<span)throw new InvalidOperationException("演示首站后方轨道不足以容纳当前编组。");
   // Scene return keeps existing progress/choices. Only a fresh demo receives the suggested alignment.
   if(!world.Memory.hasJourney){
    world.Memory.networkChoices=Itinerary.choices.ToList();
    world.Memory.progress=Itinerary.departureArc;world.Memory.hasJourney=true;
   }
   journey.cruiseSpeedOverride=config.cruiseSpeed;
   journey.acceleration=config.departureAcceleration;journey.braking=config.arrivalBraking;
   if(config.routeWeather)gameObject.AddComponent<SandboxDemoWeather>().Initialize(this);
   if(config.departurePlatform){
    var platform=Instantiate(config.departurePlatform,world.transform);
    platform.name="首站候车台 ["+config.departureSiteId+"]";
    platform.transform.SetPositionAndRotation(config.departurePlatformPosition,Quaternion.Euler(0,config.departurePlatformYaw,0));
   }
  }
 }
}
