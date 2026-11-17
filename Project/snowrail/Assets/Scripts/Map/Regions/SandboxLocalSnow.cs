using System;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 // Two local world-space volumes share one budget. Each camera renders only its own volume.
 public sealed class SandboxLocalSnow:IDisposable {
  readonly Camera mapCamera;Camera windowCamera;readonly RegionAtlasWorld world;
  readonly SandboxAtmosphereProfile profile;readonly Volume map,window;
  Vector3 train;WeatherType weather;float night;bool ready;
  public SandboxLocalSnow(Transform parent,SandboxAtmosphereProfile profile,Camera mapCamera,Camera windowCamera,RegionAtlasWorld world){
   this.profile=profile;this.mapCamera=mapCamera;this.windowCamera=windowCamera;this.world=world;
   int mapBudget=Mathf.RoundToInt(profile.snowParticleBudget*profile.mapSnowBudgetShare);
   map=new Volume(parent,profile,mapBudget,"沙盘视野降雪（固定粒子预算）");
   window=new Volume(parent,profile,profile.snowParticleBudget-mapBudget,"列车附近降雪（固定粒子预算）");
   RenderPipelineManager.beginCameraRendering+=Begin;
  }
  public void SetWeather(Vector3 center,Vector3 forward,WeatherType weather,float night,float previewDelta=0){
   train=center;this.weather=weather;this.night=night;ready=true;
   if(!Application.isPlaying&&previewDelta>0){map.Simulate(previewDelta);window.Simulate(previewDelta);}
  }
  public void SetWindowCamera(Camera camera){if(windowCamera==camera)return;window.Suspend();windowCamera=camera;}
  void Begin(ScriptableRenderContext context,Camera camera){
   if(!ready)return;
   if(camera==mapCamera){
    if((camera.cullingMask&~(1<<30))==0){map.Suspend();return;}
    map.Update(MapBounds(),weather,night,camera);
   }else if(camera==windowCamera){
    window.Update(new Bounds(train+Vector3.up*3,new Vector3(profile.snowSpan,profile.snowVolumeHeight,profile.snowSpan)),weather,night,camera);
   }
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
  public void Dispose(){RenderPipelineManager.beginCameraRendering-=Begin;map.Dispose();window.Dispose();}
  sealed class Volume:IDisposable {
   readonly ParticleSystem snow;readonly ParticleSystemRenderer renderer;readonly Material material;
   readonly SandboxAtmosphereProfile profile;readonly int budget;readonly System.Random random=new System.Random(7241);
   Bounds previous;bool started;float rate;
   public Volume(Transform parent,SandboxAtmosphereProfile profile,int budget,string name){
    this.profile=profile;this.budget=budget;var go=new GameObject(name);go.transform.SetParent(parent,false);
    snow=go.AddComponent<ParticleSystem>();snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    var main=snow.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
    main.maxParticles=budget;main.startLifetime=new ParticleSystem.MinMaxCurve(3.5f,4.8f);main.startSpeed=0;main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
    var shape=snow.shape;shape.shapeType=ParticleSystemShapeType.Box;
    var v=snow.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;
    var noise=snow.noise;noise.enabled=true;noise.separateAxes=true;noise.strengthX=.17f;noise.strengthY=.03f;noise.strengthZ=.13f;noise.frequency=.65f;noise.quality=ParticleSystemNoiseQuality.Low;
    var color=snow.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
    gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.14f),new GradientAlphaKey(.65f,.76f),new GradientAlphaKey(0,1)});color.color=gradient;
    renderer=snow.GetComponent<ParticleSystemRenderer>();material=new Material(profile.particleShader);renderer.sharedMaterial=material;
    if(profile.snowTexture)material.SetTexture("_MainTex",profile.snowTexture);material.SetFloat("_HasTexture",profile.snowTexture?1:0);
    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.maxParticleSize=.06f;
   }
   public void Update(Bounds bounds,WeatherType weather,float night,Camera camera){
    bool storm=weather==WeatherType.Blizzard||weather==WeatherType.Snowstorm;float wind=storm?1.25f:.30f;
    bool reseed=!started||Vector3.Distance(previous.center,bounds.center)>Mathf.Min(bounds.size.x,bounds.size.z)*.3f||bounds.size.sqrMagnitude>previous.size.sqrMagnitude*1.8f;
    snow.transform.position=bounds.center;var shape=snow.shape;shape.scale=bounds.size;
    material.SetVector("_SnowPatch",new Vector4(bounds.center.x,bounds.center.z,bounds.extents.x,bounds.extents.z));material.SetFloat("_SnowEdge",profile.mapSnowPadding);
    var eye=camera.transform.position;material.SetVector("_SnowCamera",new Vector4(eye.x,eye.y,eye.z,1));
    var v=snow.velocityOverLifetime;v.x=new ParticleSystem.MinMaxCurve(wind*.55f,wind*1.3f);
    float speed=weather==WeatherType.Hail?2.8f:storm?1.6f:1;
    v.y=new ParticleSystem.MinMaxCurve(-speed*1.2f,-speed*.85f);v.z=new ParticleSystem.MinMaxCurve(-.12f,.18f);
    var main=snow.main;main.startColor=Color.Lerp(new Color(.91f,.96f,1),new Color(.36f,.47f,.6f),night);
    var size=storm?profile.heavySnowSize:profile.lightSnowSize;main.startSize=new ParticleSystem.MinMaxCurve(size.x,size.y);
    rate=Mathf.Min(profile.snowfall[(int)weather]*Mathf.Sqrt(bounds.size.x*bounds.size.z)/7,budget/4.8f);
    var emission=snow.emission;emission.rateOverTime=rate;
    if(reseed){snow.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);snow.Play(false);Seed(bounds);}
    else if(!snow.isPlaying)snow.Play(false);
    started=true;previous=bounds;
   }
   float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
   void Seed(Bounds bounds){
    int count=Mathf.Min(budget,Mathf.RoundToInt(rate*3.5f));var main=snow.main;
    // Fill a newly viewed volume once with varied ages. Normal panning keeps existing particles in world space.
    var particles=new ParticleSystem.Particle[count];
    for(int i=0;i<count;i++){particles[i].position=new Vector3(Range(bounds.min.x,bounds.max.x),Range(bounds.min.y,bounds.max.y),Range(bounds.min.z,bounds.max.z));
     particles[i].startLifetime=Range(3.5f,4.8f);particles[i].remainingLifetime=particles[i].startLifetime*Range(.15f,.9f);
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
