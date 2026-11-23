using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
using Snowrail.Intro;
using Unity.Profiling;
namespace Snowrail.Map.Regions {
 [DefaultExecutionOrder(100)] public sealed class SandboxAtmosphere:MonoBehaviour {
  static readonly ProfilerMarker weatherMarker=new ProfilerMarker("Snowrail.Atmosphere.Update");
  static readonly ProfilerMarker revealMarker=new ProfilerMarker("Snowrail.Atmosphere.Reveal");
  static readonly ProfilerMarker snowMarker=new ProfilerMarker("Snowrail.Atmosphere.Snow");
  static readonly ProfilerMarker cloudsMarker=new ProfilerMarker("Snowrail.Atmosphere.Clouds");
  public SandboxAtmosphereProfile profile;
  public RegionAtlasJourney Journey{get;private set;}
  public float VisibilityRadius{get;private set;}
  public Color Haze{get;private set;}
  public float Night{get;private set;}
  public float MapFloor{get;private set;}=-12;
  public Vector3 Center=>Journey&&Journey.cars.Length>0?(Journey.cars[0].position+Journey.cars[Journey.cars.Length-1].position)*.5f:Vector3.zero;
  public WeatherType Weather{get;private set;}
  public float Hour{get;private set;}
  public bool CanSee(Vector3 point){
   if(!Journey||Journey.cars.Length==0)return false;
   var head=Journey.cars[0];var front=profile.FrontVisibility(head.position,head.forward,VisibilityRadius);
   float r2=VisibilityRadius*VisibilityRadius;
   return HorizontalDistance(point,Center)<=r2||HorizontalDistance(point,head.position)<=r2||(profile.trainEffects?profile.InHeadlight(point,head.position,head.forward,VisibilityRadius):HorizontalDistance(point,front)<=r2);
  }
  static float HorizontalDistance(Vector3 a,Vector3 b){var d=a-b;return d.x*d.x+d.z*d.z;}
  RegionAtlasView view;Light sun,priorSun;SandboxWeatherView mapWeather,windowWeather;SandboxNightLights lamps;
  Camera boundWindow;bool boundPlaceholder,boundSharedSky;SandboxCabinView cabin;SandboxWindowEnvironment boundEnvironment;
  float nextReveal;SandboxLocalSnow snow;Material boardMaterial;Color oldAmbient;AmbientMode oldMode;float oldIntensity;bool oldFog;
  static readonly Color DayAmbient=new Color(.49f,.58f,.69f);
  static readonly int JourneyAmbient=Shader.PropertyToID("_JourneyAmbient");Vector4 oldJourneyAmbient;
  bool ownsEnvironment;SandboxTrainEffects trainEffects;Transform effectsHead;
  Vector4 weatherAppearance;bool weatherAppearanceReady;SandboxClouds clouds;
  float skyClarity,auroraVisibility,moonlightStrength;
  SandboxAurora aurora;
  SandboxAtmosphereProfile ownedProfile,sourceProfile;
  void Start(){InitializePresentation();Refresh(true);}
  void InitializePresentation(){
   if(snow!=null)return;
   if(!Journey)Journey=GetComponentInChildren<RegionAtlasJourney>();if(!view)view=GetComponentInChildren<RegionAtlasView>();
   if(!profile)profile=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
   var demo=Journey.GetComponent<SandboxDemoJourney>();
   if(demo){
    if(!demo.config||demo.config.visibilityCells<=0)throw new System.InvalidOperationException("演示视距配置缺失。");
    sourceProfile=profile;ownedProfile=Instantiate(profile);ownedProfile.name=profile.name+" · 两站演示";
    ownedProfile.visibilityCells=demo.config.visibilityCells;profile=ownedProfile;
   }
   profile.Validate();view.SetWeatherProfile(profile);
   view.weatherVisibility=true;view.closeSize=profile.closeSize;view.zoomPerNotch=profile.zoomPerNotch;
   Journey.world.Initialize();foreach(var c in Journey.world.Plan.nature.cells)MapFloor=Mathf.Min(MapFloor,c.bed-2);
   oldAmbient=RenderSettings.ambientLight;oldMode=RenderSettings.ambientMode;oldIntensity=RenderSettings.ambientIntensity;oldFog=RenderSettings.fog;
   oldJourneyAmbient=Shader.GetGlobalVector(JourneyAmbient);
   ownsEnvironment=true;priorSun=RenderSettings.sun;
   foreach(var light in GetComponentsInChildren<Light>())if(light.type==LightType.Directional){sun=light;break;}
   if(!sun){var go=new GameObject("沙盘日月光");go.transform.SetParent(transform);sun=go.AddComponent<Light>();sun.type=LightType.Directional;}
   RenderSettings.sun=sun;
   CreateBoard();lamps=new SandboxNightLights(this);snow=new SandboxLocalSnow(transform,profile,view.mapCamera,view.windowCamera,Journey.world);
   var cloudProfile=Resources.Load<SandboxCloudProfile>(SandboxCloudProfile.ResourcePath);
   if(!cloudProfile)throw new System.InvalidOperationException("缺少 Sandbox/Clouds 立体云配置。");
   clouds=new SandboxClouds(transform,cloudProfile);
   if(profile.nightSky){aurora=new SandboxAurora(transform,profile.nightSky);clouds.Aurora=aurora;}
   SyncTrainEffects();
   mapWeather=new SandboxWeatherView(view.mapCamera,profile,Journey.world,false,clouds);
  }
  void Update(){if(Journey)Refresh(false);}
  public void Refresh(bool instant){
   var state=GameManager.Instance?.State.World;if(state==null)return;
   ApplyWeather(state.HourOfDay,state.Weather,instant,0);
  }
  public void RefreshPreview(RegionAtlasJourney previewJourney,RegionAtlasView previewView,float hour,WeatherType weather,float delta){
   if(Application.isPlaying)throw new System.InvalidOperationException("预览天气仅供编辑状态使用。");
   Journey=previewJourney;view=previewView;
   InitializePresentation();ApplyWeather(hour,weather,true,delta);
  }
  void ApplyWeather(float hour,WeatherType weather,bool instant,float previewDelta){
   using var sample=weatherMarker.Auto();
   SyncWindowCamera();Hour=hour;Weather=weather;
   float weatherBlend=instant||!weatherAppearanceReady||profile.weatherTransitionSeconds<=0?1:1-Mathf.Exp(-Time.unscaledDeltaTime*3/profile.weatherTransitionSeconds);
   weatherAppearance=Vector4.Lerp(weatherAppearance,profile.WeatherAppearance(Weather),weatherBlend);weatherAppearanceReady=true;
   float radius=profile.Radius(Journey.world.Plan.hexRadius,Weather);
   VisibilityRadius=instant?radius:Mathf.Lerp(VisibilityRadius,radius,1-Mathf.Exp(-Time.unscaledDeltaTime*2));
   var light=IntroLightingProfile.Evaluate(Hour);Night=1-Mathf.SmoothStep(0,1,light.SunIntensity*2);
   if(profile.nightSky){
    skyClarity=Mathf.Lerp(skyClarity,profile.nightSky.ClearSky(Weather),weatherBlend);
    auroraVisibility=Mathf.Lerp(auroraVisibility,Weather==WeatherType.Aurora?1:0,weatherBlend);
    moonlightStrength=Mathf.Lerp(moonlightStrength,Weather==WeatherType.MoonlitNight?profile.nightSky.moonlitMoonlight:profile.nightSky.clearMoonlight,weatherBlend);
   }
   // Same cold day/night palette as intro, without changing its driver or the global clock.
   Haze=HazeAt(profile,light,Night);
   view.Chart?.SetWeather(Weather,Haze,profile.airSaturation,Night,MapFloor);
   if(view.Chart!=null)view.Chart.Clouds=clouds;
   // Mix the remaining warm sunlight and cool fill by their contributions, not by the lamp/night curve.
   profile.DirectionalLight(light,out var sunColor,out float sunIntensity);sun.color=sunColor;
   sun.intensity=sunIntensity*weatherAppearance.w;
   var direction=new Vector3(light.SunDirX,light.SunDirY,light.SunDirZ);if(direction.sqrMagnitude>.001f)sun.transform.rotation=Quaternion.LookRotation(-direction);
   if(profile.nightSky){
    float moonlight=profile.nightSky.Night(Hour)*skyClarity*moonlightStrength;
    sun.color=Color.Lerp(sun.color,profile.nightSky.moonColor,moonlight/Mathf.Max(.001f,sun.intensity+moonlight));sun.intensity+=moonlight;
    var moonDirection=profile.nightSky.MoonDirection(Hour);
    if(moonlight>0)sun.transform.rotation=Quaternion.LookRotation(-Vector3.Slerp(direction.normalized,moonDirection,profile.nightSky.Night(Hour)));
   }
   sun.shadows=LightShadows.Soft;
   RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;
   RenderSettings.ambientLight=profile.AmbientLight(light);RenderSettings.ambientIntensity=1;
   // Preserve the authored daytime tree fill, then attenuate it by the same linear
   // environment change as the terrain. Fixed legacy fill otherwise glows all night.
   var ambient=RenderSettings.ambientLight.linear;var day=DayAmbient.linear;
   Shader.SetGlobalVector(JourneyAmbient,new Vector4(.36f*ambient.r/day.r,.40f*ambient.g/day.g,.44f*ambient.b/day.b,1));
   view.mapCamera.clearFlags=CameraClearFlags.SolidColor;view.mapCamera.backgroundColor=Haze;
   if(instant||Time.unscaledTime>=nextReveal){using var reveal=revealMarker.Auto();nextReveal=Time.unscaledTime+.2f;profile.RevealAroundTrain(Journey.world,Center,Journey.cars[0].position,Journey.cars[0].forward,VisibilityRadius);}
   mapWeather.SetWeather(Center,VisibilityRadius,Haze,MapFloor,Weather,sun,weatherAppearance,light.SunIntensity);windowWeather?.SetWeather(Center,VisibilityRadius,Haze,MapFloor,Weather,sun,weatherAppearance,light.SunIntensity);
   mapWeather.SetNightSky(Hour,skyClarity);windowWeather?.SetNightSky(Hour,skyClarity);
   SyncTrainEffects();
   trainEffects?.Tick(profile,VisibilityRadius,Journey.Convoy?Journey.Convoy.CurrentSpeed:0,Night,previewDelta);
   lamps.Tick(Night,view.Chart?.Data);
   using(snowMarker.Auto())snow.SetWeather(Center,Journey.cars[0].forward,Weather,Night,previewDelta,Journey.Convoy?Journey.Convoy.CurrentSpeed:0,Hour);
   using(cloudsMarker.Auto())clouds.Tick(Center,Weather,Haze,Night,Application.isPlaying?Time.unscaledDeltaTime:previewDelta);
   aurora?.Tick(Center,Hour,auroraVisibility,Application.isPlaying?Time.unscaledDeltaTime:previewDelta);
  }
  void SyncTrainEffects(){
   var head=Journey.cars[0];if(!profile.trainEffects||effectsHead==head&&trainEffects!=null)return;
   trainEffects?.Dispose();effectsHead=head;trainEffects=new SandboxTrainEffects(head,profile.trainEffects);
  }
  void SyncWindowCamera(){
   var environment=view.windowCamera?view.windowCamera.GetComponent<SandboxWindowEnvironment>():null;
   bool shared=environment&&environment.isActiveAndEnabled&&environment.sharedSky;
   if(boundWindow==view.windowCamera&&boundPlaceholder==view.drivePlaceholderWindow&&boundEnvironment==environment&&boundSharedSky==shared)return;
   windowWeather?.Dispose();windowWeather=null;boundWindow=view.windowCamera;boundPlaceholder=view.drivePlaceholderWindow;
   boundEnvironment=environment;boundSharedSky=shared;
   cabin=Journey.GetComponentInChildren<SandboxCabinView>();snow?.SetCabin(cabin);
   snow?.SetWindowEnvironment(environment);
   // External sky remains untouched unless the camera explicitly opts in.
   if(boundWindow&&(shared||boundPlaceholder||cabin&&cabin.Camera==boundWindow))windowWeather=new SandboxWeatherView(boundWindow,profile,Journey.world,true,clouds);
   snow?.SetWindowCamera(boundWindow);
  }
  // Rebuild only the cloud pool and its camera bindings; keep journey knowledge and snow alive.
  public void RebuildClouds(){
   if(clouds==null)return;
   var source=Resources.Load<SandboxCloudProfile>(SandboxCloudProfile.ResourcePath);
   if(!source)throw new System.InvalidOperationException("缺少 Sandbox/Clouds 立体云配置。");
   source.Validate();
   mapWeather?.Dispose();windowWeather?.Dispose();clouds.Dispose();
   clouds=new SandboxClouds(transform,source);
   clouds.Aurora=aurora;
   mapWeather=new SandboxWeatherView(view.mapCamera,profile,Journey.world,false,clouds);windowWeather=null;boundWindow=null;
   if(view.Chart!=null)view.Chart.Clouds=clouds;
   SyncWindowCamera();
  }
  public static Color HazeAt(SandboxAtmosphereProfile profile,IntroLightingState light,float night){
   var fog=IntroLightingProfile.FogColor(light,1.1f,.25f,1);
   return Color.Lerp(Color.Lerp(profile.dayHaze,profile.nightHaze,night),new Color(fog.R,fog.G,fog.B),.25f);
  }
  void CreateBoard(){
   // Cheap backing under unloaded geography: a physical map footprint on the table, not extra terrain.
   var plan=Journey.world.Plan;var mesh=new AtlasMesh();float y=MapFloor;
   mesh.Quad(new Vector3(-1,y,-1),new Vector3(-1,y,plan.Depth*plan.regionRows),new Vector3(plan.Width*plan.regionColumns,y,plan.Depth*plan.regionRows),new Vector3(plan.Width*plan.regionColumns,y,-1));
   boardMaterial=new Material(profile.lampShader);boardMaterial.SetColor("_BaseColor",new Color(.32f,.4f,.48f));mesh.Build("未加载地理的沙盘底纸",transform,boardMaterial);
  }
  void OnDestroy()=>ReleasePresentation();
  public void ReleasePresentation(){aurora?.Dispose();aurora=null;trainEffects?.Dispose();trainEffects=null;mapWeather?.Dispose();windowWeather?.Dispose();lamps?.Dispose();snow?.Dispose();clouds?.Dispose();clouds=null;mapWeather=windowWeather=null;lamps=null;snow=null;
   if(boardMaterial){if(Application.isPlaying)Destroy(boardMaterial);else DestroyImmediate(boardMaterial);boardMaterial=null;}
   if(ownedProfile){profile=sourceProfile;if(Application.isPlaying)Destroy(ownedProfile);else DestroyImmediate(ownedProfile);ownedProfile=null;sourceProfile=null;}
   if(ownsEnvironment){RenderSettings.sun=priorSun;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientMode=oldMode;RenderSettings.ambientIntensity=oldIntensity;RenderSettings.fog=oldFog;Shader.SetGlobalVector(JourneyAmbient,oldJourneyAmbient);ownsEnvironment=false;}}
 }
}
