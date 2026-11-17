using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
using Snowrail.Intro;
namespace Snowrail.Map.Regions {
 [DefaultExecutionOrder(100)] public sealed class SandboxAtmosphere:MonoBehaviour {
  public SandboxAtmosphereProfile profile;
  public RegionAtlasJourney Journey{get;private set;}
  public float VisibilityRadius{get;private set;}
  public Color Haze{get;private set;}
  public float Night{get;private set;}
  public float MapFloor{get;private set;}=-12;
  public Vector3 Center=>Journey&&Journey.cars.Length>0?(Journey.cars[0].position+Journey.cars[Journey.cars.Length-1].position)*.5f:Vector3.zero;
  public WeatherType Weather{get;private set;}
  public float Hour{get;private set;}
  public bool CanSee(Vector3 point)=>Vector2.Distance(new Vector2(point.x,point.z),new Vector2(Center.x,Center.z))<=VisibilityRadius;
  RegionAtlasView view;Light sun;SandboxWeatherView mapWeather,windowWeather;SandboxNightLights lamps;
  float nextReveal;ParticleSystem snow;Material snowMaterial,boardMaterial;Color oldAmbient;AmbientMode oldMode;float oldIntensity;bool oldFog;
  void Start(){
   Journey=GetComponentInChildren<RegionAtlasJourney>();view=GetComponentInChildren<RegionAtlasView>();
   if(!profile)profile=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);profile.Validate();
   view.weatherVisibility=true;view.closeSize=profile.closeSize;view.zoomPerNotch=profile.zoomPerNotch;
   Journey.world.Initialize();foreach(var c in Journey.world.Plan.nature.cells)MapFloor=Mathf.Min(MapFloor,c.bed-2);
   oldAmbient=RenderSettings.ambientLight;oldMode=RenderSettings.ambientMode;oldIntensity=RenderSettings.ambientIntensity;oldFog=RenderSettings.fog;
   sun=GetComponentInChildren<Light>();if(!sun){var go=new GameObject("沙盘日月光");go.transform.SetParent(transform);sun=go.AddComponent<Light>();sun.type=LightType.Directional;}
   mapWeather=new SandboxWeatherView(view.mapCamera,profile,Journey.world,false);windowWeather=new SandboxWeatherView(view.windowCamera,profile,Journey.world,true);
   CreateBoard();lamps=new SandboxNightLights(this);CreateSnow();Refresh(true);
  }
  void Update(){if(Journey)Refresh(false);}
  public void Refresh(bool instant){
   var state=GameManager.Instance?.State.World;if(state==null)return;
   Hour=state.HourOfDay;Weather=state.Weather;
   float radius=profile.Radius(Journey.world.Plan.hexRadius,Weather);
   VisibilityRadius=instant?radius:Mathf.Lerp(VisibilityRadius,radius,1-Mathf.Exp(-Time.unscaledDeltaTime*2));
   var light=IntroLightingProfile.Evaluate(Hour);Night=1-Mathf.SmoothStep(0,1,light.SunIntensity*2);
   // Same cold day/night palette as intro, without changing its driver or the global clock.
   Haze=HazeAt(profile,light,Night);
   sun.color=Color.Lerp(new Color(light.SunColor.R,light.SunColor.G,light.SunColor.B),new Color(.4f,.55f,.85f),Night);
   sun.intensity=Mathf.Lerp(.08f,1.1f,light.SunIntensity)*(Weather==WeatherType.Blizzard?.55f:.85f);
   var direction=new Vector3(light.SunDirX,light.SunDirY,light.SunDirZ);if(direction.sqrMagnitude>.001f)sun.transform.rotation=Quaternion.LookRotation(-direction);
   sun.shadows=LightShadows.Soft;
   RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;
   RenderSettings.ambientLight=Color.Lerp(new Color(.49f,.58f,.69f),new Color(.07f,.11f,.20f),Night);RenderSettings.ambientIntensity=1;
   foreach(var camera in new[]{view.mapCamera,view.windowCamera}){camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Haze;}
   if(Time.unscaledTime>=nextReveal){nextReveal=Time.unscaledTime+.2f;Journey.world.Reveal(Center,VisibilityRadius);}float rate=profile.snowfall[(int)Weather];
   mapWeather.SetWeather(Center,VisibilityRadius,Haze,MapFloor,rate,Night,Time.time,1-Mathf.InverseLerp(9,35,view.mapCamera.orthographicSize));
   windowWeather.SetWeather(Center,VisibilityRadius,Haze,MapFloor,rate,Night,Time.time);
   lamps.Tick(Night);UpdateSnow();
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
  void CreateSnow(){
   var go=new GameObject("列车附近降雪（固定粒子预算）");go.transform.SetParent(transform);snow=go.AddComponent<ParticleSystem>();snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=snow.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=1600;main.startLifetime=new ParticleSystem.MinMaxCurve(1.5f,3);main.startSize=new ParticleSystem.MinMaxCurve(.018f,.055f);main.startSpeed=0;
   var shape=snow.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(8,.3f,8);
   var velocity=snow.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=.25f;velocity.y=-1.4f;velocity.z=.15f;
   var color=snow.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.7f,.15f),new GradientAlphaKey(.5f,.8f),new GradientAlphaKey(0,1)});color.color=gradient;
   var renderer=snow.GetComponent<ParticleSystemRenderer>();snowMaterial=new Material(profile.particleShader);renderer.sharedMaterial=snowMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
   snow.Play();
  }
  void UpdateSnow(){
   snow.transform.position=Center+Vector3.up*2.8f;
   var main=snow.main;main.startColor=Color.Lerp(new Color(.8f,.9f,1),new Color(.18f,.28f,.47f),Night);
   var emission=snow.emission;emission.rateOverTime=profile.snowfall[(int)Weather];
   var velocity=snow.velocityOverLifetime;velocity.x=Weather==WeatherType.Blizzard?2:.25f;velocity.y=Weather==WeatherType.Hail?-3:-1.4f;
   // A single bounded emitter serves both cameras because the inset looks from this same train.
   var shape=snow.shape;shape.scale=new Vector3(Mathf.Max(5,VisibilityRadius*2),.3f,Mathf.Max(5,VisibilityRadius*2));
  }
  void OnDestroy(){mapWeather?.Dispose();windowWeather?.Dispose();lamps?.Dispose();if(snowMaterial)Destroy(snowMaterial);if(boardMaterial)Destroy(boardMaterial);
   if(Journey){RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientMode=oldMode;RenderSettings.ambientIntensity=oldIntensity;RenderSettings.fog=oldFog;}}
 }
}
