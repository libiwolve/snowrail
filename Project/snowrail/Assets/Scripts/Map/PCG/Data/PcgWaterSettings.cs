using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 河宽 / 水面 / 冰 / 湖 的全部旋钮（WaterLayer、LakeLayer、冰盖共用一个资产）。
    /// 2026-11-05 从 `PcgSettings` 拆出来的零件之一。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/水面与冰", fileName = "PcgWater")]
    public sealed class PcgWaterSettings : ScriptableObject
    {
        [Header("河宽（按河道等级）")]
        [Tooltip("主干宽度（世界单位，格宽约 1.732）")]
        public float widthMain = 0.84f;
        public float widthSecondary = 0.46f;
        public float widthTributary = 0.26f;

        [Header("水面")]
        [Tooltip("水面相对格顶的抬高，避免与地形 z-fighting")]
        public float waterLift = 0.05f;

        [Tooltip("相邻两段河带在格心附近是共面重叠的，每段错开这个高度避免闪面（米）")]
        public float layerStep = 0.0012f;

        [Tooltip("落差处的水墙往【下游格】里缩进多少（米）。水墙原本正好落在两格共用的那条边上，和六棱柱侧面完全共面 ⇒ 必然 z-fighting")]
        public float waterWallInset = 0.035f;

        [Tooltip("水墙宽度相对河宽的收缩比例，让墙两端不顶到六边形的角点")]
        public float waterWallWidthScale = 0.96f;

        [Header("冰")]
        [Tooltip("冰盖比水面窄多少，露出的一圈就是河蓝")]
        public float iceCapScale = 0.84f;

        [Tooltip("冰盖相对河带的额外抬高，必须明显大于 layerStep")]
        public float iceCapLift = 0.030f;

        [Tooltip("平地薄冰的六边形半径。★ 这个值是**外接圆**（角点到中心），1.0 才刚好角对角铺满；" +
                 "取 1.02 让相邻格的边互相压一点点 —— 0.98 时每条边会留 0.03 的缝，" +
                 "整片水面看起来就是【一格一个的水坑】（2026-11-05 用户实测）")]
        public float flatIceRadius = 1.02f;

        [Tooltip("平地薄冰相对格顶的抬高")]
        public float flatIceLift = 0.04f;

        [Header("湖")]
        [Tooltip("湖格水面相对岸边最低格下沉多少米。数据侧湖格高度是「水面基准」、比盆外的岸还高 ⇒ 不沉就是地上悬河")]
        public float lakeShoreMargin = 0.15f;

        [Tooltip("湖面 = PcgLakeBasin 算出的 LakeSurface + 这个值（0.02 ≈ 贴着水面画）")]
        public float lakeLift = 0.02f;

        [Tooltip("湖面六边形的半径。★ 同样是**外接圆**半径：1.0 = 角对角刚好铺满，1.02 让相邻格重叠一点点。" +
                 "原来取 0.98 导致每格之间露出 0.03 的缝 ⇒ 整片湖被切成【规则的六边形小水坑】（2026-11-05 用户实测）")]
        public float lakeRadius = 1.02f;

        /// <summary>按河道等级取宽度</summary>
        public float WidthOf(int level)
        {
            if (level == 1) return widthMain;
            if (level == 2) return widthSecondary;
            return widthTributary;
        }

        public static PcgWaterSettings CreateDefault() => CreateInstance<PcgWaterSettings>();
    }
}
