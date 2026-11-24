using System;
using UnityEngine;

namespace Snowrail.Map.Regions {
 [Serializable] public sealed class SandboxOpeningAnchor {
  public string id,siteId,role;
  public Vector3 position;
  public float yaw,radius;
 }
 [Serializable] public sealed class SandboxOpeningLayout {
  public int revision=1;
  public string settlementId,settlementName,industrialSiteId,residentialSiteId;
  public SandboxOpeningAnchor[] anchors=Array.Empty<SandboxOpeningAnchor>();
  public SandboxOpeningPath[] paths=Array.Empty<SandboxOpeningPath>();
  public SandboxLakeAccess lakeAccess;
  public SandboxRepairShedLayout repairShed;
  public static bool Contains(SandboxOpeningLayout layout,string siteId)=>layout!=null&&layout.revision>0&&!string.IsNullOrEmpty(layout.settlementId)&&(siteId==layout.industrialSiteId||siteId==layout.residentialSiteId);
 }
 [Serializable] public sealed class SandboxOpeningPath {public string id;public Vector3[] points=Array.Empty<Vector3>();}
 [Serializable] public sealed class SandboxLakeAccess {
  public Vector3 crossing,railForward;
  public string railEdgeId;
  public float width,halfSpan;
  public SandboxAccessPier[] piers=Array.Empty<SandboxAccessPier>();
  public SandboxAccessFlight[] flights=Array.Empty<SandboxAccessFlight>();
 }
 [Serializable] public sealed class SandboxAccessFlight {
  public Vector3[] treads=Array.Empty<Vector3>();
  public Vector2[] feet=Array.Empty<Vector2>();
 }
 [Serializable] public sealed class SandboxAccessPier {public Vector3 top,bottom;}
 [Serializable] public sealed class SandboxOpeningModel {
  public string role;
  public GameObject prefab;
 }
 [CreateAssetMenu(menuName="Snowrail/沙盘/开头两片区")]
 public sealed class SandboxOpeningProfile:ScriptableObject {
  public string settlementId="opening-lakeside",settlementName="湖湾聚落";
  public SandboxOpeningModel[] models=Array.Empty<SandboxOpeningModel>();
  public SandboxRepairShedProfile repairShed;
  [Min(4)] public float fenceRailOffset=6;
  [Header("工业区建筑与列车通道")]
  [Tooltip("建筑模型水平包络之外，到铁路中心线的保留距离；须覆盖车体宽度及过弯余量。修改列车尺寸后需复核。")]
  [Min(.1f)] public float industrialRailClearance=2;
  [Header("工业区站口进出弯")]
  [Min(20)] public float stationTurnCut=32;
  [Min(3)] public float stationTurnHandle=16;
  [Range(3,12)] public int fenceSegments=8;
  [Header("居住区站口足迹（相对聚落中心XZ）")]
  public Vector2[] residentialApproachOffsets=Array.Empty<Vector2>();
  public Vector2 recordsDoorOffset=new Vector2(0,-4.95f);
  [Header("湖岸木阶与人行过轨口（只做地图外观）")]
  public bool lakeAccessEnabled;
  public string lakeAccessRail="edge-2";
  [Tooltip("以居住区中心为原点的XZ控制点；终点仍取同源湖岸。")]
  public Vector2[] lakeAccessOffsets=Array.Empty<Vector2>();
  public Vector2 lakeCrossingOffset;
  [Min(.6f)] public float lakeAccessWidth=1.0f;
  [Min(1)] public float lakeCrossingHalfSpan=2.2f;
  [Range(.1f,.3f)] public float lakeStepRise=.16f;
  [Range(.25f,.5f)] public float lakeStepRun=.32f;
  [Min(.1f)] public float lakeMaximumLift=1.6f;
  public Material lakeWalkWood,lakeWalkSnow;
  public GameObject Resolve(string role){
   if(role=="rail-repair"&&repairShed&&repairShed.prefab)return repairShed.prefab;
   foreach(var entry in models)if(entry.role==role&&entry.prefab)return entry.prefab;
   throw new InvalidOperationException("开头模型未配置："+role);
  }
 }
}
