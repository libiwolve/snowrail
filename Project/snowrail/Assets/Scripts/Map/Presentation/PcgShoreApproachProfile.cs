using System;
using UnityEngine;
namespace Snowrail.Map.Presentation {
 [CreateAssetMenu(menuName="Snowrail/沙盘表现/泉岸干地步道")]
 public sealed class PcgShoreApproachProfile:ScriptableObject {
  [Tooltip("经地面复勘选定的外围干地格；仅适用于指定世界版本。")] public int startCell;
  public string terrainRevision;
  [Tooltip("从干岸反向寻找可达的外围驻足地。startCell改作搜索区中心和优先方向，不会移动列车或任何聚落。")] public bool chooseConnectedStart;
  [Min(1)] public float minimumApproachDistance=18;
  [Min(.5f)] public float landingRadius=2.2f;
  [Min(.1f)] public float halfWidth=.45f;
  [Tooltip("格心离起点的最远搜索距离。")] public float searchRadius=70;
  [Range(.01f,1)] public float maximumGrade=.32f;
  [Tooltip("驻足点距最近泉眼的最大距离，不将行人引入泉眼。")] public float arrivalRadius=3.5f;
  public Color compactSnow=new Color(.67f,.73f,.75f), snowLip=new Color(.81f,.86f,.87f);
  public void Validate(string revision,int count){
   if(startCell<0||startCell>=count||revision!=terrainRevision||!(halfWidth>=.12f&&halfWidth<=2)||!(searchRadius>=5&&searchRadius<=200)||!(maximumGrade>0&&maximumGrade<=1)||!(arrivalRadius>halfWidth&&arrivalRadius<12)||(chooseConnectedStart&&(!(minimumApproachDistance>arrivalRadius&&minimumApproachDistance<searchRadius)||!(landingRadius>=halfWidth&&landingRadius<=8))))throw new InvalidOperationException("泉岸步道版本、入口或尺寸无效。");
  }
 }
}
