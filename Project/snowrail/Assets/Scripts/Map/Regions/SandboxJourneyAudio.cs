using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Regions {
 // Scene-owned map ambience. Reads the real train/world; never advances time or resolves events.
 [DefaultExecutionOrder(-50),DisallowMultipleComponent] public sealed class SandboxJourneyAudio:MonoBehaviour {
  public SandboxAudioProfile profile;
  SandboxSceneEntry entry;RegionAtlasJourney journey;RegionAtlasView view;
  AudioSource music,wind,rail,lake,undertone;AudioLowPassFilter windFilter,railFilter;
  Snowrail.Intro.MusicLoop rotation;GameObject player;bool rotationHeld,resumeMusic,lastMusicPlaying;float musicEnvelope,musicGain=1;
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
   if(profile.musicPlayer){player=Instantiate(profile.musicPlayer,transform);rotation=player.GetComponent<Snowrail.Intro.MusicLoop>();
    if(!rotation||!rotation.Source){Debug.LogError("沙盘音乐预制体缺少 Intro MusicLoop 或音源。");enabled=false;return;}
    music=rotation.Source;rotation.Volume=profile.musicVolume;musicEnvelope=music.volume;
   }else music=Source("Intro音乐",profile.music,false);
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
   // A live Intro controller also owns its start delay, pause and deliberate silent gaps.
   // Its AudioSource may be assigned on a different object, so inspect controllers directly.
   foreach(var controller in FindObjectsOfType<Snowrail.Intro.MusicLoop>()){
    if(controller==rotation)continue;
    var source=controller.Source;
    if(controller.isActiveAndEnabled&&!controller.IsStopped&&controller.TrackCount>0&&
       source&&source.isActiveAndEnabled&&source!=music)otherMusic=true;
   }
   foreach(var a in FindObjectsOfType<AudioSource>()){
    if(a.transform.IsChildOf(transform)||!a.isPlaying||!a.clip||a.volume<=.001f)continue;
    otherMusic|=a.clip==profile.music;
    otherRail|=a.clip==profile.rail||a.clip==profile.originalRail;
   }
   nextOwners=Time.unscaledTime+1;
  }
  void Update(){
   if(rotation&&music)music.volume=musicEnvelope; // Restore unattenuated envelope before MusicLoop.Update.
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
    if(paused){foreach(var a in new[]{music,wind,rail,lake,undertone})if(a!=music||!rotation)a.Pause();}
    else ScanOwners(); // Only Mix may resume a source after checking current ownership.
   }
   if(rotation){
    HoldRotation(otherMusic||paused);rotation.Volume=profile.musicVolume;
    musicGain=Mathf.Lerp(musicGain,background*(InFallout?profile.dangerMusic:1),step);
   }else Mix(music,otherMusic||paused?0:profile.musicVolume*background*(InFallout?profile.dangerMusic:1),step,!otherMusic);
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
    if(!source.isPlaying&&(source.loop||!musicPlayed)){source.Play();if(source==music)musicPlayed=true;}
   }
  }
  bool musicPlayed;
  void HoldRotation(bool held){
   if(!rotation||held==rotationHeld)return;
   rotationHeld=held;
   if(held){resumeMusic=music.isPlaying||lastMusicPlaying;rotation.IsPlaying=false;music.Pause();}
   else{if(resumeMusic)music.UnPause();resumeMusic=false;rotation.IsPlaying=true;}
  }
  void LateUpdate(){if(!started||!rotation||!music)return;musicEnvelope=music.volume;music.volume=rotationHeld?0:musicEnvelope*musicGain;if(!rotationHeld&&!AudioListener.pause)lastMusicPlaying=music.isPlaying;}
  void OnDisable(){if(!started)return;HoldRotation(true);foreach(var a in new[]{music,wind,rail,lake,undertone})if(a)a.Pause();}
  void OnEnable(){if(started)nextOwners=0;}
  void OnDestroy(){foreach(var a in new[]{music,wind,rail,lake,undertone})if(a)Destroy(a.gameObject);if(player)Destroy(player);}
 }
}
