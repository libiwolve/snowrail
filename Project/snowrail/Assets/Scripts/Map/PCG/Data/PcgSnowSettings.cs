using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 积雪层的三个坡度旋钮（128×128 图的刻度；换地图尺寸必须重标，见交接文档 §6）。
    /// 2026-11-05 从 `PcgSettings` 拆出来的零件之一。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/积雪", fileName = "PcgSnow")]
    public sealed class PcgSnowSettings : ScriptableObject
    {
        [Tooltip("非山地格「挂不住雪」的坡度（每格宽的高度差）。超过就不铺雪、露下面的地形色。\n" +
                 "参考刻度：128×128 全图坡度 p50=0.27 / p90=0.63 / p99=1.18；64×64 时要填回 1.0。\n" +
                 "调小 = 雪更少（露更多地面）；调大 = 雪更多。0.60 ≈ 128 图的 p90。")]
        public float snowMaxSlope = 0.60f;

        [Tooltip("山地格（terr=0）的同一阈值 —— 山比平地更严格，只有缓坡才积雪，陡壁露岩。\n" +
                 "参考：128×128 山格 p50=0.77 / p90=1.19；64×64 时要填回 0.55。")]
        public float snowMaxSlopeMountain = 0.45f;

        [Tooltip("雪片半径缩放（只在「缓坡整格铺满」这一档生效；水岸亮边和林隙雪斑不受影响）。\n" +
                 "1 = 几乎贴格边，把下面的地面色全盖住；0.82 = 每格露出边缘一圈，格缝里透出群落色。")]
        [Range(0.4f, 1.1f)]
        public float snowRadiusScale = 0.82f;

        public static PcgSnowSettings CreateDefault() => CreateInstance<PcgSnowSettings>();
    }
}
