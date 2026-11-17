using System;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation {
 [CreateAssetMenu(menuName="Snowrail/沙盘表现/温泉活水")]
 public sealed class PcgThermalWaterProfile:ScriptableObject {
  public bool enabled=true;
  [Tooltip("只在已选地热泉口附近的现有水格上显示活水，不挖湖、不改变水文。")] [Min(1)] public float reach=18;
  [Min(1)] public float plumeSpacing=9;
  [Min(1)] public int maximumPlumes=18;
  public Material waterMaterial;
  public PcgSteamSettings steam;
  [Range(.02f,.8f)] public float opacity=.24f;
  public Vector2 drift=new Vector2(.16f,.05f);
  [Tooltip("按水格身份固定的汽团尺寸、升速和发射量变化；0保持一致。")] [Range(0,.6f)] public float plumeVariation;
  public void Validate(){if(!waterMaterial||!steam||!steam.steamMaterial||!float.IsFinite(reach)||reach<1||
   !float.IsFinite(plumeSpacing)||plumeSpacing<1||maximumPlumes<1||maximumPlumes>64||
   !float.IsFinite(opacity)||opacity<.02f||opacity>.8f||!float.IsFinite(drift.x)||!float.IsFinite(drift.y)||
   !float.IsFinite(plumeVariation)||plumeVariation<0||plumeVariation>.6f||
   steam.steamLife<=0||steam.steamRate<=0||steam.steamSize<=0||steam.steamRise<=0)
   throw new InvalidOperationException("温泉活水需要完整水面材质、蒸汽和范围配置。");}
 }
}
