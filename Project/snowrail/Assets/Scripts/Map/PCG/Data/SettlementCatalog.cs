using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public sealed class SettlementBinding
    {
        [Tooltip("使用现有布局的据点格号。地图换版时需迁移，不能当成跨地图永久 ID。")]
        public int siteId;
        public string displayName;
        public SettlementDefinition definition;
        public int seed;
    }
    [CreateAssetMenu(menuName="Snowrail/聚落/设定目录")]
    public sealed class SettlementCatalog : ScriptableObject
    {
        public SettlementBinding[] sites = new SettlementBinding[0];
    }
}
