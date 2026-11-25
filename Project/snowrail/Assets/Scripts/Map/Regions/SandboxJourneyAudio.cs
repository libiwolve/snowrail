using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions {
 // Scene-owned map ambience. Reads the real train/world; never advances time or resolves events.
 [DefaultExecutionOrder(-50),DisallowMultipleComponent] public sealed class SandboxJourneyAudio:MonoBehaviour {
  public SandboxAudioProfile profile;
  SandboxSceneEntry entry;RegionAtlasJourney journey;RegionAtlasView view;
  AudioSource wind,rail,lake,undertone;AudioLowPassFilter windFilter,railFilter;
  float nextOwners;bool otherMusic,otherRail;bool started,suspended;
  public float LakeProximity{get;private set;}
  public bool InFallout{get;private set;}
  public float UndertoneProximity{get;private set;}
  public static void Install(SandboxSceneEntry entry,RegionAtlasJourney journey,RegionAtlasView view){
   var p=Resources.Load<SandboxAudioProfile>(SandboxAudioProfile.ResourcePath);
   if(!p||!p.enabledAudio||entry.GetComponent<SandboxJourneyAudio>())return;
   var a=entry.gameObject.AddComponent<SandboxJourneyAudio>();a.profile=p;a.entry=entry;a.journey=journey;a.view=view;
  }
  void Start(){
   if(!profile||!journey){enabled=false;return;}
   Snowrail.Audio.JourneyMusic.Ensure();
   wind=Source("户外风雪",profile.wind,true);
   rail=Source("实际车速·铁轨",profile.rail,true);lake=Source("已发现湖岸·风息",profile.lake,true);
   undertone=Source("已知军址外围·低音推波",profile.undertone,true);
   windFilter=wind.gameObject.AddComponent<AudioLowPassFilter>();railFilter=rail.gameObject.AddComponent<AudioLowPassFilter>();
   ScanOwners();started=true;
  }
  AudioSource Source(string label,AudioClip clip,bool loop){
   var go=new GameObject("沙盘音景 · "+label);go.transform.SetParent(transform,false);
   var a=go.AddComponent<AudioSource>();a.playOnAwake=false;a.clip=clip;a.loop=loop;a.spatialBlend=0;a.volume=0;a.priority=160;
   return a;
  }
  void ScanOwners(){
   otherMusic=false;otherRail=false;
   foreach(var a in FindObjectsOfType<AudioSource>()){
    if(a.transform.IsChildOf(transform)||!a.isPlaying||!a.clip||a.volume<=.001f)continue;
    otherMusic|=a.clip==profile.music;
    otherRail|=a.clip==profile.rail||a.clip==profile.originalRail;
   }
   nextOwners=Time.unscaledTime+1;
  }
  void Update(){
   if(!started||!journey.Convoy||journey.cars.Length==0)return;
   if(Time.unscaledTime>=nextOwners)ScanOwners();
   var state=GameManager.Instance.State.World;var head=journey.cars[0].position;var world=journey.world;
   float speed=Mathf.Clamp01(journey.Convoy.CurrentSpeed/Mathf.Max(.1f,profile.referenceSpeed));
   var band=AtlasFalloutRules.Read(world.Plan,head,-1,false,out _,out _);
   InFallout=band==PcgRadiationBand.Caution||band==PcgRadiationBand.Restricted;
   // A known visual warning can carry unease even on a safe detour. It is not a dose alarm.
   UndertoneProximity=0;
   if(profile.enabledUndertone&&SandboxOpeningLandmark.TryRead(world,head,profile.undertoneReach,null,out var warning))
    UndertoneProximity=1-Mathf.SmoothStep(0,1,warning.distance/Mathf.Max(1,profile.undertoneReach));
   LakeProximity=0;
   foreach(var f in world.Plan.iceFishing??System.Array.Empty<AtlasIceFish>()){
    // An unseen fishing spot is not announced by an audio locator.
    if(view.Chart==null||!view.Chart.Data.KnowsPlace(world.Plan.worldId+"/"+f.id))continue;
    LakeProximity=Mathf.Max(LakeProximity,1-Mathf.SmoothStep(0,1,Vector3.Distance(head,f.bank)/Mathf.Max(1,profile.lakeReach)));
   }
   float step=1-Mathf.Exp(-Time.unscaledDeltaTime*3/Mathf.Max(.1f,profile.fadeSeconds));
   float background=view.EventTableOpen?profile.eventBackground:1;
   float cabin=entry.CabinPrimary?1:0;
   bool paused=!profile.enabledAudio||Time.timeScale<=0||AudioListener.pause;
   if(paused!=suspended){
    suspended=paused;
    if(paused){foreach(var a in new[]{wind,rail,lake,undertone})a.Pause();}
    else ScanOwners(); // Only Mix may resume a source after checking current ownership.
   }
   Snowrail.Audio.JourneyMusic.Ensure()?.SetLevel(profile.musicVolume*background*(InFallout?profile.dangerMusic:1));
   Mix(wind,paused?0:profile.windVolume*profile.WindStrength(state.Weather)*Mathf.Lerp(1,profile.cabinWind,cabin)*background*(1-LakeProximity*.25f),step,true);
   Mix(rail,otherRail||paused?0:profile.railVolume*Mathf.Sqrt(speed)*background,step,!otherRail);
   Mix(lake,paused?0:profile.lakeVolume*LakeProximity*(1-speed*.7f)*background*Mathf.Lerp(1,.4f,cabin),step,true);
   float tensionStep=1-Mathf.Exp(-Time.unscaledDeltaTime*3/Mathf.Max(.1f,profile.undertoneFadeSeconds));
   Mix(undertone,paused||otherMusic?0:profile.undertoneVolume*UndertoneProximity*background*Mathf.Lerp(1,.65f,cabin),tensionStep,!otherMusic);
   if(!suspended&&undertone.isPlaying&&undertone.volume<.0001f)undertone.Stop();
   rail.pitch=Mathf.Lerp(.65f,1,speed);
   windFilter.cutoffFrequency=Mathf.Lerp(windFilter.cutoffFrequency,Mathf.Lerp(6800,1500,cabin),step);
   railFilter.cutoffFrequency=Mathf.Lerp(railFilter.cutoffFrequency,Mathf.Lerp(5200,2100,cabin),step);
  }
  void Mix(AudioSource source,float target,float step,bool owns){
   source.volume=Mathf.Lerp(source.volume,target,step);
   if(suspended)return;
   // Don't restart a finished music track every frame; only loops run indefinitely.
   if(!owns){if(source.isPlaying)source.Pause();return;}
   if(source.clip&&!source.isPlaying&&source.volume>.0001f){
    source.UnPause();
    if(!source.isPlaying)source.Play();
   }
  }
  void OnDisable(){if(!started)return;foreach(var a in new[]{wind,rail,lake,undertone})if(a)a.Pause();}
  void OnEnable(){if(started)nextOwners=0;}
  void OnDestroy(){foreach(var a in new[]{wind,rail,lake,undertone})if(a)Destroy(a.gameObject);}
 }
}
