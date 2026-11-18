using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace Snowrail.Map.Regions {
 // Presentation only: follows the existing head car; never controls the convoy or scene lifecycle.
 public sealed class SandboxTrainEffects:IDisposable {
  readonly SandboxTrainEffectsProfile profile;readonly Transform head;readonly GameObject root;
  readonly ParticleSystem smoke;readonly Light lamp;readonly Material smokeMaterial,bodyMaterial;readonly Mesh chimneyMesh;
  public Light Headlight=>lamp;
  public ParticleSystem Smoke=>smoke;
  public SandboxTrainEffects(Transform head,SandboxTrainEffectsProfile profile){
   this.head=head;this.profile=profile;profile.Validate();
   root=new GameObject("车头 · 烟囱与前照灯");root.transform.SetParent(head,false);
   bodyMaterial=new Material(profile.bodyShader);bodyMaterial.SetColor("_BaseColor",new Color(.09f,.105f,.12f));
   chimneyMesh=Chimney(profile.chimneyRadius,profile.chimneyHeight);
   var stack=new GameObject("六边烟囱");stack.transform.SetParent(root.transform,false);stack.transform.localPosition=profile.chimneyTop;
   stack.AddComponent<MeshFilter>().sharedMesh=chimneyMesh;stack.AddComponent<MeshRenderer>().sharedMaterial=bodyMaterial;
   lamp=new GameObject("车头前照灯 · 与前向揭示共用范围").AddComponent<Light>();lamp.transform.SetParent(root.transform,false);
   lamp.type=LightType.Spot;lamp.renderMode=LightRenderMode.ForcePixel;lamp.shadows=LightShadows.Soft;lamp.shadowNearPlane=.05f;lamp.color=profile.lampColor;
   lamp.spotAngle=profile.beamAngle;lamp.innerSpotAngle=profile.beamAngle*.65f;lamp.cullingMask=~(1<<30);
   var go=new GameObject("烟柱 · 世界空间");go.transform.SetParent(root.transform,false);go.transform.localPosition=profile.chimneyTop;
   smoke=go.AddComponent<ParticleSystem>();smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var main=smoke.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=profile.smokeBudget;
   main.startLifetime=new ParticleSystem.MinMaxCurve(profile.smokeLifetime.x,profile.smokeLifetime.y);main.startSpeed=0;
   main.startSize=new ParticleSystem.MinMaxCurve(profile.smokeSize.x,profile.smokeSize.y);main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
   var shape=smoke.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=profile.chimneyRadius*.5f;
   var velocity=smoke.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
   var size=smoke.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.55f,1,3));
   var color=smoke.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.65f,.5f),new GradientAlphaKey(0,1)});color.color=gradient;
   var noise=smoke.noise;noise.enabled=true;noise.strength=.08f;noise.frequency=.45f;noise.quality=ParticleSystemNoiseQuality.Low;
   var renderer=smoke.GetComponent<ParticleSystemRenderer>();smokeMaterial=new Material(profile.smokeShader);renderer.sharedMaterial=smokeMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.maxParticleSize=.06f;
   smoke.Play(false);
  }
  public void Tick(SandboxAtmosphereProfile atmosphere,float radius,float speed,float night,float previewDelta){
   lamp.transform.SetPositionAndRotation(profile.LampOrigin(head.position,head.forward),profile.BeamRotation(head.forward));
   lamp.range=atmosphere.ForwardReach(radius);lamp.intensity=profile.lampIntensity*Mathf.Lerp(.18f,1,night);
   var main=smoke.main;main.startColor=Color.white;
   var tint=profile.smokeColor;var rgb=Color.Lerp(tint,new Color(.055f,.075f,.11f,tint.a),night*.85f);
   smokeMaterial.SetColor("_Tint",QualitySettings.activeColorSpace==ColorSpace.Linear?rgb.linear:rgb);
   var drift=-head.forward*speed*profile.smokeSlip;var v=smoke.velocityOverLifetime;
   v.x=drift.x;v.y=profile.smokeRise;v.z=drift.z;
   var emission=smoke.emission;emission.rateOverTime=Mathf.Lerp(profile.smokeIdleRate,profile.smokeMovingRate,Mathf.Clamp01(Mathf.Abs(speed)/1.4f));
   if(!Application.isPlaying&&previewDelta>0)smoke.Simulate(previewDelta,false,false,false);
  }
  static Mesh Chimney(float radius,float height){
   // Hollow hexagonal stack and lip; no colliders or extra mover attached.
   var vertices=new Vector3[48];var triangles=new int[108];int v=0,t=0;
   for(int side=0;side<6;side++){
    float a=side*Mathf.PI/3,b=(side+1)*Mathf.PI/3;var x=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var y=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
    vertices[v]=x*radius-Vector3.up*height;vertices[v+1]=x*radius;vertices[v+2]=y*radius;vertices[v+3]=y*radius-Vector3.up*height;
    vertices[v+4]=x*radius;vertices[v+5]=x*radius*.62f;vertices[v+6]=y*radius*.62f;vertices[v+7]=y*radius;
    foreach(int k in new[]{0,1,2,0,2,3,4,5,6,4,6,7})triangles[t++]=v+k;v+=8;
   }
   Array.Resize(ref triangles,t);var mesh=new Mesh{name="车头空心六边烟囱"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
  }
  public void Dispose(){Release(root);Release(smokeMaterial);Release(bodyMaterial);Release(chimneyMesh);}
  static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
 }
}
