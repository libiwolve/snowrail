using System;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation {
 [CreateAssetMenu(menuName="Snowrail/沙盘表现/地热泉岸")]
 public sealed class PcgThermalShoreProfile:ScriptableObject {
  public bool enabled=true;
  [Tooltip("与已发布地形版本绑定；换地图后必须重新选址。")] public string terrainRevision;
  public Vector2 regionCentre;
  [Min(1)] public float regionRadius=62;
  [Range(0,1)] public float minimumGeo=.65f;
  [Min(0)] public int maximumWaterDistance=2;
  [Min(1)] public int maximumVents=14;
  [Min(1)] public float minimumSpacing=6;
  [Range(.3f,3)] public float depositRadius=.7f;
  public Color mineral=new Color(.47f,.48f,.36f), crust=new Color(.64f,.64f,.51f), fissure=new Color(.21f,.26f,.22f);
  public Material groundMaterial;
  [Tooltip("可选活水与水面热汽，只作用在已有泉口旁的水格。")] public PcgThermalWaterProfile warmWater;
  [Tooltip("可选的干岸步道；空时保留自然泉岸。")] public PcgShoreApproachProfile approach;
  [Tooltip("可选矿华阶沿，只影响已有泉口的形态。")] public PcgSpringShelfProfile shelves;
  [Tooltip("使用材质、发射速率、尺寸、寿命与升速；泉口数量由本配置选址决定，不使用steamChance。")] public PcgSteamSettings steam;
  [Range(.02f,.8f)] public float opacity=.28f;
  [Tooltip("蒸汽沿世界XZ方向的缓慢漂移；仅影响粒子外观，不改变泉口位置。")] public Vector2 steamDrift;
  [Tooltip("汽团竖向比例；小于1形成低矮汽带。")] [Range(.1f,1)] public float steamVerticalScale=1;
  public void Validate(){ if(warmWater&&warmWater.enabled)warmWater.Validate();if(shelves){shelves.Validate();if(!approach)throw new InvalidOperationException("启用矿华阶沿需要泉岸步道。");}
   if(string.IsNullOrWhiteSpace(terrainRevision)||!groundMaterial||!steam||!steam.steamMaterial||
    !Finite(regionCentre.x)||!Finite(regionCentre.y)||!Finite(regionRadius)||regionRadius<1||
    !Finite(minimumGeo)||minimumGeo<0||minimumGeo>1||maximumWaterDistance<0||maximumVents<1||maximumVents>64||
    !Finite(minimumSpacing)||minimumSpacing<2*depositRadius||!Finite(depositRadius)||depositRadius<.3f||depositRadius>3||
    !Finite(opacity)||opacity<=0||opacity>.8f||!Finite(steam.steamRate)||steam.steamRate<=0||
    !Finite(steam.steamLife)||steam.steamLife<=0||!Finite(steam.steamRise)||steam.steamRise<=0||
    !Finite(steam.steamSize)||steam.steamSize<=0||!Finite(steam.steamRadius)||steam.steamRadius<0||
    !Finite(steam.steamLift)||steam.steamLift<0||!Finite(steamDrift.x)||!Finite(steamDrift.y)||
    !Finite(steamVerticalScale)||steamVerticalScale<.1f||steamVerticalScale>1)throw new InvalidOperationException("泉岸配置缺失或参数无效。");
  }
  static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
 }
}
