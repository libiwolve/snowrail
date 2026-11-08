using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/布局/植被净空")]
    public sealed class PcgClearanceSettings : ScriptableObject
    {
        [Min(0)] public float trackHalfWidth = .46f;
        [Min(0)] public float treeMargin = .59f;
        [Min(0)] public float lowPlantMargin = .32f;
        [Min(0)] public float scatterRadius = .8f;
        [Min(0)] public float siteEdgeMargin = .15f;
    }
}
