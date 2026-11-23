using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Snowrail.Map.Regions {
 // One renderer for Play and editor previews. Only the overhead camera consumes exploration memory.
 public sealed class SandboxWeatherView:IDisposable {
  readonly Camera camera;readonly Material material;readonly Mesh triangle;readonly bool window;
  readonly SandboxAtmosphereProfile profile;readonly RegionAtlasWorld world;readonly WindowFogPass windowPass;
  readonly SandboxChartProfile chart;
  readonly List<(int index,double start)> fading=new List<(int,double)>();double nextUpload;bool firstSync=true;
  readonly UniversalAdditionalCameraData cameraData;readonly CameraOverrideOption priorDepth;
  Texture2D known;byte[] pixels;bool[] visited;int consumed;
  readonly float priorFar;readonly SandboxWindowHorizon horizon;
  readonly CameraClearFlags priorClearFlags;readonly Color priorBackground;
  readonly SandboxClouds clouds;
  readonly int fogPass,skyPass,airPass;
  internal SandboxWeatherView(Camera camera,SandboxAtmosphereProfile profile,RegionAtlasWorld world,bool window,SandboxClouds clouds){
   this.clouds=clouds;
   this.profile=profile;this.camera=camera;this.world=world;this.window=window;material=new Material(profile.visibilityShader);
   if(!window)chart=Resources.Load<SandboxChartProfile>(SandboxChartProfile.ResourcePath);
   fogPass=material.FindPass("DiscoveryFog");skyPass=material.FindPass("Sky");airPass=material.FindPass("SnowAir");
   triangle=new Mesh{name="天气可见度全屏三角"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
   cameraData=camera.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;cameraData.requiresDepthTexture=true;
   var p=world.Plan;material.SetVector("_WorldRect",new Vector4(-p.hexRadius,-p.hexRadius,p.Width*p.regionColumns,p.Depth*p.regionRows));
   material.SetVector("_HexGrid",new Vector4(p.hexRadius,p.cellColumns*p.regionColumns,p.cellRows*p.regionRows,0));
   material.SetVector("_Air",new Vector4(profile.airNear,profile.airFar,profile.rememberedHaze,profile.airSaturation));
   material.SetFloat("_Window",window?1:0);material.SetFloat("_Core",profile.clearCore);
   material.SetVector("_Cloud",new Vector4(profile.cloudOpacity,profile.cloudScale,profile.cloudSpeed,0));
   if(!window){int width=p.cellColumns*p.regionColumns,height=p.cellRows*p.regionRows;
    pixels=new byte[width*height];known=new Texture2D(width,height,TextureFormat.R8,false,true){name="已揭示沙盘格",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
    known.LoadRawTextureData(pixels);known.Apply(false,false);material.SetTexture("_KnownCells",known);visited=new bool[p.regions.Length];}
   if(window){priorFar=camera.farClipPlane;priorClearFlags=camera.clearFlags;priorBackground=camera.backgroundColor;horizon=new SandboxWindowHorizon(p);material.SetTexture("_Ridge",horizon.Texture);windowPass=new WindowFogPass(this);RenderPipelineManager.beginCameraRendering+=EnqueueWindow;}
   else {CameraCaptureBridge.AddCaptureAction(camera,Draw);}
  }
  void SyncMemory(){
   var p=world.Plan;var m=world.Memory;bool changed=false;double now=Time.realtimeSinceStartupAsDouble;
   // Legacy saves knew whole regions. New journeys append only actually revealed cells.
   if(!m.localizedKnowledge)foreach(var r in p.regions){if(visited[r.index]||!m.visited[r.index])continue;
    for(int z=0;z<p.cellRows;z++)for(int x=0;x<p.cellColumns;x++)pixels[(r.z*p.cellRows+z)*known.width+r.x*p.cellColumns+x]=255;
    visited[r.index]=true;changed=true;}
   while(consumed<m.knownCells.Count){var key=m.knownCells[consumed++].Split(':');
    if(key.Length!=3||!int.TryParse(key[0],out int ri)||!int.TryParse(key[1],out int x)||!int.TryParse(key[2],out int z)||
     ri<0||ri>=p.regions.Length||x<0||x>=p.cellColumns||z<0||z>=p.cellRows)continue;
    var r=p.regions[ri];int i=(r.z*p.cellRows+z)*known.width+r.x*p.cellColumns+x;
    if(firstSync){pixels[i]=255;changed=true;}else fading.Add((i,now));}
   firstSync=false;
   if(fading.Count>0&&now>=nextUpload){nextUpload=now+1.0/30;
    for(int j=fading.Count-1;j>=0;j--){var item=fading[j];byte ink=(byte)Mathf.RoundToInt(255*Mathf.Clamp01((float)(now-item.start)/.38f));
     if(pixels[item.index]!=ink){pixels[item.index]=ink;changed=true;}if(ink==255)fading.RemoveAt(j);}}
   if(changed){known.LoadRawTextureData(pixels);known.Apply(false,false);}
  }
  public void SetWeather(Vector3 center,float radius,Color haze,float floor,Snowrail.Core.WeatherType weather=Snowrail.Core.WeatherType.LightSnow,Light sun=null,Vector4? appearance=null,float sunlight=0){
   var look=appearance??profile.WeatherAppearance(weather);
   if(window){camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=haze;camera.farClipPlane=Mathf.Max(32,radius*profile.windowDetailRadii);horizon.Update(camera.transform.position,camera.farClipPlane);}
   material.SetVector("_Train",new Vector4(center.x,center.y,center.z,radius));material.SetFloat("_Floor",floor);
   material.SetFloat("_MistTime",(float)(Time.realtimeSinceStartupAsDouble%8192));
   material.SetFloat("_ShadowFactor",look.y);
   material.SetVector("_SnowAir",new Vector4(center.y-2,center.y+profile.snowVolumeHeight,look.x,profile.windowSnowClearDistance));
   material.SetVector("_CloudSun",sun?-sun.transform.forward:new Vector3(.35f,.7f,.2f));
   material.SetColor("_Haze",QualitySettings.activeColorSpace==ColorSpace.Linear?haze.linear:haze);
   var direction=sun?-sun.transform.forward:Vector3.up;
   material.SetVector("_SkySun",new Vector4(direction.x,direction.y,direction.z,sunlight));
   var sunColor=sun?sun.color:Color.white;material.SetColor("_SkySunColor",QualitySettings.activeColorSpace==ColorSpace.Linear?sunColor.linear:sunColor);
   material.SetVector("_SkyShape",new Vector4(profile.sunDiscDegrees*Mathf.Deg2Rad,profile.sunHalo,profile.horizonLight,Mathf.Lerp(.06f,1,Mathf.Clamp01(look.y))));
   material.SetVector("_WindowDistance",new Vector4(camera.farClipPlane*.3f,camera.farClipPlane*.95f,profile.windowDistanceBlend*Mathf.SmoothStep(0,1,Mathf.Clamp01(sunlight/.3f)),0));
   material.SetFloat("_TerrainRelief",profile.windowTerrainRelief?1:0);
  }
  public void SetNightSky(float hour,float clarity){
   if(profile.nightSky)profile.nightSky.Apply(material,hour,clarity);
  }
  void Draw(RenderTargetIdentifier target,CommandBuffer cmd){
   if(!world||world.Memory==null)return;
   if(!window&&profile.showDiscoveryCover)SyncMemory();
   float scale=UniversalRenderPipeline.asset?UniversalRenderPipeline.asset.renderScale:1;
   var rect=new Rect(0,0,Mathf.Max(1,(int)(camera.scaledPixelWidth*scale)),Mathf.Max(1,(int)(camera.scaledPixelHeight*scale)));
   material.SetFloat("_WeatherFog",profile.showAtmosphericFog?1:0);
   material.SetFloat("_ShowTable",(camera.cullingMask&(1<<30))!=0?1:0);
   material.SetVector("_Eye",camera.transform.position);
   material.SetMatrix("_InverseViewProjection",(GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix).inverse);
   cmd.SetRenderTarget(target,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);cmd.SetViewport(rect);
   if((camera.cullingMask&~(1<<30))!=0){clouds?.DrawShadow(cmd,material,triangle);cmd.DrawMesh(triangle,Matrix4x4.identity,material,0,airPass);}
   if(profile.showDiscoveryCover)cmd.DrawMesh(triangle,Matrix4x4.identity,material,0,fogPass);
   // Cartography composites map clouds once, after knowledge concealment. Drawing here
   // as well doubles their opacity and leaves a second cloud behind the paper transition.
   if((camera.cullingMask&~(1<<30))!=0&&(!chart||!chart.enabledChart))clouds?.Draw(camera,cmd);
  }
  // Draw the window haze after opaque depth is ready, before world snow is depth-tested against the scenery.
  void EnqueueWindow(ScriptableRenderContext context,Camera renderingCamera){
   if(renderingCamera==camera)cameraData.scriptableRenderer.EnqueuePass(windowPass);
  }
  sealed class WindowFogPass:ScriptableRenderPass {
   static readonly int reliefDistance=Shader.PropertyToID("_SandboxReliefDistance");
   static readonly int useReliefDistance=Shader.PropertyToID("_SandboxUseReliefDistance");
   readonly SandboxWeatherView owner;
   public WindowFogPass(SandboxWeatherView owner){this.owner=owner;renderPassEvent=RenderPassEvent.BeforeRenderingTransparents-1;ConfigureInput(ScriptableRenderPassInput.Depth);}
   public override void Execute(ScriptableRenderContext context,ref RenderingData data){
    ref var cd=ref data.cameraData;if(cd.camera!=owner.camera)return;
    var mat=owner.material;mat.SetFloat("_ShowTable",0);mat.SetVector("_Eye",cd.camera.transform.position);
    mat.SetMatrix("_InverseViewProjection",(cd.GetGPUProjectionMatrix()*cd.GetViewMatrix()).inverse);
    var cmd=CommandBufferPool.Get("车窗天空与云影");
    cmd.DrawMesh(owner.triangle,Matrix4x4.identity,mat,0,owner.skyPass);
    if(owner.profile.windowTerrainRelief)owner.horizon.DrawRelief(cmd,mat);
    owner.clouds?.DrawShadow(cmd,mat,owner.triangle);
    // Far relief lives outside the detail camera's clip distance. Keep its distance
    // separate from scene depth so it occludes clouds without changing snow or haze.
    bool cloudOcclusion=owner.profile.windowTerrainRelief&&owner.clouds!=null;
    if(cloudOcclusion){
     var descriptor=cd.cameraTargetDescriptor;descriptor.colorFormat=RenderTextureFormat.RFloat;
     descriptor.depthBufferBits=0;descriptor.msaaSamples=1;descriptor.useMipMap=false;descriptor.autoGenerateMips=false;
     cmd.GetTemporaryRT(reliefDistance,descriptor,FilterMode.Point);
     cmd.SetRenderTarget(reliefDistance);cmd.ClearRenderTarget(false,true,Color.white);
     cmd.SetViewport(new Rect(0,0,descriptor.width,descriptor.height));
     owner.horizon.DrawRelief(cmd,mat,"CloudReliefDistance");
     CoreUtils.SetRenderTarget(cmd,cd.renderer.cameraColorTargetHandle,cd.renderer.cameraDepthTargetHandle);
     cmd.SetGlobalTexture(reliefDistance,new RenderTargetIdentifier(reliefDistance));
    }
    cmd.SetGlobalFloat(useReliefDistance,cloudOcclusion?1:0);
    owner.clouds?.Aurora?.Draw(cd.camera,cmd);
    owner.clouds?.Draw(cd.camera,cmd);
    cmd.SetGlobalFloat(useReliefDistance,0);
    if(cloudOcclusion)cmd.ReleaseTemporaryRT(reliefDistance);
    cmd.DrawMesh(owner.triangle,Matrix4x4.identity,mat,0,owner.airPass);
    if(owner.profile.showAtmosphericFog)cmd.DrawMesh(owner.triangle,Matrix4x4.identity,mat,0,owner.fogPass);
    context.ExecuteCommandBuffer(cmd);CommandBufferPool.Release(cmd);
   }
  }
  public void Dispose(){if(window){RenderPipelineManager.beginCameraRendering-=EnqueueWindow;if(camera){camera.farClipPlane=priorFar;camera.clearFlags=priorClearFlags;camera.backgroundColor=priorBackground;}horizon.Dispose();}else if(!ReferenceEquals(camera,null)){CameraCaptureBridge.RemoveCaptureAction(camera,Draw);}if(cameraData)cameraData.requiresDepthOption=priorDepth;if(known)Release(known);Release(material);Release(triangle);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
