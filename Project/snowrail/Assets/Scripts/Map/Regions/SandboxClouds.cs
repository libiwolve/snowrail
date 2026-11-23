using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 // A bounded pool on a drifting world grid: both cameras see the same prefab instances.
 internal sealed class SandboxClouds:IDisposable {
  internal SandboxAurora Aurora{get;set;}
  readonly SandboxCloudProfile profile;readonly Transform root;readonly Transform[] clouds;readonly Renderer[][] renderers;
  // Layout changes apply when the pool is recreated; asset edits cannot resize live arrays.
  readonly int gridRadius;
  readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
  readonly Plane[] planes=new Plane[6];
  readonly Renderer[] ordered;readonly float[] depths;
  readonly Dictionary<Mesh,SandboxCloudFootprint> footprints=new Dictionary<Mesh,SandboxCloudFootprint>();
  readonly RenderTexture shadowMap;
  Vector4 shadowRect;double shadowTime=double.NegativeInfinity;Vector3 shadowCenter;
  float coverage,altitude,paperShadow;bool initialized;
  public SandboxClouds(Transform parent,SandboxCloudProfile profile){
   this.profile=profile;profile.Validate();gridRadius=profile.gridRadius;root=new GameObject("立体方块云（共用世界空间）").transform;root.SetParent(parent,false);
   int width=gridRadius*2+1;clouds=new Transform[width*width];renderers=new Renderer[clouds.Length][];
   for(int i=0;i<clouds.Length;i++){
    var go=UnityEngine.Object.Instantiate(profile.prefabs[i%profile.prefabs.Length],root);go.name="云团 "+i;clouds[i]=go.transform;
    renderers[i]=go.GetComponentsInChildren<Renderer>();
    foreach(var r in renderers[i]){var mesh=r.GetComponent<MeshFilter>().sharedMesh;if(!footprints.ContainsKey(mesh))footprints.Add(mesh,new SandboxCloudFootprint(mesh));}
   }
   int count=0;foreach(var group in renderers)count+=group.Length;
   ordered=new Renderer[count];depths=new float[count];
   shadowMap=new RenderTexture(256,256,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name="同源云团柔影",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};shadowMap.Create();
  }
  public void Tick(Vector3 center,WeatherType weather,Color haze,float night,float delta){
   TickAt(center,weather,haze,delta,Time.realtimeSinceStartupAsDouble);
  }
  internal void TickAt(Vector3 center,WeatherType weather,Color haze,float delta,double time){
   float target=profile.coverage[Mathf.Clamp((int)weather,0,7)];
   float shadowTarget=weather==WeatherType.Clear?1:weather==WeatherType.LightSnow?.85f:.65f;
   paperShadow=initialized?Mathf.Lerp(paperShadow,shadowTarget,1-Mathf.Exp(-Mathf.Max(0,delta)*1.5f)):shadowTarget;
   coverage=initialized?Mathf.Lerp(coverage,target,1-Mathf.Exp(-Mathf.Max(0,delta)*1.5f)):target;
   altitude=initialized?Mathf.Lerp(altitude,center.y,1-Mathf.Exp(-Mathf.Max(0,delta)/Mathf.Max(.1f,profile.altitudeFollowSeconds))):center.y;
   initialized=true;
   // A stable grid prevents the cloud field being dragged along with the train.
   // Keep continuous double precision time: wrapping the clock teleports the whole field.
   double driftX=profile.wind.x*time,driftZ=profile.wind.y*time;
   int cx=(int)Math.Floor((center.x-driftX)/profile.spacing),cz=(int)Math.Floor((center.z-driftZ)/profile.spacing);
   int width=gridRadius*2+1;
   // Keep most of the sky's luminance but only part of its blue saturation.
   // PropertyBlock uses a vector so the explicit linear conversion happens exactly once.
   var tint=haze.linear;float luminance=tint.r*.2126f+tint.g*.7152f+tint.b*.0722f;
   tint=Color.Lerp(new Color(luminance,luminance,luminance,1),tint,.35f)*1.6f;
   if(QualitySettings.activeColorSpace!=ColorSpace.Linear)tint=tint.gamma;
   for(int z=cz-gridRadius;z<=cz+gridRadius;z++)for(int x=cx-gridRadius;x<=cx+gridRadius;x++){
    int index=Mod(z,width)*width+Mod(x,width);float seed=Mathf.Repeat((x+2*z)*.381966f+Hash(x,z)*.22f,1);
    var position=new Vector3((float)((x+.5+(Hash(x+37,z)-.5)*.4)*profile.spacing+driftX),altitude+profile.height+Hash(x,z+71)*2,(float)((z+.5+(Hash(x,z+19)-.5)*.4)*profile.spacing+driftZ));
    clouds[index].position=position;clouds[index].rotation=Quaternion.Euler(0,(Mathf.FloorToInt(seed*4))*90,0);
    clouds[index].localScale=Vector3.one*Mathf.Lerp(.8f,1.35f,Hash(x+11,z+23));
    float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(seed-.10f,seed+.10f,coverage));
    // Fade by pool origin as well as camera distance; recycled slots are invisible even
    // when the player pans a camera away from the train towards the pool boundary.
    float range=Vector2.Distance(new Vector2(position.x,position.z),new Vector2(center.x,center.z));
    amount*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.spacing*Mathf.Max(.25f,gridRadius-1.5f),profile.spacing*Mathf.Max(.5f,gridRadius-1),range));
    block.SetVector("_CloudTint",new Vector4(tint.r,tint.g,tint.b,1));block.SetFloat("_Density",amount);block.SetFloat("_MapOpacity",profile.mapOpacity);
    block.SetFloat("_CloudFar",profile.spacing*gridRadius);
    var sky=QualitySettings.activeColorSpace==ColorSpace.Linear?haze.linear:haze;
    block.SetVector("_CloudSky",new Vector4(sky.r,sky.g,sky.b,1));block.SetFloat("_CloudFadeStart",profile.distanceFadeStart);
    foreach(var r in renderers[index]){r.enabled=false;r.SetPropertyBlock(block);}
   }
   if(profile.groundShadowOpacity>0&&(Math.Abs(time-shadowTime)>=.1||(center-shadowCenter).sqrMagnitude>=.25f))UpdateShadowMap(center,time);
  }
  void UpdateShadowMap(Vector3 center,double time){
   shadowTime=time;shadowCenter=center;float extent=profile.spacing*gridRadius;
   shadowRect=new Vector4(center.x-extent,center.z-extent,extent*2,altitude+profile.height);
   var cmd=CommandBufferPool.Get("同源云轮廓缓存");
   cmd.SetRenderTarget(shadowMap);cmd.SetViewport(new Rect(0,0,shadowMap.width,shadowMap.height));cmd.ClearRenderTarget(false,true,Color.white);
   foreach(var group in renderers)foreach(var r in group){
    r.GetPropertyBlock(block);if(block.GetFloat("_Density")<.001f)continue;
    var footprint=footprints[r.GetComponent<MeshFilter>().sharedMesh];block.SetTexture("_CloudFootprint",footprint.Texture);block.SetVector("_CloudShadowRect",shadowRect);
    cmd.DrawMesh(footprint.Quad,r.localToWorldMatrix,r.sharedMaterial,0,2,block);
   }
   Graphics.ExecuteCommandBuffer(cmd);CommandBufferPool.Release(cmd);
  }
  public void DrawShadow(CommandBuffer command,Material material,Mesh triangle){
   if(profile.groundShadowOpacity<=0||double.IsNegativeInfinity(shadowTime))return;
   material.SetTexture("_CloudShadowMap",shadowMap);material.SetVector("_CloudShadowRect",shadowRect);material.SetFloat("_CloudShadowOpacity",profile.groundShadowOpacity);
   command.DrawMesh(triangle,Matrix4x4.identity,material,0,material.FindPass("CloudShadow"));
  }
  static int Mod(int value,int divisor)=>(value%divisor+divisor)%divisor;
  public void DrawPaper(CommandBuffer command,float height,float blend,Vector4 sheet){
   if(blend<=0||profile.paperOpacity<=0)return;
   var tint=QualitySettings.activeColorSpace==ColorSpace.Linear?profile.paperTint.linear:profile.paperTint;
   foreach(var group in renderers)foreach(var r in group){
    r.GetPropertyBlock(block);if(block.GetFloat("_Density")<.001f)continue;
    block.SetVector("_PaperCloudTint",new Vector4(tint.r,tint.g,tint.b,profile.paperOpacity*blend*paperShadow));
    block.SetFloat("_PaperCloudHeight",height+.01f);block.SetVector("_PaperCloudRect",sheet);
    var footprint=footprints[r.GetComponent<MeshFilter>().sharedMesh];block.SetTexture("_CloudFootprint",footprint.Texture);
    command.DrawMesh(footprint.Quad,r.localToWorldMatrix,r.sharedMaterial,0,1,block);
   }
  }
  public void Draw(Camera camera,CommandBuffer command,float opacity=1){
   if(camera.orthographic)opacity*=profile.MapCloudVisibility(camera.orthographicSize);
   if(opacity<=0)return;
   GeometryUtility.CalculateFrustumPlanes(camera,planes);
   int count=0;
   foreach(var group in renderers)foreach(var r in group){
    var bounds=r.bounds;bool visible=true;
    // Keep the side/near planes; clouds have a separate distance from ground detail.
    for(int i=0;i<5;i++){var n=planes[i].normal;float radius=Mathf.Abs(n.x)*bounds.extents.x+Mathf.Abs(n.y)*bounds.extents.y+Mathf.Abs(n.z)*bounds.extents.z;if(planes[i].GetDistanceToPoint(bounds.center)+radius<0){visible=false;break;}}
    if(!visible)continue;
    r.GetPropertyBlock(block);if(block.GetFloat("_Density")<.001f)continue;
    float depth=Vector3.Dot(bounds.center-camera.transform.position,camera.transform.forward);
    int index=count++;while(index>0&&depths[index-1]<depth){depths[index]=depths[index-1];ordered[index]=ordered[index-1];index--;}
    depths[index]=depth;ordered[index]=r;
   }
   for(int i=0;i<count;i++){
    var r=ordered[i];r.GetPropertyBlock(block);block.SetFloat("_ViewOpacity",opacity);
    command.DrawMesh(r.GetComponent<MeshFilter>().sharedMesh,r.localToWorldMatrix,r.sharedMaterial,0,0,block);
   }
  }
  static float Hash(int x,int z){unchecked{uint h=(uint)x*374761393u+(uint)z*668265263u+13579u;h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&65535)/65535f;}}
  public void Dispose(){shadowMap.Release();if(Application.isPlaying)UnityEngine.Object.Destroy(shadowMap);else UnityEngine.Object.DestroyImmediate(shadowMap);foreach(var footprint in footprints.Values)footprint.Dispose();footprints.Clear();if(!root)return;if(Application.isPlaying)UnityEngine.Object.Destroy(root.gameObject);else UnityEngine.Object.DestroyImmediate(root.gameObject);}
 }
}
