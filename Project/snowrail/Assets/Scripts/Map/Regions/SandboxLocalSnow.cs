using System;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 // One small patch of world-space precipitation for both views; only its source follows the train.
 public sealed class SandboxLocalSnow:IDisposable {
  readonly ParticleSystem snow;readonly Material material;readonly SandboxAtmosphereProfile profile;
  bool started;
  public SandboxLocalSnow(Transform parent,SandboxAtmosphereProfile profile){
   this.profile=profile;var go=new GameObject("列车附近降雪（固定粒子预算）");go.transform.SetParent(parent,false);
   snow=go.AddComponent<ParticleSystem>();snow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=snow.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
   main.maxParticles=1600;main.startLifetime=new ParticleSystem.MinMaxCurve(2.1f,3.1f);
   main.startSize=new ParticleSystem.MinMaxCurve(.018f,.055f);main.startSpeed=0;
   var shape=snow.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(7,.75f,7);
   var v=snow.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;
   var noise=snow.noise;noise.enabled=true;noise.separateAxes=true;noise.strengthX=.17f;noise.strengthY=.03f;noise.strengthZ=.13f;
   noise.frequency=.65f;noise.quality=ParticleSystemNoiseQuality.Low;
   var color=snow.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
   gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
    new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.14f),new GradientAlphaKey(.65f,.76f),new GradientAlphaKey(0,1)});
   color.color=gradient;var renderer=snow.GetComponent<ParticleSystemRenderer>();
   material=new Material(profile.particleShader);renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
   renderer.receiveShadows=false;renderer.maxParticleSize=.06f;
  }
  public void SetWeather(Vector3 head,Vector3 forward,WeatherType weather,float night,float previewDelta=0){
   bool storm=weather==WeatherType.Blizzard||weather==WeatherType.Snowstorm;
   float wind=storm?1.25f:.30f;
   snow.transform.position=head+forward*1.5f+Vector3.up*2.65f-Vector3.right*wind;
   var v=snow.velocityOverLifetime;v.x=new ParticleSystem.MinMaxCurve(wind*.55f,wind*1.3f);
   float speed=weather==WeatherType.Hail?2.8f:storm?1.85f:1.35f;
   v.y=new ParticleSystem.MinMaxCurve(-speed*1.2f,-speed*.85f);v.z=new ParticleSystem.MinMaxCurve(-.12f,.18f);
   var main=snow.main;main.startColor=Color.Lerp(new Color(.91f,.96f,1),new Color(.36f,.47f,.6f),night);
   var emission=snow.emission;emission.rateOverTime=profile.snowfall[(int)weather];
   if(Application.isPlaying){if(!started)snow.Play(false);}
   else if(!started||previewDelta>0)snow.Simulate(started?previewDelta:2.4f,false,!started,false);
   started=true;
  }
  public void Dispose(){if(Application.isPlaying){UnityEngine.Object.Destroy(material);if(snow)UnityEngine.Object.Destroy(snow.gameObject);}
   else{UnityEngine.Object.DestroyImmediate(material);if(snow)UnityEngine.Object.DestroyImmediate(snow.gameObject);}}
 }
}
