using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>探险图换成沙盘美术所需的配方：沙盘层设置 + 材质 + 网格与层开关。</summary>
    [CreateAssetMenu(fileName = "ExpeditionWorld", menuName = "Snowrail/探险/沙盘美术配方")]
    public sealed class ExpeditionWorldArt : ScriptableObject
    {
        [Header("沙盘配方")]
        public PcgSettings settings;
        public Material[] terrainMaterials = new Material[0];
        public Material[] waterMaterials = new Material[0];

        [Header("网格（六边格）")]
        public int cols = 15;
        public int rows = 9;
        public float cellW = 1.7320508f;

        [Header("树（探险图密度）")]
        [Tooltip("森林阈值：越小树越密（沙盘默认 0.42）")]
        public float treeMinForest = 0.30f;
        [Tooltip("单格树上限（沙盘默认 9）")]
        public int treeMaxPerCell = 14;

        [Header("高度")]
        [Tooltip("地形的世界高度上限（米），按事实高度归一后乘这个数")]
        public float maxRelief = 2.4f;

        [Header("层开关")]
        public bool terrain = true;
        public bool lake = true;
        public bool water = true;
        public bool snow = true;
        public bool soil = true;
        public bool bush = true;
        public bool tree = true;
        public bool stone = true;
        public bool steam = true;
        [Tooltip("按群落地被：苔藓/芦苇/冰棱/碎石/草簇/硫华等程序化低模")]
        public bool biomeCover = true;
    }
}