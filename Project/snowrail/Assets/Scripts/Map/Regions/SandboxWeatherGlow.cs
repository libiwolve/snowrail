using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Interior;

namespace Snowrail.Map.Regions {
 // Rescales the authored Intro lamp, retaining WeatherBallDriver's colour/orbit ownership.
 public sealed class SandboxWeatherGlow:MonoBehaviour {
  Light glow;WeatherBallDriver driver;RegionAtlasView view;SandboxTabletopProfile profile;
  float sourceRange,sourceIntensity,scale;bool sourceEnabled;
  public static Vector4 PaperPosition{get;private set;}
  public static Color PaperColor{get;private set;}
  public void Initialize(float prefabScale){
   glow=GetComponentInChildren<Light>(true);driver=GetComponent<WeatherBallDriver>();view=FindObjectOfType<RegionAtlasView>();profile=Resources.Load<SandboxTabletopProfile>(SandboxTabletopProfile.ResourcePath);
   if(!glow||!driver||!profile){Debug.LogWarning("天气球照明或桌面配置缺失，请同步Intro天气球照明。");enabled=false;return;}
   scale=Mathf.Abs(transform.lossyScale.x)/Mathf.Max(.00001f,prefabScale);sourceRange=glow.range;sourceIntensity=glow.intensity;sourceEnabled=glow.enabled;
   glow.shadows=LightShadows.None;glow.cullingMask=1<<30;glow.enabled=false;
  }
  void OnEnable(){RenderPipelineManager.beginCameraRendering+=Begin;RenderPipelineManager.endCameraRendering+=End;}
  void LateUpdate(){
   if(!glow||!profile)return;
   glow.range=sourceRange*scale;glow.intensity=sourceIntensity*scale*scale*profile.weatherGlowStrength;
   PaperPosition=new Vector4(glow.transform.position.x,glow.transform.position.z,glow.range,sourceEnabled&&profile.enabledWeatherGlow?profile.weatherPaperGlow:0);
   PaperColor=driver.CurrentGlow.linear;
  }
  void Begin(ScriptableRenderContext context,Camera camera){if(glow)glow.enabled=sourceEnabled&&profile&&profile.enabledWeatherGlow&&view&&camera==view.mapCamera;}
  void End(ScriptableRenderContext context,Camera camera){if(glow)glow.enabled=false;}
  void OnDisable(){if(glow)glow.enabled=false;PaperPosition=Vector4.zero;RenderPipelineManager.beginCameraRendering-=Begin;RenderPipelineManager.endCameraRendering-=End;}
 }
}
