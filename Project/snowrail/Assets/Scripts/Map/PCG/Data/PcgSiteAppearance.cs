using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public struct PcgSiteZone
    {
        public string purpose;
        [Tooltip("原始地图坐标中的范围；不包含 [PCG] 根的平移。")]
        public Bounds bounds;
    }

    [CreateAssetMenu(menuName = "Snowrail/PCG/布局/据点外观与占地")]
    public sealed class PcgSiteAppearance : ScriptableObject
    {
        public int centerCell;
        public GameObject prefab;
        public Vector3 position;
        public Vector3 rotation;
        [Tooltip("替代旧据点地面的格号；可包含建筑、道路和岸边设施的预留格。")]
        public int[] reservedCells = new int[0];
        public PcgSiteZone[] zones = new PcgSiteZone[0];
        [Tooltip("可选林缘疏密过渡宽度；0 保持原有森林规则。")]
        [Min(0)] public float treeTransitionWidth;
        [Range(0,1)] public float treeEdgeDensity=.15f;
    }
}
