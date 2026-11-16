using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Snowrail.Map.Regions {
 internal sealed class SandboxWeatherView:IDisposable {
  readonly SandboxAtmosphere owner;readonly Camera camera;readonly Material material;readonly Mesh triangle;
  readonly UniversalAdditionalCameraData cameraData;readonly CameraOverrideOption priorDepth;
  public SandboxWeatherView(SandboxAtmosphere owner,Camera camera){
   this.owner=owner;this.camera=camera;material=new Material(owner.profile.visibilityShader);
   triangle=new Mesh{name="天气可见度全屏三角"};triangle.vertices=new[]{new Vector3(-1,-1),new Vector3(3,-1),new Vector3(-1,3)};triangle.triangles=new[]{0,1,2};triangle.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
   cameraData=camera.GetUniversalAdditionalCameraData();priorDepth=cameraData.requiresDepthOption;cameraData.requiresDepthTexture=true;
   CameraCaptureBridge.AddCaptureAction(camera,Draw);
  }
  void Draw(RenderTargetIdentifier target,CommandBuffer cmd){
   if(!owner||!owner.Journey||owner.Journey.world.Plan==null)return;
   var p=owner.Journey.world.Plan;var center=owner.Center;// CapturePass draws into the camera-sized intermediate buffer, before URP places the inset on screen.
   float scale=UniversalRenderPipeline.asset?UniversalRenderPipeline.asset.renderScale:1;
   var rect=new Rect(0,0,Mathf.Max(1,(int)(camera.scaledPixelWidth*scale)),Mathf.Max(1,(int)(camera.scaledPixelHeight*scale)));
   material.SetVector("_Train",new Vector4(center.x,center.y,center.z,owner.VisibilityRadius));
   material.SetColor("_Haze",QualitySettings.activeColorSpace==ColorSpace.Linear?owner.Haze.linear:owner.Haze);material.SetFloat("_Core",owner.profile.clearCore);
   material.SetVector("_WorldRect",new Vector4(-p.hexRadius,-p.hexRadius,p.Width*p.regionColumns,p.Depth*p.regionRows));
   material.SetVector("_Cloud",new Vector4(owner.profile.cloudOpacity,owner.profile.cloudScale,owner.profile.cloudSpeed,0));
   material.SetFloat("_ShowTable",(camera.cullingMask&(1<<30))!=0?1:0);
   material.SetMatrix("_InverseViewProjection",(GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix).inverse);
   material.SetFloat("_Floor",owner.MapFloor);
   cmd.SetRenderTarget(target,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);cmd.SetViewport(rect);cmd.DrawMesh(triangle,Matrix4x4.identity,material);
  }
  public void Dispose(){if(!ReferenceEquals(camera,null))CameraCaptureBridge.RemoveCaptureAction(camera,Draw);if(cameraData)cameraData.requiresDepthOption=priorDepth;Release(material);Release(triangle);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
