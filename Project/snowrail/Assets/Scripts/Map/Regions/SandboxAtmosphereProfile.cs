using System;
using UnityEngine;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 [Serializable] public sealed class SandboxWindowShape { public GameObject prefab;public Vector3[] triangles,lights; }
 [CreateAssetMenu(menuName="Snowrail/沙盘/天气视距与昼夜")]
 public sealed class SandboxAtmosphereProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Atmosphere";
  public Shader visibilityShader,particleShader,lampShader;
  public AtlasCottageWearProfile cottageWindows;
  public AtlasBuildingWearProfile buildingWindows;
  [HideInInspector] public SandboxWindowShape[] windowShapes=Array.Empty<SandboxWindowShape>();
  [Header("当前视距：列车为圆心，单位为细六边格中心距")]
  [Min(.5f)] public float visibilityCells=2;
  [Range(.1f,.95f)] public float clearCore=.58f;
  public Color dayHaze=new Color(.38f,.51f,.63f),nightHaze=new Color(.035f,.065f,.13f);
  [Tooltip("顺序与 Core WeatherType 一致；天气只影响眼前视距，不删除已知信息。")]
  public float[] weatherVisibility={1.2f,1f,.7f,.5f,.75f,.6f,1.1f,1.1f};
  public float[] snowfall={0,110,350,650,160,15,10,10};
  [Header("空气感：只调显示，不扩大揭示范围")]
  [Tooltip("清楚近景延伸到当前视距的比例。")][Range(.1f,.9f)] public float airNear=.55f;
  [Tooltip("车窗远雾终点，保持原来的最大遮蔽距离。")][Range(1f,3f)] public float airFar=2.2f;
  [Tooltip("已探索地图离开列车后保留的薄雾浓度。")][Range(0,.5f)] public float rememberedHaze=.18f;
  [Tooltip("空气中蓝色的饱和度，0 为灰色，1 为原天气色。")][Range(0,1)] public float airSaturation=.62f;
  [Header("低透明度飘云")]
  [Range(0,.2f)] public float cloudOpacity=.065f;
  public float cloudScale=8,cloudSpeed=.15f;
  [Header("夜灯：明确维护的路段 ID，未列入的线路不亮灯")]
  public string[] maintainedEdgeIds=Array.Empty<string>();
  [Min(3)] public float lampSpacing=12;
  [Tooltip("明确维护边中，距有人聚落站点的养护范围。荒野线路不自动设灯。")][Min(1)] public float maintainedApproachLength=24;
  [Range(0,16)] public int nearbyPointLights=8;
  public Color lampColor=new Color(1,.58f,.22f);
  [Header("镜头")]
  [Min(1)] public float closeSize=3.2f;
  [Range(.05f,.5f)] public float zoomPerNotch=.18f;
  public float Radius(float hexRadius,WeatherType weather)=>Mathf.Sqrt(3)*hexRadius*visibilityCells*Factor(weather);
  public float Factor(WeatherType weather)=>weatherVisibility[Mathf.Clamp((int)weather,0,weatherVisibility.Length-1)];
  public void Validate(){if(!visibilityShader||!particleShader||!lampShader||!cottageWindows||!buildingWindows||visibilityCells<=0||weatherVisibility==null||weatherVisibility.Length!=8||snowfall==null||snowfall.Length!=8)throw new InvalidOperationException("沙盘天气配置或着色器不完整。");}
 }
}
