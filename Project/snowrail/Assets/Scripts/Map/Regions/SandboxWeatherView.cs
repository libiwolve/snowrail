using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Snowrail.Map.Regions {
 // One renderer for Play and editor previews. Only the overhead camera consumes exploration memory.
 public sealed class SandboxWeatherView:IDisposable {
  readonly Camera camera;readonly Material material;readonly Mesh triangle;readonly bool window;
  readonly RegionAtlasWorld world;readonly SandboxAtmosphereProfile profile;
  readonly UniversalAdditionalCameraData cameraData;readonly CameraOverrideOption priorDepth;
  Texture2D known;byte[] pixels;bool[] visited;int consumed;
  public SandboxWeatherView(Camera camera,SandboxAtmosphereProfile profile,RegionAtlasWorld world,bool window){
   this.camera=camera;this.profile=profile;this.world=world;this.window=window;material=new Material(profile.visibilityShader);
   triangle=new Mesh{name="天气可见度全屏三角"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
   cameraData=camera.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;cameraData.requiresDepthTexture=true;
   var p=world.Plan;material.SetVector("_WorldRect",new Vector4(-p.hexRadius,-p.hexRadius,p.Width*p.regionColumns,p.Depth*p.regionRows));
   material.SetVector("_HexGrid",new Vector4(p.hexRadius,p.cellColumns*p.regionColumns,p.cellRows*p.regionRows,0));
   material.SetFloat("_Window",window?1:0);material.SetFloat("_Core",profile.clearCore);
   material.SetVector("_Cloud",new Vector4(profile.cloudOpacity,profile.cloudScale,profile.cloudSpeed,0));
   if(!window){int width=p.cellColumns*p.regionColumns,height=p.cellRows*p.regionRows;
    pixels=new byte[width*height];known=new Texture2D(width,height,TextureFormat.R8,false,true){name="已揭示沙盘格",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
    known.LoadRawTextureData(pixels);known.Apply(false,false);material.SetTexture("_KnownCells",known);visited=new bool[p.regions.Length];}
   CameraCaptureBridge.AddCaptureAction(camera,Draw);
  }
  void SyncMemory(){
   var p=world.Plan;var m=world.Memory;bool changed=false;
   // Legacy saves knew whole regions. New journeys append only actually revealed cells.
   if(!m.localizedKnowledge)foreach(var r in p.regions){if(visited[r.index]||!m.visited[r.index])continue;
    for(int z=0;z<p.cellRows;z++)for(int x=0;x<p.cellColumns;x++)pixels[(r.z*p.cellRows+z)*known.width+r.x*p.cellColumns+x]=255;
    visited[r.index]=true;changed=true;}
   while(consumed<m.knownCells.Count){var key=m.knownCells[consumed++].Split(':');
    if(key.Length!=3||!int.TryParse(key[0],out int ri)||!int.TryParse(key[1],out int x)||!int.TryParse(key[2],out int z)||
     ri<0||ri>=p.regions.Length||x<0||x>=p.cellColumns||z<0||z>=p.cellRows)continue;
    var r=p.regions[ri];pixels[(r.z*p.cellRows+z)*known.width+r.x*p.cellColumns+x]=255;changed=true;}
   if(changed){known.LoadRawTextureData(pixels);known.Apply(false,false);}
  }
  public void SetWeather(Vector3 center,float radius,Color haze,float floor,float snowRate,float night,float time,float mapSnowScale=1){
   material.SetVector("_Train",new Vector4(center.x,center.y,center.z,radius));material.SetFloat("_Floor",floor);
   material.SetColor("_Haze",QualitySettings.activeColorSpace==ColorSpace.Linear?haze.linear:haze);
   float strength=Mathf.Clamp01(snowRate/650f);material.SetVector("_Flurry",new Vector4(strength,night,time,window?1:mapSnowScale*.36f));
  }
  void Draw(RenderTargetIdentifier target,CommandBuffer cmd){
   if(!world||world.Memory==null)return;if(!window)SyncMemory();
   float scale=UniversalRenderPipeline.asset?UniversalRenderPipeline.asset.renderScale:1;
   var rect=new Rect(0,0,Mathf.Max(1,(int)(camera.scaledPixelWidth*scale)),Mathf.Max(1,(int)(camera.scaledPixelHeight*scale)));
   material.SetFloat("_ShowTable",(camera.cullingMask&(1<<30))!=0?1:0);
   material.SetVector("_Eye",camera.transform.position);material.SetVector("_Viewport",new Vector4(rect.width,rect.height,0,0));
   material.SetMatrix("_InverseViewProjection",(GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix).inverse);
   cmd.SetRenderTarget(target,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);cmd.SetViewport(rect);
   cmd.DrawMesh(triangle,Matrix4x4.identity,material,0,0);
   // Near flakes are composited onto the completed view, including empty sky pixels.
   if(material.GetVector("_Flurry").x>0&&material.GetVector("_Flurry").w>0)cmd.DrawMesh(triangle,Matrix4x4.identity,material,0,1);
  }
  public void Dispose(){if(!ReferenceEquals(camera,null))CameraCaptureBridge.RemoveCaptureAction(camera,Draw);if(cameraData)cameraData.requiresDepthOption=priorDepth;if(known)Release(known);Release(material);Release(triangle);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
