using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/沿线人迹")]
    public sealed class PcgRuinSettings : ScriptableObject
    {
        [Min(0)] public int maxCount = 70;
        [Range(0, 1)] public float maxHeightNormalized = .55f;
        [Range(0, 1)] public float nearWaterChance = .16f;
        [Range(0, 1)] public float nearRailChance = .11f;
        [Range(0, 1)] public float nearSettlementChance = .20f;
        [Range(0, 1)] public float outskirtsChance = .07f;
        [Range(0, 1)] public float wildernessChance = .003f;
        [Min(0)] public float footprintRadius = 1f;
    }
}
