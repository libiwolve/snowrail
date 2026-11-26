using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>探险图换成沙盘美术所需的配方：沙盘层设置 + 材质 + 网格与层开关。</summary>
    [CreateAssetMenu(fileName = "ExpeditionWorld", menuName = "Snowrail/探险/沙盘美术配方")]
    public sealed class ExpeditionWorldArt : ScriptableObject
    {
        [Header("冬日棋盘（留空保留原表现）")]
        public ExpeditionBoardStyle boardStyle;
        [Header("沙盘配方")]
        public PcgSettings settings;
        public Material[] terrainMaterials = new Material[0];
        public Material[] waterMaterials = new Material[0];

        [Header("网格（六边格）")]
        public int cols = 15;
        public int rows = 9;
        public float cellW = 1.7320508f;
        public Vector2 BoardSize => new Vector2(Mathf.Max(1, cols) * Mathf.Max(.1f, cellW),
            Mathf.Max(1, rows) * Mathf.Max(.1f, cellW) * .8660254f);

        [Header("树（探险图密度）")]
        [Tooltip("森林阈值：越小树越密（沙盘默认 0.42）")]
        public float treeMinForest = 0.30f;
        [Tooltip("单格树上限（沙盘默认 9）")]
        public int treeMaxPerCell = 14;

        [Range(0f, 1f), Tooltip("近景树冠分层程度，不改变树的位置、数量或群落配色。")]
        public float treeCrownSeparation;
        [Range(0, 1)] public float treeGrouping;
        [Range(.4f, 1.5f)] public float treeCrownWidth = 1;
        [Tooltip("枯树使用裸枝轮廓；只改表现，保留原位置、比例和群落条件。")]
        public bool bareDeadTrees;

        [Header("高度")]
        [Tooltip("地形的世界高度上限（米），按事实高度归一后乘这个数")]
        public float maxRelief = 2.4f;
        [Range(0f, 3f), Tooltip("行走走廊之外的细节起伏倍率：0=平，1=默认，2=更明显；走廊/站台始终压平。")]
        public float detailRelief = 1f;
        [Header("地面层次")]
        [Range(0, 1), Tooltip("压低相邻地形格的色差，保留源地形与群落身份。")]
        public float groundPaletteBlend;
        [Range(.98f, 1f)] public float groundCellRadius = .985f;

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
