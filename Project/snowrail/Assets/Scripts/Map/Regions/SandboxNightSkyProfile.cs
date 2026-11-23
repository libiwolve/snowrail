using UnityEngine;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/月光星空与极光")]
 public sealed class SandboxNightSkyProfile:ScriptableObject {
  [Header("晴夜天空")]
  [Range(0,1)] public float starBrightness=.45f;
  [Range(.005f,.15f)] public float starDensity=.035f;
  [Range(.2f,2)] public float moonRadiusDegrees=.7f;
  [Range(0,1)] public float moonBrightness=.65f;
  [Range(0,.2f)] public float moonHalo=.025f;
  public Color moonColor=new Color(.65f,.76f,.91f);
  [Tooltip("午夜月亮的方位与最高仰角。按游戏时钟升落；不是天文历法/月相模拟。")]
  [Range(-180,180)] public float moonAzimuth=25;
  [Range(10,70)] public float moonElevation=32;
  [Header("同一方向光的月夜照明")]
  [Range(0,.4f)] public float clearMoonlight=.055f,moonlitMoonlight=.14f;
  [Header("极光：仅极光天气的夜间")]
  public GameObject auroraPrefab;
  [Tooltip("相对列车所在高度；默认高于30单位的实体云。")][Min(40)] public float auroraAltitude=110;
  [Min(1)] public float auroraFollowSeconds=30;
  public Color auroraLow=new Color(.26f,.84f,.56f),auroraHigh=new Color(.56f,.34f,.72f);
  [Range(0,1)] public float auroraBrightness=.68f;
  [Tooltip("光幕运动相位速度；真实秒驱动，不随游戏时间滑块跳变。0 为静止。")][Range(0,.8f)] public float auroraSpeed=.28f;
  [Tooltip("预制体局部形变：宽波深度、细褶深度、下缘起伏。保留同一网格，不移动整片天空。") ]
  public Vector3 auroraMotion=new Vector3(6,2.8f,4);
  [Header("沙盘上方的立体光幕")]
  [Tooltip("拉远时逐渐显现真实光幕；两项为开始/完全显现的正交尺寸。纸图仍由原切换控制。")]
  public Vector2 mapAuroraReveal=new Vector2(12,22);
  [Tooltip("模型沙盘中光幕的透明度倍率，避免遮住列车和地标；车内亮度不变。")]
  [Range(0,1)] public float mapAuroraOpacity=.42f;
  [Header("纸图上的极光辉映")]
  [Tooltip("远景地图使用柔和色带传达极光天气，不携带任何未知地形信息。")]
  [Range(0,.8f)] public float paperAuroraStrength=.48f;
  [Min(20)] public float paperAuroraScale=110;
  public float Night(float hour){
   float elevation=Mathf.Cos(Mathf.Repeat(hour,24)*Mathf.PI/12);
   return Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.35f,elevation));
  }
  public float ClearSky(WeatherType weather)=>weather==WeatherType.Clear||weather==WeatherType.Aurora||weather==WeatherType.MoonlitNight?1:0;
  public Vector3 MoonDirection(float hour){
   float angle=Mathf.Repeat(hour,24)*Mathf.PI/12;
   var direction=new Vector3(Mathf.Sin(angle),Mathf.Cos(angle)*Mathf.Sin(moonElevation*Mathf.Deg2Rad),Mathf.Cos(angle)*Mathf.Cos(moonElevation*Mathf.Deg2Rad));
   return Quaternion.Euler(0,moonAzimuth,0)*direction;
  }
  public float Moonlight(float hour,WeatherType weather)=>Night(hour)*ClearSky(weather)*(weather==WeatherType.MoonlitNight?moonlitMoonlight:clearMoonlight);
  public void Apply(Material material,float hour,float clarity){
   float night=Night(hour);var moon=MoonDirection(hour);
   material.SetVector("_NightSky",new Vector4(night*clarity,starBrightness,starDensity,moonBrightness));
   material.SetVector("_Moon",new Vector4(moon.x,moon.y,moon.z,moonRadiusDegrees*Mathf.Deg2Rad));
   material.SetColor("_MoonColor",Linear(moonColor));material.SetFloat("_MoonHalo",moonHalo);
  }
  static Color Linear(Color c)=>QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;
 }
}
