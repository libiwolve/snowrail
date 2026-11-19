using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 下车点建筑的素材清单。放 Resources/Expedition/LandingArt，生成器按路径加载，
    /// 这样不用改场景 YAML 也能把沙盘同款建筑模型接进来。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/探险/下车点建筑素材")]
    public sealed class ExpeditionLandingArt : ScriptableObject
    {
        [Tooltip("沙盘里现成的建筑模块 prefab（复用，不复制资产）。")]
        public GameObject[] buildings = new GameObject[0];
        [Tooltip("相对沙盘的缩放：探险图里一栋房应比树略高。")]
        [Min(0.001f)] public float scale = 0.12f;
        [Tooltip("一次最多摆几栋；按附近聚落规模再截断。")]
        [Range(1, 12)] public int maxBuildings = 5;
        [Tooltip("离起点节点的最小 / 最大距离（探险图单位）。")]
        public float minRadius = 0.7f;
        public float maxRadius = 1.6f;
        public bool randomYaw = true;
    }
}
