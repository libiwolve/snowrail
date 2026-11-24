using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Snowrail.Map.Regions {
 // Paper is composited from the disclosed-data atlas, not from a filtered image of the hidden world.
 public sealed class SandboxChartView:IDisposable {
  readonly Camera camera;readonly SandboxChartProfile profile;readonly Material material;readonly Mesh triangle;
  readonly UniversalAdditionalCameraData cameraData;readonly CameraOverrideOption priorDepth;
  readonly int originalMask;readonly bool priorOcclusion;
  readonly Mesh paperSigns;int signsRevision=-1;
  SandboxLandmarkDisplay landmarks;readonly RegionAtlasWorld world;
  static readonly int outlineMask=Shader.PropertyToID("_ShelterOutline");
  public SandboxChartData Data{get;}
  public float Blend{get;private set;}
  bool targetPaper;double lastScaleTime=-1;
  // Ink starts developing only after models have completely faded from this camera.
  public bool PaperOnly=>Blend>=.5f;
  internal bool CanBrowseModels=>profile.enabledChart&&!targetPaper&&Blend==0;
  public float PlaneHeight=>planeHeight;
  internal SandboxClouds Clouds{get;set;}
  int weather=1;float planeHeight,journeyPlane;bool hasPlane;Color? weatherAir;
  public void SetWeather(Snowrail.Core.WeatherType value){weather=(int)value;}
  public void SetWeather(Snowrail.Core.WeatherType value,Color haze,float saturation,float night=0,float backingHeight=-100000){
   weather=(int)value;var tint=QualitySettings.activeColorSpace==ColorSpace.Linear?haze.linear:haze;
   float luminance=tint.r*.2126f+tint.g*.7152f+tint.b*.0722f;
   var air=Color.Lerp(new Color(luminance,luminance,luminance),tint,saturation);
   // Overhead rays meet illuminated snow, not the dark horizon alone. Retain its scattered light.
   var snowLight=Color.Lerp(profile.unknownBackground.linear,new Color(.025f,.045f,.08f),night);
   weatherAir=Color.Lerp(snowLight,air,Mathf.Lerp(.30f,.45f,night));
   material.SetColor("_UnknownBackground",weatherAir.Value); // Same frame as lighting, including editor captures.
   material.SetFloat("_MapBackingHeight",backingHeight);
  }
  public SandboxChartView(Camera camera,RegionAtlasWorld world,SandboxChartProfile profile){
   if(!profile||!profile.shader)throw new InvalidOperationException("缺少 Sandbox/Chart 纸图源配置或着色器");
   this.camera=camera;this.profile=profile;this.world=world;originalMask=camera.cullingMask;priorOcclusion=camera.useOcclusionCulling;
   cameraData=camera.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;cameraData.requiresDepthTexture=true;
   material=new Material(profile.shader);Data=new SandboxChartData(world,profile.railTextureWidth);
   material.SetTexture("_ChartCells",Data.Cells);material.SetTexture("_ChartRail",Data.Rails);
   material.SetVector("_ChartRect",Data.Rect);material.SetVector("_ChartGrid",new Vector4(world.Plan.hexRadius,Data.Width,Data.Height,0));
   material.SetColor("_Paper",profile.paper.linear);material.SetColor("_Ink",profile.ink.linear);material.SetFloat("_Fiber",profile.fiber);
   material.SetTexture("_Legend",profile.legend);
   material.SetVector("_LandscapeInks",new Vector4(profile.woodlandInk,profile.reliefInk,Mathf.Clamp(profile.woodlandSpacing,.9f,2.4f),0));
   material.SetTexture("_PaperStock",profile.paperStock);material.SetFloat("_PaperAge",profile.paperStock?profile.paperAge:0);
   triangle=new Mesh{name="行程图全屏三角"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};
   triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
   paperSigns=new Mesh{name="已知军址与断线图记"};
   CameraCaptureBridge.AddCaptureAction(camera,Draw);
  }
  public void Update(Vector3 train,float radius,float tableHeight,bool showTable){
   if(!profile.enabledChart){landmarks?.Dispose();landmarks=null;Blend=0;camera.cullingMask=originalMask;return;}
   UpdateScale(camera.orthographicSize,Time.realtimeSinceStartupAsDouble);
   Data.Tick(targetPaper||PaperOnly);if(landmarks==null)landmarks=new SandboxLandmarkDisplay(world);landmarks.Update(Data);
   material.SetColor("_Paper",profile.paper.linear);
   material.SetVector("_DeskLamp",SandboxDeskLamp.PaperPosition);material.SetColor("_DeskLampColor",SandboxDeskLamp.PaperColor);
   material.SetVector("_WeatherGlow",SandboxWeatherGlow.PaperPosition);material.SetColor("_WeatherGlowColor",SandboxWeatherGlow.PaperColor);
   material.SetColor("_UnknownBackground",weatherAir??profile.unknownBackground.linear);
   // The table is the only authored geometry drawn by the distant map camera; the window keeps its own mask.
   camera.cullingMask=PaperOnly?(showTable?1<<30:0):(showTable?originalMask|1<<30:originalMask&~(1<<30));
   camera.useOcclusionCulling=!PaperOnly&&priorOcclusion;
   material.SetVector("_Train",new Vector4(train.x,train.y,train.z,radius));material.SetFloat("_ChartBlend",Blend);
   // Keep local ink steady when the train climbs a hex terrace; descend to the desk only at table scale.
   if(!hasPlane){journeyPlane=train.y-.4f;hasPlane=true;}
   planeHeight=Mathf.Lerp(journeyPlane,tableHeight,Mathf.SmoothStep(0,1,Mathf.InverseLerp(40,120,camera.orthographicSize)));
   material.SetFloat("_PlaneY",planeHeight);material.SetFloat("_Far",PaperOnly?1:0);
   material.SetFloat("_TableVisible",showTable?1:0);
  }
  void UpdateScale(float size,double now){
   // A stopped wheel must settle on a complete picture, even between the two thresholds.
   if(lastScaleTime<0){targetPaper=size>=(profile.blendStart+profile.paperOnly)*.5f;Blend=targetPaper?1:0;}
   if(size>=profile.paperOnly-.001f)targetPaper=true;else if(size<=profile.blendStart+.001f)targetPaper=false;
   if(lastScaleTime>=0)Blend=Mathf.MoveTowards(Blend,targetPaper?1:0,(float)(now-lastScaleTime)/Mathf.Max(.01f,profile.switchSeconds));
   lastScaleTime=now;
  }
  void Draw(RenderTargetIdentifier target,CommandBuffer cmd){
   if(!profile.enabledChart)return;
   float scale=UniversalRenderPipeline.asset?UniversalRenderPipeline.asset.renderScale:1;
   var rect=new Rect(0,0,Mathf.Max(1,(int)(camera.scaledPixelWidth*scale)),Mathf.Max(1,(int)(camera.scaledPixelHeight*scale)));
   material.SetVector("_LegendViewport",new Vector4(rect.width,rect.height,weather,profile.legend?1:0));
   // Keep the legend inside the projected sheet when the entire table becomes visible.
   var sheet=Data.Rect;float right=0,top=rect.height;
   for(int i=0;i<4;i++){
    var corner=camera.WorldToViewportPoint(new Vector3((i&1)==0?sheet.x-40:sheet.z+40,planeHeight,(i&2)==0?sheet.y-40:sheet.w+40));
    right=Mathf.Max(right,corner.x*rect.width);top=Mathf.Min(top,(1-corner.y)*rect.height);
   }
   float legendScale=Mathf.Min(1,Mathf.Min(rect.width/740,rect.height/480));
   material.SetVector("_LegendOrigin",new Vector4(Mathf.Max(16,Mathf.Min(rect.width,right)-300*legendScale-16),Mathf.Max(16,top+16),0,0));
   var vp=GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix;
   material.SetMatrix("_InverseViewProjection",vp.inverse);material.SetMatrix("_OutlineViewProjection",vp);
   bool outlined=!PaperOnly&&landmarks!=null&&landmarks.DrawOutlines(camera,Data,material,cmd,outlineMask,(int)rect.width,(int)rect.height,profile.shelterBaseFade);
   material.SetFloat("_HasShelterOutline",outlined?1:0);
   bool storm=weather==2||weather==3;
   float air=storm?profile.snowAirOpacity:weather==1?profile.snowAirOpacity*.25f:0;
   material.SetVector("_NearWeather",new Vector4(profile.nearBoundaryWidth*(storm?1.15f:1),air,profile.ZoomSnow(camera.orthographicSize,weather),0));
   cmd.SetRenderTarget(target,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);cmd.SetViewport(rect);
   if(Clouds?.Aurora!=null)Clouds.Aurora.ApplyPaper(material);else material.SetVector("_PaperAurora",Vector4.zero);
   cmd.DrawMesh(triangle,Matrix4x4.identity,material,0,0);
   if(!PaperOnly)Clouds?.Aurora?.Draw(camera,cmd,1-Mathf.SmoothStep(0,1,Blend*2));
   if(!PaperOnly)Clouds?.Draw(camera,cmd,1-Mathf.SmoothStep(0,1,Blend*2));
   Clouds?.DrawPaper(cmd,planeHeight,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,1,Blend)),Data.Rect);
   // Snow is real world-space particles, composited after concealment so it crosses the boundary.
   if(!PaperOnly)SandboxLocalSnow.DrawMap(camera,cmd,1-Mathf.SmoothStep(0,1,Blend*2));
   if(Blend>.5f){
    if(signsRevision!=Data.MarkerRevision){Data.WritePaperSigns(paperSigns);signsRevision=Data.MarkerRevision;}
    if(paperSigns.vertexCount>0){
     material.SetFloat("_SignPixels",Mathf.Clamp(profile.signRadiusPixels,6,12));
     cmd.DrawMesh(paperSigns,Matrix4x4.identity,material,0,2);
    }
   }
   if(outlined)cmd.ReleaseTemporaryRT(outlineMask);
  }
  public void Dispose(){
   CameraCaptureBridge.RemoveCaptureAction(camera,Draw);if(camera){camera.cullingMask=originalMask;camera.useOcclusionCulling=priorOcclusion;}
   if(cameraData)cameraData.requiresDepthOption=priorDepth;landmarks?.Dispose();Data.Dispose();Release(material);Release(triangle);Release(paperSigns);
  }
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
