using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName="Snowrail/聚落/生成配置")]
    public sealed class SettlementGenerationRequest : ScriptableObject
    {
        public int siteId;
        public int seed=17;
        [Tooltip("美术布局相对据点中心的平移，不改行政占地。")]
        public Vector2 offset;
        public float orientation;
        public SettlementDefinition definition;
        public SettlementLayoutPattern layout;
        public SettlementArtKit art;
        public SettlementDressing dressing;
    }
}
