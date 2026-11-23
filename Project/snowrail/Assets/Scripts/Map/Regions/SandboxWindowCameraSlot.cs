using System;
using UnityEngine;
namespace Snowrail.Map.Regions {
 // Owns the display slot only. An external camera retains its transform, lens and driver.
 public sealed class SandboxWindowCameraSlot:IDisposable {
  readonly RegionAtlasView view;readonly Camera placeholder;readonly Rect viewport;readonly float depth;
  readonly Rect mainViewport;readonly float mapDepth;bool cabinPrimary;
  public bool CabinPrimary=>cabinPrimary;
  public Rect InsetPixels=>cabinPrimary?view.mapCamera.pixelRect:view.windowCamera.pixelRect;
  Camera external;Rect oldRect;float oldDepth;int oldDisplay,oldMask;bool oldEnabled;
  RenderTexture oldTarget;AudioListener listener;bool oldListenerEnabled,addedListener;
  public SandboxWindowCameraSlot(RegionAtlasView view){
   this.view=view;placeholder=view.windowCamera;
   if(!placeholder)throw new InvalidOperationException("沙盘缺少车窗占位相机。");
   viewport=placeholder.rect;depth=placeholder.depth;
   mainViewport=view.mapCamera.rect;mapDepth=view.mapCamera.depth;
  }
  public void Bind(Camera camera){
   if(camera==view.mapCamera)throw new ArgumentException("车窗槽需要独立相机，不能使用沙盘主相机。",nameof(camera));
   if(camera==placeholder)camera=null;
   if(external==camera&&view.windowCamera==(camera?camera:placeholder))return;
   RestoreExternal();external=camera;
   var placeholderAudio=placeholder?placeholder.GetComponent<AudioListener>():null;
   if(placeholder){placeholder.enabled=!camera;if(placeholderAudio)placeholderAudio.enabled=!camera;}
   if(camera){
    oldRect=camera.rect;oldDepth=camera.depth;oldDisplay=camera.targetDisplay;oldMask=camera.cullingMask;
    oldTarget=camera.targetTexture;oldEnabled=camera.enabled;listener=camera.GetComponent<AudioListener>();
    addedListener=!listener;if(!listener){var audio=new GameObject("沙盘窗口听点");audio.transform.SetParent(camera.transform,false);listener=audio.AddComponent<AudioListener>();}oldListenerEnabled=listener.enabled;listener.enabled=true;
    camera.targetTexture=null;camera.targetDisplay=placeholder.targetDisplay;camera.rect=viewport;
    camera.depth=Mathf.Max(depth,view.mapCamera.depth+1);camera.cullingMask&=~(1<<30);camera.enabled=true;
   }
   view.windowCamera=camera?camera:placeholder;view.drivePlaceholderWindow=!camera;
   ApplyLayout();
  }
  public void SetCabinPrimary(bool value){cabinPrimary=value;ApplyLayout();}
  void ApplyLayout(){
   if(!view.mapCamera||!view.windowCamera)return;
   view.mapCamera.rect=cabinPrimary?viewport:mainViewport;view.windowCamera.rect=cabinPrimary?mainViewport:viewport;
   view.mapCamera.depth=cabinPrimary?Mathf.Max(depth,mapDepth+1):mapDepth;
   view.windowCamera.depth=cabinPrimary?mapDepth:Mathf.Max(depth,mapDepth+1);
   view.mapCamera.enabled=true;view.windowCamera.enabled=true;view.SetMapInputActive(!cabinPrimary);
  }
  void RestoreExternal(){
   if(external){external.rect=oldRect;external.depth=oldDepth;external.targetDisplay=oldDisplay;external.cullingMask=oldMask;
    external.targetTexture=oldTarget;external.enabled=oldEnabled;
    if(listener){if(addedListener){listener.enabled=false;if(Application.isPlaying)UnityEngine.Object.Destroy(listener.gameObject);else UnityEngine.Object.DestroyImmediate(listener.gameObject);}else listener.enabled=oldListenerEnabled;}
   }external=null;listener=null;
  }
  public void Dispose(){RestoreExternal();if(view){view.windowCamera=placeholder;view.drivePlaceholderWindow=true;view.SetMapInputActive(true);if(view.mapCamera){view.mapCamera.rect=mainViewport;view.mapCamera.depth=mapDepth;}}
   if(placeholder){placeholder.enabled=true;var audio=placeholder.GetComponent<AudioListener>();if(audio)audio.enabled=true;}}
 }
}
