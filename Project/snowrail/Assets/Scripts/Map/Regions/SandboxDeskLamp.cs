using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Regions {
 // A presentation light for the table camera only; never changes the shared outdoor sun or cabin view.
 public sealed class SandboxDeskLamp:MonoBehaviour {
  SandboxTabletopProfile profile;Light spill;RegionAtlasView view;float width;
  public static Vector4 PaperPosition{get;private set;}
  public static Color PaperColor{get;private set;}
  public void Initialize(Transform table,SandboxTabletopProfile source){
   profile=source;view=FindObjectOfType<RegionAtlasView>();
   var top=table.Find("台面")?.GetComponent<Renderer>();if(!top){enabled=false;return;}
   width=top.bounds.size.x;
   var go=new GameObject("煤油灯 · 沙盘暖光");go.transform.SetParent(transform,false);
   spill=go.AddComponent<Light>();spill.type=LightType.Point;spill.shadows=LightShadows.None;spill.cullingMask=~0;spill.enabled=false;
   // Desk is a scaled miniature. Scale the photometric intensity along with squared distance.
   go.transform.position=new Vector3(transform.position.x,top.bounds.max.y+width*.12f,transform.position.z);
  }
  void OnEnable(){RenderPipelineManager.beginCameraRendering+=Begin;RenderPipelineManager.endCameraRendering+=End;}
  void LateUpdate(){
   if(!spill||!profile)return;
   float flutter=.97f+.02f*Mathf.Sin(Time.unscaledTime*2.3f)+.01f*Mathf.Sin(Time.unscaledTime*5.7f);
   spill.range=width*profile.lampSpillReach;spill.color=profile.lampSpillColor;
   spill.intensity=width*width*profile.lampSpillStrength*.12f*flutter;
   PaperPosition=new Vector4(spill.transform.position.x,spill.transform.position.z,spill.range,profile.enabledLampSpill?profile.lampSpillStrength*flutter:0);
   PaperColor=profile.lampSpillColor.linear;
  }
  void Begin(ScriptableRenderContext context,Camera camera){if(spill)spill.enabled=profile&&profile.enabledLampSpill&&view&&camera==view.mapCamera;}
  void End(ScriptableRenderContext context,Camera camera){if(spill)spill.enabled=false;}
  void OnDisable(){if(spill)spill.enabled=false;PaperPosition=Vector4.zero;RenderPipelineManager.beginCameraRendering-=Begin;RenderPipelineManager.endCameraRendering-=End;}
 }
}
