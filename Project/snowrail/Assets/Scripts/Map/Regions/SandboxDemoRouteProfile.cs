using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/两站演示路线")]
 public sealed class SandboxDemoRouteProfile : ScriptableObject {
  public const string AssetPath="Assets/Art/RegionAtlasV02/DemoRoute.asset";
  [Header("独立演示世界，不修改日常世界")]
  [Tooltip("共享源世界 JSON；本机只生成显示网格，不重新决定地理身份。")]
  public TextAsset sourcePlan;
  public string sourcePlanSha256;
  public string sourceRecipeRevision;
  public string sourceWorldId="atlas-v6-7E40A9F17DCE";
  public SandboxOpeningProfile opening;
  [Tooltip("可选的煤场接轨布局；只在生成独立演示世界时应用，不改加载中的世界。")]
  public SandboxCoalAccessProfile coalAccess;
  public string damagedEdgeId="edge-3-after-mine",impactId="impact-military-6067";
  [Min(14)] public float craterClearance=18;
  [Min(1)] public float plumeDistance=28;
  [Range(.05f,.4f)] public float maximumGrade=.3f;
  [Min(1)] public float curveCut=8,maximumEarthwork=3;
  [Tooltip("按连续轨面水平曲率检查，不仅检查顶点折角。")][Min(3)] public float minimumTurnRadius=5.5f;
  [Range(20,1200)] public int smoothingPasses=600;
  [Range(8,20)] public float junctionCut=12;
  [Header("已有湖岸：重新核对水、鱼、污染与占地")]
  public Vector3 waterPosition=new Vector3(247.68326f,5.95494f,297);
  public Vector3 bankPosition=new Vector3(246.81723f,6.62644f,295.5f);
  [Header("开局地区：既有铁路上的两站")]
  [Tooltip("使用 journeyEdges 指定的既有线路，不另建绕核坑线。")]
  public bool useExistingRoute;
  [Tooltip("工业区中心相对站台轨点的偏移；零值保留源聚落中心。")]
  public Vector3 industrialCenterOffset;
  [Header("演示行程：保留原线路，首站附近起步")]
  public string departureSiteId="site-n6485",destinationSiteId="site-n6800";
  public string approachEdgeId="edge-11";
  public string[] journeyEdges={"demo-nuclear-south","edge-3"};
  [Tooltip("湖岸留在第二站探险；无需在中途经过冰孔。")]
  public bool fishingAtDestination=true;
  [Min(1)] public float destinationLakeReach=45;
  [Tooltip("演示途中只突出核坑，其余已知地物保留为背景，不自动排队多张地点牌。")]
  public bool focusDemoDiscoveries=true;
  [Min(.1f)] public float cruiseSpeed=5,departureAcceleration=2,arrivalBraking=3;
  [Header("演示取景：同源天气与探索，仅调整这段线路的观察尺度")]
  [Tooltip("基准细格视距，仍乘当前天气系数；不预先揭示地点。")][Min(.5f)] public float visibilityCells=16;
  [Tooltip("开场模型镜头尺寸，玩家仍可自由缩放与拖动。")][Min(3)] public float initialMapSize=22;
  [Header("首站站口：沿用村庄身份，不新增探险地点")]
  public GameObject departurePlatform;
  public Vector3 departurePlatformPosition;
  public float departurePlatformYaw;
  [Header("演示唯一选路：两条真实短线随后汇合")]
  public bool singleDemoChoice=true;
  public string choiceEdgeId="demo-nuclear-south";
  public bool choiceReverse=true;
  [Min(5)] public float choiceStartArc=145,choiceEndArc=185;
  [Range(3,10)] public float choiceWidth=5;
  [Header("演示天气地带：按真实车头在本线路上的位置")]
  public bool routeWeather=true;
  [Min(1)] public float weatherCorridor=24;
  [Min(0)] public float weatherBoundaryMargin=2;
  public SandboxDemoWeatherBand[] weatherBands={
   new SandboxDemoWeatherBand{label="整段小雪",from=0,weather=WeatherType.LightSnow}};
 }
 [System.Serializable] public sealed class SandboxDemoWeatherBand {
  public string label;
  [Range(0,1)] public float from;
  public WeatherType weather;
 }
}
