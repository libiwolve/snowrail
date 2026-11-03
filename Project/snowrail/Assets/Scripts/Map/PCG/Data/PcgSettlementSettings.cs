using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 聚落（人住哪儿）的全部旋钮。算法本体在 `PcgSettlement.cs`，这里只管数字。
    ///
    /// 原始设计（`snowrail\Docs\pcg-prototype\PCG-上下文包.md` 第 151~160 行）：
    ///   宜居分   = 水 + 资源 + 平坦 + 避风（各带权重）
    ///   人气     = 低频噪声（尺度 7~9 格，负责「这一带人多、那一带没人」）
    ///   定居强度 = 宜居分 × 人气
    ///   → 取分位数阈值切二值图 → 连通域 = 一个聚落 → 圆核平滑去毛刺
    ///   → 按面积分级 L1 村 / L2 镇 / L3 城
    ///
    /// ★ 关键：**不是逐格打分选点**，是先有一片连续的「人愿意住」的场，再由阈值和连通域自己切出聚落。
    /// </summary>
    [CreateAssetMenu(fileName = "PcgSettlement", menuName = "Snowrail/地图 PCG 聚落")]
    public sealed class PcgSettlementSettings : ScriptableObject
    {
        [Tooltip("关掉 = 不算聚落（每格 Settlement 保持 0）")]
        public bool applyOnLoad = true;

        [Header("宜居分：四项各带权重，权重全填 0 的那项直接跳过")]
        [Tooltip("水：离水面越近越高。水是定居第一要素 —— 打水、洗衣、走水路。★ 用平方衰减，" +
                 "只有真正挨着水的才高分；线性衰减会让整片低地一起沾光，聚落连成一条带")]
        public float weightWater = 0.32f;

        [Tooltip("平坦：坡度越缓越高，平地块额外加分。盖房子要在平地上")]
        public float weightFlat = 0.38f;

        [Tooltip("资源：森林场越浓=木材越足。以后接真正的「鹿 / 木 / 农地」三层时改这里")]
        public float weightWood = 0.30f;

        [Tooltip("避风：沿上风方向打射线算遮挡度。★ 数据还没有（风向 + 遮挡度场还没做），默认 0 = 不参与")]
        public float weightWind = 0f;

        [Header("四项的刻度")]
        [Tooltip("离水几格算「不方便打水」。实测这块图平均离水 5.3 格")]
        public float waterRange = 6f;

        [Tooltip("坡度到多少就完全不宜居（128 图全图坡度 p50=0.27 / p90=0.63 / p99=1.18）")]
        public float flatSlope = 1.20f;

        [Range(0f, 1f)]
        [Tooltip("平地块（数据里 flat=1 的格）的额外加分")]
        public float flatBonus = 0.25f;

        [Tooltip("森林到多少就算「木材充足」。实测 frst p50=0.48 / p90=0.62")]
        public float woodRef = 0.55f;

        [Header("人气：低频噪声")]
        [Tooltip("噪声尺度（格）：9 = 大约每 9 格换一片「人多/人少」。原始设计写 7~9")]
        public float popScale = 9f;

        [Tooltip("噪声种子。改它可以换一整套「哪一带人多」的分布")]
        public int popSeed = 20261030;

        [Tooltip("人气幂次：1 = 原样（太平，整片低地一起达标）；2.5 = 只有噪声峰值处才够格，" +
                 "聚落才会成「团」而不是顺着河铺成一条带")]
        public float popPower = 2.5f;

        [Range(0f, 1f)]
        [Tooltip("人气下限：噪声映射到 0.15~1，保证再偏僻的地方也可能冒出小村落（0 = 允许完全无人区大片空着）")]
        public float popFloor = 0.15f;

        [Header("聚落")]
        [Range(0.5f, 0.99f)]
        [Tooltip("定居强度的分位数阈值：0.90 = 只取最强的 10% 陆地格算「有人住」。★ 必须用分位数，" +
                 "固定阈值换地图尺寸就崩。0.85 会出 20 个聚落（平原人满为患、没有末日感），0.90 正好")]
        public float threshold = 0.90f;

        [Tooltip("腐蚀轮数（先瘦身再长回来）：切断只有 1 格宽的「桥」，聚落才会是团不是带。" +
                 "0 = 不腐蚀；2 = 削得更狠（小村子会消失）")]
        public int erodePasses = 1;

        [Tooltip("圆核平滑轮数：吃掉 1 格毛刺，让聚落边界是圆的不是锯齿")]
        public int smoothPasses = 1;

        [Tooltip("最小聚落面积（格）：小于它的连通域直接抹掉（否则会满地是 1 格的「村子」）")]
        public int minVillageCells = 12;

        [Tooltip("★ 最多保留几个聚落（按面积从大到小取）。0 = 不限。" +
                 "128×128 建议 5 = 1 城 2 镇 2 村 —— 世界要荒，人多了就不像末日了")]
        public int maxSettlements = 5;

        [Tooltip("L2 镇的最小面积（格）")]
        public int townCells = 80;

        [Tooltip("L3 城的最小面积（格）。原始设计里「城通常就是商业中心」")]
        public int capitalCells = 180;

        public static PcgSettlementSettings CreateDefault()
        {
            return CreateInstance<PcgSettlementSettings>();
        }
    }
}
