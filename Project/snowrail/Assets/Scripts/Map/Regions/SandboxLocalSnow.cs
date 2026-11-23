using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
using Unity.Profiling;
namespace Snowrail.Map.Regions {
 // Local world-space volumes share one budget. Each camera renders only its own volumes.
 public sealed class SandboxLocalSnow:IDisposable {
  static readonly ProfilerMarker prepareMarker=new ProfilerMarker("Snowrail.Snow.PrepareCamera");
  static readonly Dictionary<Camera,SandboxLocalSnow> maps=new Dictionary<Camera,SandboxLocalSnow>();
  readonly Camera mapCamera;Camera windowCamera;readonly RegionAtlasWorld world;
  readonly SandboxChartProfile chart;
  readonly SandboxAtmosphereProfile profile;readonly Volume map,window,mapWind,windowWind,mapForeground;
  Vector3 train,travelVelocity;WeatherType weather;Color snowColor;bool ready;SandboxCabinView cabin;
  SandboxWindowEnvironment environment;readonly Matrix4x4[] snowSpaces=new Matrix4x4[SandboxWindowEnvironment.MaxSnowSpaces];int snowSpaceCount;
  float lastMapRender=float.NegativeInfinity,lastWindowRender=float.NegativeInfinity;
  Vector3 windowSize;double windowBoundsTime=-1;
  public SandboxLocalSnow(Transform parent,SandboxAtmosphereProfile profile,Camera mapCamera,Camera windowCamera,RegionAtlasWorld world){
   this.profile=profile;this.mapCamera=mapCamera;this.windowCamera=windowCamera;this.world=world;
   chart=Resources.Load<SandboxChartProfile>(SandboxChartProfile.ResourcePath);maps[mapCamera]=this;
   int mapBudget=Mathf.RoundToInt(profile.snowParticleBudget*profile.mapSnowBudgetShare);
   int windowBudget=profile.snowParticleBudget-mapBudget;
   int mapWindBudget=profile.windSnow?Mathf.RoundToInt(mapBudget*profile.windSnowBudgetShare):0;
   int windowWindBudget=profile.windSnow?Mathf.RoundToInt(windowBudget*profile.windSnowBudgetShare):0;
   int foregroundBudget=Mathf.RoundToInt((mapBudget-mapWindBudget)*profile.mapForegroundShare);
   mapForeground=new Volume(parent,profile,foregroundBudget,"沙盘近镜掠雪（共用预算）",false,true);
   map=new Volume(parent,profile,mapBudget-mapWindBudget-foregroundBudget,"沙盘视野降雪（固定粒子预算）");
   window=new Volume(parent,profile,windowBudget-windowWindBudget,"列车附近降雪（固定粒子预算）");
   if(mapWindBudget>0)mapWind=new Volume(parent,profile,mapWindBudget,"沙盘风吹雪（共用预算）",true);
   if(windowWindBudget>0)windowWind=new Volume(parent,profile,windowWindBudget,"车窗风吹雪（共用预算）",true);
   RenderPipelineManager.beginCameraRendering+=Begin;
  }
  public void SetWeather(Vector3 center,Vector3 forward,WeatherType weather,float night,float previewDelta=0,float speed=0,float hour=13){
   train=center;travelVelocity=forward.normalized*speed;this.weather=weather;snowColor=profile.SnowColor(hour,weather);ready=true;
   if(Application.isPlaying){
    // A disabled view receives no render callbacks to update or stop its emitters.
    // Keep recently rendered cameras alive: integrations may render disabled cameras manually.
    if(Idle(mapCamera,lastMapRender)){map.Suspend();mapWind?.Suspend();mapForeground.Suspend();}
    if(Idle(windowCamera,lastWindowRender)){window.Suspend();windowWind?.Suspend();}
   }
   if(!Application.isPlaying&&previewDelta>0){
    // Only the selected preview camera renders. Update both emitters before advancing time,
    // otherwise the hidden view keeps emitting the previous weather until it is selected.
    Prepare(mapCamera);if(windowCamera)Prepare(windowCamera);
    map.Simulate(previewDelta);mapForeground.Simulate(previewDelta);window.Simulate(previewDelta);mapWind?.Simulate(previewDelta);windowWind?.Simulate(previewDelta);
   }
  }
  static bool Idle(Camera camera,float lastRender)=>(!camera||!camera.isActiveAndEnabled)&&Time.unscaledTime-lastRender>.5f;
  public void SetWindowCamera(Camera camera){if(windowCamera==camera)return;window.Suspend();windowWind?.Suspend();windowCamera=camera;windowBoundsTime=-1;}
  public void SetCabin(SandboxCabinView value){cabin=value;}
  public void SetWindowEnvironment(SandboxWindowEnvironment value){environment=value;}
  void UpdateSnowSpaces(){
   snowSpaceCount=0;
   if(environment){if(environment.isActiveAndEnabled)snowSpaceCount=environment.WriteSnowSpaces(snowSpaces);}
   else if(cabin&&cabin.Cabin){snowSpaces[0]=SandboxWindowEnvironment.ToUnitBox(cabin.Cabin,cabin.profile.dryCenter,cabin.profile.dryHalfSize);snowSpaceCount=1;}
  }
  void Begin(ScriptableRenderContext context,Camera camera)=>Prepare(camera);
  void Prepare(Camera camera){
   using var sample=prepareMarker.Auto();
   if(!ready)return;
   if(camera!=mapCamera&&camera!=windowCamera)return;
   UpdateSnowSpaces();
   if(camera==mapCamera){
    lastMapRender=Time.unscaledTime;
    if((camera.cullingMask&~(1<<30))==0){map.Suspend();mapWind?.Suspend();mapForeground.Suspend();return;}
    var bounds=MapBounds();bool afterChart=chart&&chart.enabledChart;
    mapForeground.Update(ForegroundBounds(),weather,snowColor,camera,travelVelocity,snowSpaces,snowSpaceCount,afterChart);
    map.Update(bounds,weather,snowColor,camera,travelVelocity,snowSpaces,snowSpaceCount,afterChart);
    mapWind?.Update(bounds,weather,snowColor,camera,travelVelocity,snowSpaces,snowSpaceCount,afterChart);
   }else if(camera==windowCamera){
    lastWindowRender=Time.unscaledTime;
    var bounds=WindowBounds(camera.transform.position);
    window.Update(bounds,weather,snowColor,camera,travelVelocity,snowSpaces,snowSpaceCount);
    windowWind?.Update(bounds,weather,snowColor,camera,travelVelocity,snowSpaces,snowSpaceCount);
   }
  }
  Bounds WindowBounds(Vector3 eye){
   var target=WindowSnowSize(eye,snowSpaces,snowSpaceCount,profile.snowSpan,profile.windowSnowHeight);
   double now=Time.realtimeSinceStartupAsDouble;
   // Player motion across a doorway must not resize/reseed the field in one frame.
   windowSize=windowBoundsTime<0?target:Vector3.Lerp(windowSize,target,1-Mathf.Exp(-(float)(now-windowBoundsTime)/.25f));
   windowBoundsTime=now;return new Bounds(eye,windowSize);
  }
  internal static Vector3 WindowSnowSize(Vector3 eye,Matrix4x4[] spaces,int count,float span,float height){
   var half=new Vector3(span*.5f,height*.5f,span*.5f);
   for(int i=0;i<count;i++){
    var local=spaces[i].MultiplyPoint3x4(eye);
    if(Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.y),Mathf.Abs(local.z))>1)continue;
    // Only the occupied cabin/gangway: cover its exterior on every side, not the
    // entire consist. Reuse its existing oriented dry box, including model scale.
    var toWorld=spaces[i].inverse;
    for(int corner=0;corner<8;corner++){
     var offset=toWorld.MultiplyPoint3x4(new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1))-eye;
     half.x=Mathf.Max(half.x,Mathf.Abs(offset.x)+span*.5f);
     half.z=Mathf.Max(half.z,Mathf.Abs(offset.z)+span*.5f);
    }
   }
   return half*2;
  }
  Bounds ForegroundBounds(){
   // A separate shallow world-space volume near the overhead lens, not a screen overlay.
   var center=mapCamera.transform.position+mapCamera.transform.forward*5;
   var bounds=new Bounds(center,Vector3.zero);
   for(int i=0;i<8;i++)bounds.Encapsulate(mapCamera.ViewportToWorldPoint(new Vector3(i&1,(i>>1)&1,i<4?2:8)));
   bounds.Expand(profile.mapSnowPadding);return bounds;
  }
  Bounds MapBounds(){
   // Disclosed resident heights only. Browsing never generates terrain or grants knowledge.
   float ground=train.y;var centerRay=mapCamera.ViewportPointToRay(new Vector3(.5f,.5f));
   for(int i=0;i<2;i++)if(AtHeight(centerRay,ground,out var p)&&world&&world.Plan!=null&&
    world.Plan.Coordinates(p,out int ri,out int x,out int z)&&world.IsKnown(ri,x,z)&&world.TryResidentCell(ri,x,z,out var cell))ground=cell.height;
   float low=ground-1,high=ground+profile.snowVolumeHeight;
   var bounds=new Bounds(new Vector3(train.x,(low+high)*.5f,train.z),Vector3.zero);bool first=true;
   for(int corner=0;corner<8;corner++){
    var ray=mapCamera.ViewportPointToRay(new Vector3(corner&1,(corner>>1)&1));if(!AtHeight(ray,corner<4?low:high,out var p))continue;
    if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
   }
   bounds.Expand(new Vector3(profile.mapSnowPadding*2,0,profile.mapSnowPadding*2));return bounds;
  }
  static bool AtHeight(Ray ray,float y,out Vector3 p){p=default;if(Mathf.Abs(ray.direction.y)<.001f)return false;
   float t=(y-ray.origin.y)/ray.direction.y;if(t<0)return false;p=ray.GetPoint(t);return true;}
  internal static void DrawMap(Camera camera,CommandBuffer cmd,float opacity){if(maps.TryGetValue(camera,out var snow)){snow.mapWind?.Draw(cmd,opacity);snow.map.Draw(cmd,opacity);snow.mapForeground.Draw(cmd,opacity);}}
  public void Dispose(){RenderPipelineManager.beginCameraRendering-=Begin;if(maps.TryGetValue(mapCamera,out var current)&&current==this)maps.Remove(mapCamera);map.Dispose();mapForeground.Dispose();window.Dispose();mapWind?.Dispose();windowWind?.Dispose();}
  internal sealed class Volume:IDisposable {
   readonly ParticleSystem snow;readonly ParticleSystemRenderer renderer;readonly Material material;
   readonly SandboxAtmosphereProfile profile;readonly int budget;readonly float peakSnowfall;readonly System.Random random=new System.Random(7241);
   readonly ParticleSystem.Particle[] particles;
   readonly bool windSnow,foreground;readonly Vector2 lifetime;
   Bounds previous;bool started;float rate,previousSizeScale=1;double nextRecycle;
   public int LiveParticles=>snow?snow.particleCount:0;
   public Volume(Transform parent,SandboxAtmosphereProfile profile,int budget,string name,bool windSnow=false,bool foreground=false){
    this.profile=profile;this.budget=budget;this.windSnow=windSnow;this.foreground=foreground;lifetime=windSnow?new Vector2(1.5f,3):new Vector2(3.5f,4.8f);particles=new ParticleSystem.Particle[budget];
    foreach(float intensity in profile.snowfall)peakSnowfall=Mathf.Max(peakSnowfall,intensity);
    var go=new GameObject(name);go.transform.SetParent(parent,false);
    snow=go.AddComponent<ParticleSystem>();snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    var main=snow.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
    main.maxParticles=budget;main.startLifetime=new ParticleSystem.MinMaxCurve(lifetime.x,lifetime.y);main.startSpeed=0;main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
    var shape=snow.shape;shape.shapeType=ParticleSystemShapeType.Box;
    var v=snow.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;
    float flutter=windSnow?profile.windSnowFlutter:profile.snowFlutter;
    var noise=snow.noise;noise.enabled=true;noise.separateAxes=true;noise.strengthX=flutter;noise.strengthY=.02f;noise.strengthZ=flutter*.7f;noise.frequency=windSnow?.4f:.25f;noise.quality=ParticleSystemNoiseQuality.Low;
    var color=snow.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
    gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.14f),new GradientAlphaKey(.65f,.76f),new GradientAlphaKey(0,1)});color.color=gradient;
    renderer=snow.GetComponent<ParticleSystemRenderer>();material=new Material(profile.particleShader);renderer.sharedMaterial=material;
    if(profile.snowTexture)material.SetTexture("_MainTex",profile.snowTexture);material.SetFloat("_HasTexture",profile.snowTexture?1:0);
    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.maxParticleSize=.035f;
    if(windSnow){renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.velocityScale=.25f;renderer.lengthScale=1.2f;renderer.maxParticleSize=.12f;}
    material.SetFloat("_SnowNearFade",windSnow?.55f:0);
   }
   public void Update(Bounds bounds,WeatherType weather,Color tint,Camera camera,Vector3 velocity,Matrix4x4[] spaces,int spaceCount,bool afterChart=false){
    bool storm=weather==WeatherType.Blizzard||weather==WeatherType.Snowstorm;float stormScale=weather==WeatherType.Blizzard?profile.blizzardSpeed:weather==WeatherType.Snowstorm?profile.snowstormSpeed:1;float wind=(storm?1.25f:.30f)*stormScale;
    bool reseed=!started||Vector3.Distance(previous.center,bounds.center)>Mathf.Min(bounds.size.x,bounds.size.z)*.3f||bounds.size.sqrMagnitude>previous.size.sqrMagnitude*1.8f;
    snow.transform.position=bounds.center;var shape=snow.shape;shape.scale=bounds.size;
    material.SetFloat("_SnowAfterChart",afterChart?1:0);
    material.SetInt("_SnowDryCount",spaceCount);if(spaceCount>0)material.SetMatrixArray("_SnowDrySpaces",spaces);
    material.SetVector("_SnowPatch",new Vector4(bounds.center.x,bounds.center.z,bounds.extents.x,bounds.extents.z));material.SetFloat("_SnowEdge",camera.orthographic?profile.mapSnowPadding:.3f);
    material.SetVector("_SnowVertical",new Vector4(bounds.min.y,bounds.max.y,camera.orthographic?0:.15f,0));
    var eye=camera.transform.position;material.SetVector("_SnowCamera",new Vector4(eye.x,eye.y,eye.z,1));
    // Orthographic projection has no near-lens magnification. Compensate only the
    // shallow foreground volume; the terrain layer keeps its world-scale flakes.
    float lensScale=foreground?Mathf.Max(1,camera.orthographicSize/profile.mapForegroundReferenceSize):1;
    float motionScale=camera.orthographic?(foreground?lensScale*profile.mapForegroundSlip:profile.mapSnowSpeed):1;
    var drift=-velocity*profile.trainSnowSlip*motionScale;
    wind*=motionScale;
    // In motion retain crosswind, but never let a fixed world wind push snow along the train.
    var axis=velocity.sqrMagnitude>.01f?Vector3.ProjectOnPlane(Vector3.right,velocity.normalized).normalized:Vector3.right;
    var breeze=axis*wind;
    var v=snow.velocityOverLifetime;v.x=new ParticleSystem.MinMaxCurve(drift.x+Mathf.Min(breeze.x*.55f,breeze.x*1.3f),drift.x+Mathf.Max(breeze.x*.55f,breeze.x*1.3f));
    float speed=windSnow?.18f:weather==WeatherType.Hail?2.8f:weather==WeatherType.IceFog?profile.iceFogFallSpeed:storm?1.2f*stormScale:.65f;
    speed*=motionScale;
    v.y=new ParticleSystem.MinMaxCurve(-speed*1.2f,-speed*.85f);v.z=new ParticleSystem.MinMaxCurve(drift.z+Mathf.Min(breeze.z*.55f,breeze.z*1.3f)-.12f,drift.z+Mathf.Max(breeze.z*.55f,breeze.z*1.3f)+.18f);
    var main=snow.main;if(windSnow)tint.a*=profile.windSnowOpacity;main.startColor=tint;
    // Existing flakes receive the current sky light too; changing time/weather must not
    // leave night-coloured particles silhouetted against a newly bright sky until they die.
    // Profile colours are authored in sRGB, while the custom shader blends in the render colour space.
    // Passing sRGB directly to a linear target lifts the flakes, especially at dusk and night.
    material.SetVector("_SnowTint",QualitySettings.activeColorSpace==ColorSpace.Linear?(Vector4)tint.linear:(Vector4)tint);
    material.SetFloat("_SnowLocalLightResponse",profile.snowLocalLightResponse);
    material.SetFloat("_SnowWidth",windSnow?profile.windSnowWidth:1);
    material.SetFloat("_Hail",!windSnow&&weather==WeatherType.Hail?1:0);
    if(!windSnow){
     bool windowFlake=!camera.orthographic&&weather!=WeatherType.Hail;
     bool streak=(windowFlake||foreground)&&storm&&profile.windowSnowStreak>0;
     renderer.maxParticleSize=weather==WeatherType.Hail?.012f:windowFlake?profile.windowSnowMaxScreenSize:.035f;
     material.SetFloat("_SnowNearFade",windowFlake?profile.windowSnowNearFade:0);
     renderer.renderMode=streak?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
     renderer.velocityScale=streak?profile.windowSnowStreak*(foreground?.4f:1)/Mathf.Sqrt(stormScale):0;renderer.lengthScale=1;
    }
    float scale=camera.orthographic?profile.mapSnowFlakeScale:windSnow||weather==WeatherType.Hail?1:profile.windowSnowFlakeScale;
    if(foreground)scale*=profile.mapForegroundSize*lensScale;
    var size=(windSnow?profile.windSnowSize:weather==WeatherType.Hail?profile.hailSize:storm?profile.heavySnowSize:profile.lightSnowSize)*scale;main.startSize=new ParticleSystem.MinMaxCurve(size.x,size.y);
    // Preserve weather contrast even when the camera's volume reaches its fixed particle budget.
    float intensity=Mathf.Max(0,profile.snowfall[(int)weather]);
    float weatherShare=peakSnowfall>0?Mathf.Clamp01(intensity/peakSnowfall):0;
    rate=windSnow?budget/lifetime.y*profile.windSnowByWeather[Mathf.Clamp((int)weather,0,7)]:Mathf.Min(intensity*Mathf.Sqrt(bounds.size.x*bounds.size.z)/7,budget/lifetime.y*weatherShare);
    var emission=snow.emission;emission.rateOverTime=rate;
    if(reseed){snow.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);snow.Play(false);Seed(bounds);}
    else if(!snow.isPlaying)snow.Play(false);
    // Wind and train motion must not strand the fixed budget outside the small window volume.
    // Wrap only at the faded volume edges; existing flakes stay in world space between wraps.
    if(Time.realtimeSinceStartupAsDouble>=nextRecycle){
     nextRecycle=Time.realtimeSinceStartupAsDouble+.05;int count=snow.GetParticles(particles);
     float sizeRatio=foreground&&!reseed?scale/previousSizeScale:1;
     for(int i=0;i<count;i++){particles[i].startSize*=sizeRatio;var p=particles[i].position;
      if(!bounds.Contains(p)){p.x=bounds.min.x+Mathf.Repeat(p.x-bounds.min.x,bounds.size.x);
       p.y=bounds.min.y+Mathf.Repeat(p.y-bounds.min.y,bounds.size.y);
       p.z=bounds.min.z+Mathf.Repeat(p.z-bounds.min.z,bounds.size.z);particles[i].position=p;}}
     snow.SetParticles(particles,count);previousSizeScale=scale;
    }
    if(reseed)previousSizeScale=scale;started=true;previous=bounds;
   }
   public void Draw(CommandBuffer cmd,float opacity){if(!started||opacity<=0)return;material.SetFloat("_SnowChartFade",opacity);cmd.DrawRenderer(renderer,material,0,1);}
   float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
   void Seed(Bounds bounds){
    int count=Mathf.Min(budget,Mathf.RoundToInt(rate*lifetime.x));var main=snow.main;
    // Fill a newly viewed volume once with varied ages. Normal panning keeps existing particles in world space.
    for(int i=0;i<count;i++){particles[i]=new ParticleSystem.Particle();particles[i].position=new Vector3(Range(bounds.min.x,bounds.max.x),Range(bounds.min.y,bounds.max.y),Range(bounds.min.z,bounds.max.z));
     particles[i].startLifetime=Range(lifetime.x,lifetime.y);particles[i].remainingLifetime=particles[i].startLifetime*Range(.15f,.9f);
     particles[i].startSize=Range(main.startSize.constantMin,main.startSize.constantMax);particles[i].startColor=main.startColor.color;
     particles[i].rotation=Range(0,360);particles[i].randomSeed=(uint)random.Next(1,int.MaxValue);}
    snow.SetParticles(particles,count);
   }
   public void Simulate(float delta){if(started)snow.Simulate(delta,false,false,false);}
   public void Suspend(){if(started)snow.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);started=false;material.SetVector("_SnowCamera",Vector4.zero);}
   public void Dispose(){Release(material);if(snow)Release(snow.gameObject);}
   static void Release(UnityEngine.Object value){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
  }
 }
}
