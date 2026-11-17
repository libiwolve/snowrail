using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/聚落自然林缘")]
    public sealed class PcgSettlementEdgeProfile : ScriptableObject
    {
        public bool enabled=true;
        public PcgSiteAppearance appearance;
        public SettlementComposition composition;
        public PcgForestProfile forest;
        public int seed=71383;
        [Min(1)] public float edgeBand=18;
        [Range(0,1)] public float edgeDensity=.9f;
        [Range(0,1)] public float innerDensity=.10f;
        [Min(1)] public float patchScale=12;
        [Min(0)] public float buildingGap=.7f;
        [Min(0)] public float roadGap=.7f;
        [Tooltip("可恢复预留区外被原矩形净空裁掉的生态候选范围；仅补原净空拒绝的树，不重复已有森林，也不扩大地点归属。")]
        [Min(0)] public float restoreMargin;
        [Tooltip("指向最近既有铁路，保留稀疏的接近视线；不生成道路或运营站。")]
        public Vector2 approachDirection;
        [Range(0,45)] public float approachHalfAngle=16;
        [Tooltip("恢复预留区及配置边缘范围内被原净空裁掉的生态候选；不改变行政占地或向水域、铁路补树。")]
        public PcgForestTree[] trees=new PcgForestTree[0];
        public GameObject generatedPrefab;
        public string terrainRevision,landscapeFingerprint,sourceGeometryHash;
    }
}
