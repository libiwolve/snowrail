using UnityEngine;
namespace Snowrail.Map.Regions {
 [CreateAssetMenu(menuName="Snowrail/沙盘/煤场独立接轨")]
 public sealed class SandboxCoalAccessProfile:ScriptableObject {
  public const string AssetPath="Assets/Art/RegionAtlasV02/CoalAccess.asset";
  public string junctionNode="mine-switch-coal-yard-site-n6800",parentEdge="edge-3-after-mine",coalEdge="mine-rail-coal-yard-site-n6800";
  public string newNode="arrival-coal-switch-site-n6800",connectorEdge="arrival-coal-link";
  [Min(1)]public float parentSplit=14,coalRejoin=28,junctionCut=6;
  public float departureBearing=30;
  [Min(.1f)]public float departureHandle=4,arrivalHandle=4;
  [Min(1)]public float minimumApproachRadius=5.5f,minimumJunctionRadius=3;
  [Range(.01f,.3f)]public float approachGrade=.3f;
  [Min(.1f)]public float poleClearance=1.4f;
 }
}
