using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 树 / 灌木 / 土斑 / 河岸退距 的旋钮（TreeLayer、BushLayer、SoilLayer 共用）。
    /// 2026-11-05 从 `PcgSettings` 拆出来的零件之一。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/植被", fileName = "PcgTree")]
    public sealed class PcgTreeSettings : ScriptableObject
    {
        [Header("树")]
        [Tooltip("允许长树的森林权重下限（数据里的 frst，0~1）。低于它的格子一棵都不长")]
        public float treeMinForest = 0.42f;

        [Tooltip("frst = 1 的格子上最多几棵（按 t² 衰减：林缘只有一两棵、林心才这个数）")]
        public int treeMaxPerCell = 9;

        [Tooltip("树高（米）。这是沙盘，不做比例写实 —— 树的大小只服务俯视可读性，不参与「一格 800 米」的换算")]
        public float treeHeight = 1.55f;

        [Tooltip("每棵树的高度随机幅度（0.30 ⇒ 0.8~1.4 倍）")]
        public float treeJitter = 0.38f;

        [Range(0f, 1f), Tooltip("树冠层次：0 保留沙盘原轮廓，1 露出更清晰的分层枝冠，供近距离微缩模型使用。")]
        public float crownSeparation;

        [Tooltip("树材质。留空 = 用森林地形材质（会先凑合着能看，正式请跑「重建材质资产」）")]
        public Material treeMaterial;

        [Header("林地地面")]
        [Tooltip("林地额外铺一层林下绿片（按树的多少给深浅）。树缩得小时靠这一层把整格铺满才读得出「林子」")]
        public bool treeFootDisc = true;

        [Header("河岸（退距 + 河谷密林带）")]
        [Tooltip("紧贴水面的几格不长乔木（给水面留视觉通道）")]
        public int bankClearCells = 1;

        [Tooltip("河谷带半径：此范围内算「河谷密林」")]
        public int bankForestRadius = 3;

        [Tooltip("河谷带加密倍率。填 1 = 岸边不额外加树（原来 1.20 会让岸线长成一整圈均匀的树项链）")]
        public float bankForestBoost = 1.00f;

        [Range(0f, 1f)] public float treeDeadRatio = 0.06f;

        [Tooltip("挂边比例：下面两层枝的上沿压薄雪（顶层不压，否则满树白尖）")]
        [Range(0f, 1f)] public float treeCollarRatio = 0.80f;

        [Tooltip("雪尖比例（格级）：多少格子会挑一棵挂雪尖，一格最多一棵")]
        [Range(0f, 1f)] public float treeTipCellRatio = 0.20f;

        [Header("灌木")]
        [Tooltip("森林密度低于这个值就不长灌木（和 treeMinForest 同一把尺子）")]
        public float bushMinForest = 0.30f;

        [Tooltip("灌木整体抬高：贴地薄片要略高于地形，否则 z-fight")]
        public float bushLift = 0.008f;

        [Header("土斑")]
        [Tooltip("土片半径：一律占满一格（只在个别格子收一点，别压出格缝）")]
        public float soilRadius = 0.96f;

        [Range(0f, 1f)] [Tooltip("整片林地里出现土斑的概率：只是偶尔点缀，不是每格都有")]
        public float soilChance = 0.18f;

        [Tooltip("土片抬高：要高于雪层(0.006)，让雪里的土露出来")]
        public float soilLift = 0.014f;

        public static PcgTreeSettings CreateDefault() => CreateInstance<PcgTreeSettings>();
    }
}
