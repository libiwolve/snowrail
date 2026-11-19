using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Optional working yards and edge treatment, independent of settlement facts and house modules.</summary>
    [CreateAssetMenu(menuName="Snowrail/聚落/作业区与林缘配置")]
    public sealed class SettlementDressing : ScriptableObject
    {
        public SettlementModulePlacement[] modules=new SettlementModulePlacement[0];
        public SettlementLane[] lanes=new SettlementLane[0];
        public Bounds[] openSpaces=new Bounds[0];
        [Tooltip("从建筑、作业场地边界向外恢复原有森林密度的距离；0 关闭。不新增树木。")]
        [Min(0)] public float treeTransitionWidth=4;
        [Range(0,1)] public float treeEdgeDensity=.15f;
    }
}
