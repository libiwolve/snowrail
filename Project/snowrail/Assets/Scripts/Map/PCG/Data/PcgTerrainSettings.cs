using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 地形网格本身怎么建（裙边、分块、格缝、格半径、阴影、逐格物体）。
    /// 2026-11-05 从 `PcgSettings` 拆出来的零件之一 —— 原来四十多个字段挤在一个 asset 里，
    /// 改树的参数得先在一百行里翻；现在每个 Layer 只拿自己那份。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/地形网格", fileName = "PcgTerrain")]
    public sealed class PcgTerrainSettings : ScriptableObject
    {
        [Tooltip("裙边下探到最低格再往下多少（让沙盘有厚度）")]
        public float skirtDepth = 2.2f;

        [Tooltip("地形网格是否投射阴影。关掉可避免薄六棱柱在地表刷出自我阴影的黑边；遮挡关系本来就由格子高低本身表达了")]
        public bool terrainCastShadows = false;

        [Tooltip("地形分块：每块多少格（16 = 16×16 格一块）。块越小视锥剔除越精细、但物体数越多；0 = 整图合并")]
        public int terrainChunkCells = 16;

        [Tooltip("每格顶面的半径系数：1 = 完全贴合（相邻同高格会连成一片，看不出六边形）；0.985 = 留 1.5% 的缝，整片台地也能读出格子")]
        public float cellRadius = 0.985f;

        [Tooltip("格缝深度（米）：相邻两格同高时也往下挖这么多，形成一道暗缝。0 = 关闭")]
        public float groutDepth = 0.06f;

        [Tooltip("暴力建图：每格一个独立 GameObject。只在要单格调试时勾上（会很慢，且 mesh 数从几十涨到几千）")]
        public bool perCellObjects = false;

        public static PcgTerrainSettings CreateDefault() => CreateInstance<PcgTerrainSettings>();
    }
}
