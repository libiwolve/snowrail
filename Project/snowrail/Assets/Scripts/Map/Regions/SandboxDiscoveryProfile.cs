using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/地点发现事件牌")]
 public sealed class SandboxDiscoveryProfile:ScriptableObject {
  public const string ResourcePath="Sandbox/Discoveries";
  public bool enabledDiscoveries=true;
  public GameObject eventUI;
  [Tooltip("复用组员手牌区的沙盘派生预制体，只在牌桌打开时显示。")]
  public GameObject handUI;
  [Tooltip("覆盖晴天六格视距与车头前探；查询范围本身不会揭示地点。")]
  [Range(1,16)] public int queryRadiusCells=12;
  [Min(.2f)] public float scanSeconds=1;
  [Min(0)] public float cardSpacingSeconds=6;
  [Tooltip("发现提示默认保留，等待玩家处理；不暂停列车，不自动抢事件焦点。")]
  public float timeToLive=0;
  public string[] sourceKinds={"trace","household","spring","impact","report"};
 }
}
