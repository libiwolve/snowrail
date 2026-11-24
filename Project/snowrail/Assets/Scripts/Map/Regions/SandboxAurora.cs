using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace Snowrail.Map.Regions {
 // One bounded high-altitude prefab shared by the map and window. Camera draws
 // are explicit so terrain/sky far clipping and paper transition stay independent.
 internal sealed class SandboxAurora:IDisposable {
  readonly SandboxNightSkyProfile profile;readonly GameObject root;readonly MeshFilter[] ribbons;
  readonly MaterialPropertyBlock block=new MaterialPropertyBlock();bool initialized;float opacity,nightVisibility,time;
  public SandboxAurora(Transform parent,SandboxNightSkyProfile profile){
   this.profile=profile;
   if(!profile.auroraPrefab)throw new InvalidOperationException("NightSky 缺少高空极光预制体。");
   root=UnityEngine.Object.Instantiate(profile.auroraPrefab,parent);root.name="高空极光 · 共用世界光幕";
   ribbons=root.GetComponentsInChildren<MeshFilter>();
   foreach(var r in root.GetComponentsInChildren<Renderer>())r.enabled=false;
  }
  public void Tick(Vector3 center,float hour,float visibility,float delta){
   var target=center+Vector3.up*profile.auroraAltitude;
   root.transform.position=initialized?Vector3.Lerp(root.transform.position,target,1-Mathf.Exp(-Mathf.Max(0,delta)/Mathf.Max(1,profile.auroraFollowSeconds))):target;
   initialized=true;nightVisibility=profile.Night(hour)*visibility;opacity=nightVisibility*profile.auroraBrightness;
   block.SetColor("_AuroraLow",ColorSpace(profile.auroraLow));block.SetColor("_AuroraHigh",ColorSpace(profile.auroraHigh));
   time+=Mathf.Max(0,delta)*profile.auroraSpeed;block.SetFloat("_AuroraTime",time);
   block.SetVector("_AuroraMotion",profile.auroraMotion);
  }
  public void ApplyPaper(Material material){
   material.SetVector("_PaperAurora",new Vector4(nightVisibility*profile.paperAuroraStrength,profile.paperAuroraScale,time,0));
   material.SetColor("_PaperAuroraLow",ColorSpace(profile.auroraLow));
   material.SetColor("_PaperAuroraHigh",ColorSpace(profile.auroraHigh));
  }
  public void Draw(Camera camera,CommandBuffer command,float viewOpacity=1){
   if(camera.orthographic)viewOpacity*=profile.mapAuroraOpacity*Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.mapAuroraReveal.x,profile.mapAuroraReveal.y,camera.orthographicSize));
   if(opacity*viewOpacity<=.001f)return;
   block.SetFloat("_AuroraOpacity",opacity*viewOpacity);
   foreach(var ribbon in ribbons)command.DrawMesh(ribbon.sharedMesh,ribbon.transform.localToWorldMatrix,ribbon.GetComponent<Renderer>().sharedMaterial,0,0,block);
  }
  static Color ColorSpace(Color c)=>QualitySettings.activeColorSpace==UnityEngine.ColorSpace.Linear?c.linear:c;
  public void Dispose(){if(Application.isPlaying)UnityEngine.Object.Destroy(root);else UnityEngine.Object.DestroyImmediate(root);}
 }
}
