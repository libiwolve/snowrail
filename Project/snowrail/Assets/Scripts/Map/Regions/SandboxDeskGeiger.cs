using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions {
 // A map-table instrument, independent from the teammate's cabin implementation.
 [DisallowMultipleComponent] public sealed class SandboxDeskGeiger:MonoBehaviour {
  SandboxSceneEntry entry;RegionAtlasJourney journey;RegionAtlasView view;SandboxAudioProfile profile;
  AudioSource clicks;GameObject presentation;System.Random random=new System.Random(57113);
  Material warningMaterial;Renderer warningLens;float warningPhase;public bool WarningLit{get;private set;}
  float accumulated,nextPulse=1;public float ClicksPerSecond{get;private set;}
  public int ClickCount{get;private set;}public PcgRadiationBand Band{get;private set;}
  public static void Install(SandboxSceneEntry entry,RegionAtlasJourney journey,RegionAtlasView view){
   var profile=Resources.Load<SandboxAudioProfile>(SandboxAudioProfile.ResourcePath);
   if(!entry.tabletop||!profile||!profile.enabledGeiger||entry.GetComponent<SandboxDeskGeiger>())return;
   if(profile.geigerClicks==null||profile.geigerClicks.Length==0||Array.Exists(profile.geigerClicks,c=>!c)||!profile.geigerPresentation){Debug.LogWarning("沙盘盖格素材或桌面模型缺失，未启动。");return;}
   var meter=entry.gameObject.AddComponent<SandboxDeskGeiger>();meter.entry=entry;meter.journey=journey;meter.view=view;meter.profile=profile;meter.Create();
  }
  void Create(){
   var top=entry.tabletop.Find("台面")?.GetComponent<Renderer>();if(!top){enabled=false;return;}
   var bounds=top.bounds;presentation=Instantiate(profile.geigerPresentation,entry.tabletop);presentation.name="Geiger · 沙盘桌面计数器";
   presentation.transform.position=new Vector3(bounds.center.x+bounds.extents.x*profile.geigerTablePosition.x,bounds.max.y,bounds.center.z+bounds.extents.z*profile.geigerTablePosition.y);
   presentation.transform.rotation=Quaternion.identity;
   float scale=bounds.size.x/1.6f;var inherited=entry.tabletop.lossyScale;
   presentation.transform.localScale=new Vector3(scale/inherited.x,scale/inherited.y,scale/inherited.z);
   foreach(var child in presentation.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
   clicks=presentation.AddComponent<AudioSource>();clicks.playOnAwake=false;clicks.loop=false;clicks.spatialBlend=0;clicks.priority=48;
   var lens=GameObject.CreatePrimitive(PrimitiveType.Sphere);lens.name="Radiation warning lens";Destroy(lens.GetComponent<Collider>());
   lens.transform.SetParent(presentation.transform,false);lens.transform.localPosition=new Vector3(.01f,.084f,-.025f);lens.transform.localScale=new Vector3(.023f,.012f,.023f);lens.layer=30;
   warningLens=lens.GetComponent<Renderer>();warningMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));warningLens.sharedMaterial=warningMaterial;UpdateWarning(0);
   // The listener belongs to the miniature train; physical distance to the oversized
   // desk is not a useful loudness model. Project the instrument to stereo instead.
  }
  void Update(){
   if(!clicks||!journey.Convoy||journey.cars.Length==0)return;
   var plan=journey.world.Plan;var point=journey.cars[0].position;
   Band=AtlasFalloutRules.Read(plan,point,-1,false,out _,out _);
   UpdateWarning(Time.timeScale>0?Time.unscaledDeltaTime:0);
   if(!profile.enabledAudio||!profile.enabledGeiger||Time.timeScale<=0||AudioListener.pause){accumulated=0;clicks.Stop();return;}
   float target=Rate(plan,point,Band,journey.Convoy.CurrentSpeed>.05f,profile);
   ClicksPerSecond=Mathf.Lerp(ClicksPerSecond,target,1-Mathf.Exp(-Time.unscaledDeltaTime*5));
   accumulated+=Mathf.Min(Time.unscaledDeltaTime,.1f)*ClicksPerSecond;
   float pan=.15f;
   if(view.mapCamera){var screen=view.mapCamera.WorldToViewportPoint(presentation.transform.position);if(screen.z>0)pan=Mathf.Clamp((screen.x-.5f)*1.2f,-.6f,.6f);}
   clicks.panStereo=entry.CabinPrimary?0:pan;
   if(accumulated<nextPulse)return;
   accumulated=0;nextPulse=.65f+(float)random.NextDouble()*.7f;
   var clip=profile.geigerClicks[random.Next(profile.geigerClicks.Length)];clicks.pitch=.97f+(float)random.NextDouble()*.06f;
   float gain=profile.geigerVolume*(entry.CabinPrimary?profile.cabinGeiger:1)*(view.EventTableOpen?.8f:1);
   clicks.PlayOneShot(clip,gain);ClickCount++;
  }
  public static float Rate(RegionAtlasPlan plan,Vector3 point,PcgRadiationBand band,bool moving,SandboxAudioProfile config){
   if(band==PcgRadiationBand.Restricted)return config.restrictedClicks;
   if(band==PcgRadiationBand.Caution)return config.cautionClicks;
   float baseline=moving?config.travelClicks:config.idleClicks;
   if(band==PcgRadiationBand.Unknown||plan.fallout==null||config.geigerApproachDistance<=0)return baseline;
   float distance=float.PositiveInfinity;
   foreach(var z in plan.fallout.zones){
    var v=new Vector2(point.x-z.origin.x,point.z-z.origin.z);
    distance=Mathf.Min(distance,Mathf.Max(0,v.magnitude-z.coreRadius));
    float along=Vector2.Dot(v,z.wind),across=v.x*z.wind.y-v.y*z.wind.x;
    if(along>=0&&z.reach>0&&z.width>0){float q=Mathf.Sqrt(along*along/(z.reach*z.reach)+across*across/(z.width*z.width));distance=Mathf.Min(distance,Mathf.Max(0,(q-1)*Mathf.Min(z.reach,z.width)));}
   }
   // Artistic early clicks from the existing fallout geometry, not extra damage zones
   // or a physical dose estimate. Authoritative Band above stays unchanged.
   return Mathf.Lerp(baseline,Mathf.Min(3,config.cautionClicks),1-Mathf.SmoothStep(0,1,distance/config.geigerApproachDistance));
  }
  void UpdateWarning(float delta){
   bool danger=Band==PcgRadiationBand.Caution||Band==PcgRadiationBand.Restricted;
   if(danger)warningPhase=Mathf.Repeat(warningPhase+delta*(Band==PcgRadiationBand.Restricted?profile.restrictedFlashHz:profile.cautionFlashHz),1);else warningPhase=0;
   WarningLit=profile.enabledGeiger&&profile.geigerWarningLamp&&danger&&warningPhase<.35f;
   if(warningMaterial)warningMaterial.SetColor("_BaseColor",WarningLit?profile.geigerWarningColor*2:new Color(.055f,.008f,.006f));
  }
  void OnDisable(){accumulated=0;WarningLit=false;if(warningMaterial)warningMaterial.SetColor("_BaseColor",new Color(.055f,.008f,.006f));if(clicks)clicks.Stop();}
  void OnDestroy(){if(presentation)Destroy(presentation);if(warningMaterial)Destroy(warningMaterial);}
 }
}
