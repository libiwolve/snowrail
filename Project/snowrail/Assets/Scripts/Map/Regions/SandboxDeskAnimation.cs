using UnityEngine;
using Snowrail.Core;
using Snowrail.Interior;

namespace Snowrail.Map.Regions {
 // Only the map's four props. Existing Interior drivers are reused, never edited.
 public sealed class SandboxDeskAnimation:MonoBehaviour {
  ClockHandDriver clock;ThermometerDriver thermometer;float hour,temperature,settle;bool initialized;
  public static void Install(Transform table,SandboxTabletopProfile profile){
   if(!table||!profile||table.GetComponent<SandboxDeskAnimation>())return;
   var clock=Replace(table,"Clock",profile.clockPresentation);
   var therm=Replace(table,"Thermometer",profile.thermometerPresentation);
   var lamp=Replace(table,"Lamp",profile.lampPresentation);
   var driver=table.gameObject.AddComponent<SandboxDeskAnimation>();driver.settle=profile.instrumentSettleSeconds;
   driver.clock=clock?clock.GetComponentInChildren<ClockHandDriver>():null;
   driver.thermometer=therm?therm.GetComponentInChildren<ThermometerDriver>():null;
   // Manual setters receive a smoothed read-only projection of GameState, not a separate clock.
   if(driver.clock)driver.clock.enabled=false;if(driver.thermometer)driver.thermometer.enabled=false;
   if(lamp)foreach(var light in lamp.GetComponentsInChildren<Light>()){
    light.range*=Mathf.Abs(lamp.transform.lossyScale.x);light.cullingMask=1<<30;light.shadows=LightShadows.None;
   }
   if(lamp)lamp.AddComponent<SandboxDeskLamp>().Initialize(table,profile);
  }
  static GameObject Replace(Transform table,string name,GameObject prefab){
   var old=table.Find(name);if(!old||!prefab)return null;
   var next=Instantiate(prefab,old.parent,false);next.name=name+" · 沙盘表现";
   next.transform.localPosition=old.localPosition;next.transform.localRotation=old.localRotation;next.transform.localScale=old.localScale;
   foreach(var part in next.GetComponentsInChildren<Transform>(true))part.gameObject.layer=30;
   old.gameObject.SetActive(false);return next;
  }
  void LateUpdate(){
   var w=GameManager.Instance?.State?.World;if(w==null)return;
   if(!initialized){hour=w.HourOfDay;temperature=w.OutsideTemperature;initialized=true;}
   float f=1-Mathf.Exp(-Time.unscaledDeltaTime*5/Mathf.Max(.05f,settle));
   hour=Mathf.Repeat(hour+Mathf.DeltaAngle(hour*15,w.HourOfDay*15)/15*f,24);
   temperature=Mathf.Lerp(temperature,w.OutsideTemperature,f);
   if(clock)clock.SetManualHour(hour);if(thermometer)thermometer.SetManualTemperature(temperature);
  }
 }
}
