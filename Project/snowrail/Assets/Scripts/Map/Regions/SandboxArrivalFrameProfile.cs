using UnityEngine;

namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/到站取景")]
 public sealed class SandboxArrivalFrameProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/ArrivalFraming";
  [Tooltip("只用于两站演示的已到达终点；不改变探索记录。")]
  public bool enabledFraming=true;
  [Min(0)] public float maximumOffset=10;
  [Min(.1f)] public float settlingSeconds=1.5f;
  [Header("模型视角生效；近看列车、远看图纸时退回")]
  [Min(1)] public float closeSize=10,fullSize=18,fadeSize=30,farSize=48;
 }
}
