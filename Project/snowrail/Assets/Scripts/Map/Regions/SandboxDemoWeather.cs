using System;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Map.Regions {
 // Map-only authored weather regions. No clock, train, event or exploration writes.
 [DefaultExecutionOrder(50),DisallowMultipleComponent]
 public sealed class SandboxDemoWeather:MonoBehaviour {
  SandboxDemoJourney demo;int current=-1;float nextCheck;
  public int CurrentBand=>current;
  public void Initialize(SandboxDemoJourney value){
   demo=value;var bands=demo.config.weatherBands;
   if(bands==null||bands.Length==0||bands[0]==null||bands[0].from!=0)throw new InvalidOperationException("演示天气必须从首站0开始。");
   for(int i=0;i<bands.Length;i++)if(bands[i]==null||!Enum.IsDefined(typeof(WeatherType),bands[i].weather)||bands[i].from<0||bands[i].from>1||(i>0&&bands[i].from<=bands[i-1].from))
    throw new InvalidOperationException("演示天气地带必须按路段顺序配置且不重复。");
  }
  void Update(){
   if(!demo||!demo.config.routeWeather||Time.timeScale<=0||Time.unscaledTime<nextCheck)return;
   nextCheck=Time.unscaledTime+.2f;
   var journey=demo.journey;var manager=GameManager.Instance;
   if(!manager||!journey.Convoy||journey.cars.Length==0)return;
   var itinerary=demo.Itinerary;var position=journey.cars[0].position;
   float arc=RegionAtlasPlan.ClosestArc(itinerary.route.points,position);
   var delta=AtlasRailGeometry.At(itinerary.route.points,arc)-position;delta.y=0;
   // Taking a different branch does not carry this route's weather sequence with it.
   if(delta.sqrMagnitude>demo.config.weatherCorridor*demo.config.weatherCorridor)return;
   int band=FindBand(demo.config,itinerary.departureArc,itinerary.route.stopArc,arc,current);
   if(band==current)return;
   current=band;manager.SetWeather(demo.config.weatherBands[band].weather);
   // Apply only at a boundary. Manual weather preview can override within a band.
  }
  public static int FindBand(SandboxDemoRouteProfile config,float departure,float arrival,float arc,int previous){
   float length=Mathf.Max(.001f,arrival-departure),distance=arc-departure;var bands=config.weatherBands;int target=0;
   for(int i=1;i<bands.Length;i++)if(distance>=bands[i].from*length)target=i;
   if(previous<0||previous>=bands.Length||target==previous)return target;
   float margin=Mathf.Max(0,config.weatherBoundaryMargin);
   if(target>previous&&distance<bands[target].from*length+margin)return previous;
   if(target<previous&&distance>bands[previous].from*length-margin)return previous;
   return target;
  }
 }
}
