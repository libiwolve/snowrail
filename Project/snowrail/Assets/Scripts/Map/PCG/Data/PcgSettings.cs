using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 程序化地图的全部可调参数。一个对象管到底：想改河宽、想改沙盘厚度、想改冰盖宽度，
    /// 都在这一个资产里，不用去翻代码。
    /// </summary>
    [CreateAssetMenu(fileName = "PcgSettings", menuName = "Snowrail/地图 PCG 参数")]
    public sealed class PcgSettings : ScriptableObject
    {
        [Header("气候与冰")]
        [Tooltip("温度场与冰的旋钮（PcgClimate.asset）。留空 = 直接用 JSON 里 Python 算好的冰。点菜单 Tools/Snowrail/地图 PCG/气候与冰：新建或定位 PcgClimate.asset 生成")]
        public PcgClimateSettings climate;

        [Header("群落")]
        [Tooltip("每格是哪种自然景（PcgBiome.asset）：地面色与树都按它取规则。" +
                 "留空 = 不算群落，地面色和树保持原来那套。点菜单 Tools/Snowrail/地图 PCG/群落：新建或定位 PcgBiome.asset")]
        public PcgBiomeSettings biome;

        [Header("聚落")]
        [Tooltip("人住哪儿（PcgSettlement.asset）：宜居分 × 人气噪声 → 分位阈值 → 连通域 → 按面积分级。" +
                 "留空 = 不算聚落。点菜单 Tools/Snowrail/地图 PCG/聚落：新建或定位 PcgSettlement.asset")]
        public PcgSettlementSettings settlement;

        [Header("资源")]
        [Tooltip("哪一格有什么（PcgResource.asset）：按地形 + 群落 + 成簇噪声撒。" +
                 "留空 = 不算资源。点菜单 Tools/Snowrail/地图 PCG/资源：新建或定位 PcgResource.asset")]
        public PcgResourceSettings resource;

        [Header("地形")]
        [Tooltip("裙边下探到最低格再往下多少（让沙盘有厚度）")]
        public float skirtDepth = 2.2f;

        [Tooltip("地形网格是否投射阴影。关掉可避免薄六棱柱在地表刷出自我阴影的黑边；" +
                 "遮挡关系本来就由格子高低本身表达了")]
        public bool terrainCastShadows = false;


        [Tooltip("地形分块：每块多少格（16 = 16×16 格一块）。块越小视锥剔除越精细、但物体数越多；0 = 整图合并。" +
                 "★ 2026-10-30 从 4 调到 16：64×64 地图 ⇒ 4×4 = 16 块（× 地形桶 ≈ 50 个 mesh），" +
                 "分块少了点但剔除本来就用得不多，mesh 数从 4096 降下来才是关键")]
        public int terrainChunkCells = 16;

        [Tooltip("每格顶面的半径系数：1 = 完全贴合（相邻同高格会连成一片，看不出六边形）；0.985 = 留 1.5% 的缝，整片台地也能读出格子")]
        public float cellRadius = 0.985f;

        [Tooltip("格缝深度（米）：相邻两格同高时也往下挖这么多，形成一道暗缝。0 = 关闭")]
        public float groutDepth = 0.06f;
        /// <summary>
        /// 暴力建图：每格生成一个独立的 GameObject（自带 hex 和颜色），不做 mesh 合并。
        /// 用户 2026-10-25 的要求：先能"每格有自己属性"地把地图建出来，性能最后再优化。
        /// ★ 2026-10-30 性能优化第一刀：默认改 false。实测 64×64 逐格物体 = 4096 个 mesh /
        ///   4096 次 draw call / 场景 226 MB；改成「chunk × 地形」合桶后只剩 ~50 个 mesh，
        ///   而颜色本来就是 Bucket.Tint 逐格写进顶点色的 ⇒ 画面不变，只是没法单独点选一格。
        ///   真要逐格调试再勾上（会很慢）。
        /// </summary>
        public bool perCellObjects = false;

        /// <summary>
        /// 林地在地面上再铺一层「林下绿片」（按这格树的数量给淡绿→深绿）。
        /// ★ 2026-10-30 解耦：这个行为原来是跟着 perCellObjects 【反着】走的（暴力模式不铺）。
        ///   perCellObjects 默认关掉之后必须独立出来，否则"关物体合并"会顺手把绿片打开 —— 画面就不是他看的那个了。
        ///   默认 false = 不铺，与 2026-10-25 以来他一直在看的画面一致。想试绿片（林子更浓）再勾。
        /// </summary>
        [Tooltip("林地额外铺一层林下绿片（按树的多少给深浅）。★ 2026-11-03 起默认打开：树缩到 0.52 米后，靠散点读不出「林子」，要靠这一层把整格铺满")]
        public bool treeFootDisc = true;

        // ---------- 积雪层 ----------
        // ★ 2026-10-30 用户「大部分地方都被积雪盖住了」：雪层原来把「坡度 ≥ 1.0 就不挂雪」写死在代码里，
        //   这个 1.0 是配 64×64 图的（那时候全图坡度 p50 就到 1.1）。
        //   128×128 图方格翻倍、RELIEF 不变，坡度整体减半（全图 p50 0.27 / p90 0.63）⇒ 1.0 等于全图都小于阈值
        //   ⇒ 除了陡山，每格都铺满雪，群落的地面色全被盖住。所以挪到这里当旋钮，默认值配 128 图。

        [Tooltip("非山地格「挂不住雪」的坡度（每格宽的高度差）。超过就不铺雪、露下面的地形色。\n" +
                 "参考刻度：128×128 全图坡度 p50=0.27 / p90=0.63 / p99=1.18；64×64 时要填回 1.0。\n" +
                 "调小 = 雪更少（露更多地面）；调大 = 雪更多。0.60 ≈ 128 图的 p90。")]
        public float snowMaxSlope = 0.60f;

        [Tooltip("山地格（terr=0）的同一阈值——山比平地更严格，只有缓坡才积雪，陡壁露岩。\n" +
                 "参考：128×128 山格 p50=0.77 / p90=1.19；64×64 时要填回 0.55。")]
        public float snowMaxSlopeMountain = 0.45f;

        [Tooltip("雪片半径缩放（只在「缓坡整格铺满」这一档生效；水岸亮边和林隙雪斑不受影响）。\n" +
                 "1 = 旧值 0.90（几乎贴格边，把下面的地面色全盖住）；0.82 = 每格露出边缘一圈，格缝里透出群落色。\n" +
                 "★ 想看见群落色块就往下拨（0.7~0.85）；想雪更连绵就往 1 拨。")]
        [Range(0.4f, 1.1f)]
        public float snowRadiusScale = 0.82f;

        // ---------- 地热蒸汽 ----------
        // ★ 2026-10-30 用户：「这都看不清啊，我还以为是普通的水潭啊，而且温泉怎么会冻上呀？
        //   你可以加一点粒子发射器发射热气？」⇒ 温泉光靠地面色认不出来（平地 + 雪白 = 像冻住的潭），
        //   加一层往上冒的白汽当标识。要冒气的群落由 PcgBiomeSettings 里那条规则的 steamPerCell 决定。

        [Tooltip("蒸汽粒子用的材质（PcgMaterials 会自动建 Assets/Materials/PCG/Steam.mat 并挂到这里）。留空则不冒气")]
        public Material steamMaterial;

        [Tooltip("每个「要冒气」的格子上，真的冒气的概率。128 图温泉约 233 格 ⇒ 0.12 大约 28 股")]
        [Range(0f, 1f)]
        public float steamChance = 0.12f;

        [Tooltip("每股气每秒发射几个粒子。想更成片就往上（10~14），想稀疏就往下（4）")]
        public float steamRate = 9f;

        [Tooltip("粒子最大直径（米）。它会从 0.35 倍长到这个值再淡出 ⇒ 这是「长大之后」的尺寸。1.0 以上会很糊")]
        public float steamSize = 0.85f;

        [Tooltip("上升速度（米/秒）。1.2~2.2 像热气，超过 3 就像烟囱冒烟")]
        public float steamRise = 1.60f;

        [Tooltip("一个粒子活多久（秒）。× 上升速度 ≈ 气柱高度：2.8 × 1.6 ≈ 4.5 米")]
        public float steamLife = 2.80f;

        [Tooltip("喷口半径（米）。0.35 ≈ 一股柱；调到 0.6 以上会摊成一片雾")]
        public float steamRadius = 0.35f;

        [Tooltip("气柱相对地面的抬高，避免第一个粒子埋在地里")]
        public float steamLift = 0.10f;


        [Header("河宽（程序化，按河道等级）")]
        [Tooltip("主干宽度（世界单位，格宽约 1.732）")]
        public float widthMain = 0.84f;
        public float widthSecondary = 0.46f;
        public float widthTributary = 0.26f;

        [Header("水面")]
        [Tooltip("水面相对格顶的抬高，避免与地形 z-fighting")]
        public float waterLift = 0.05f;

        [Tooltip("相邻两段河带在格心附近是共面重叠的，每段错开这个高度避免闪面（米）")]
        public float layerStep = 0.0012f;

        [Tooltip("落差处的水墙往【下游格】里缩进多少（米）。水墙原本正好落在两格共用的那条边上，" +
                 "和六棱柱自己的侧面完全共面 ⇒ 必然 z-fighting；缩进一点让水墙贴着瀑布内侧")]
        public float waterWallInset = 0.035f;

        [Tooltip("水墙宽度相对河宽的收缩比例，让墙两端不顶到六边形的角点")]
        public float waterWallWidthScale = 0.96f;

        [Header("冰")]
        [Tooltip("冰盖比水面窄多少，露出的一圈就是河蓝")]
        public float iceCapScale = 0.84f;

        [Tooltip("冰盖相对河带的额外抬高，必须明显大于 layerStep")]
        public float iceCapLift = 0.030f;

        [Tooltip("平地薄冰的六边形半径（1 格含内切圆 0.866）")]
        public float flatIceRadius = 0.96f;

        [Tooltip("平地薄冰相对格顶的抬高")]
        public float flatIceLift = 0.04f;

        [Header("湖")]
        [Tooltip("★ 湖格整体**下沉**多少米（只影响渲染，不改数据）。数据侧湖格高度是「水面基准」、比盆外的岸还高 0.3~0.9 米，直接画就是地上悬河。★ 0.5 = 岸壁露 0.24 米，像缓坡；1.0 会让岸壁露 0.74 米，看着像「岸边悬空」")]
        public float lakeShoreMargin = 0.15f;

        [Tooltip("湖面 = PcgLakeBasin 算出的 LakeSurface + 这个值。★ 2026-11-03 从 0.45 降到 0.02：原来 0.45 是当「水深」用的，但数据侧湖格高度本来就是水面基准、不是盆底 ⇒ 抬 0.45 米画出来是「地上悬河」")]
        public float lakeLift = 0.02f;

        [Tooltip("湖面六边形的半径。1 格的内切圆半径是 0.866，取 0.98 能盖满格面又不越界")]
        public float lakeRadius = 0.98f;

        [Header("树")]
        [Tooltip("允许长树的森林权重下限（数据里的 frst，0~1）。低于它的格子一棵都不长")]
        public float treeMinForest = 0.42f;   // 只留真正的林心，白地上才有成块的林子

        [Tooltip("frst = 1 的格子上最多几棵（按 t² 衰减：林缘只有一两棵、林心才这个数）")]
        public int treeMaxPerCell = 9;

        [Tooltip("树高（米）。★ 这是沙盘，不做比例写实 —— 树的大小只服务俯视可读性，不参与「一格 800 米」的换算（2026-11-03 试过缩到 0.52，俯视直接看不见了，已改回）")]
        public float treeHeight = 1.55f;     // 树加大一档，密林才有高度感

        [Tooltip("每棵树的高度随机幅度（0.30 ⇒ 0.8~1.4 倍）")]
        public float treeJitter = 0.38f;     // 尺寸差拉大，林子里高低错落

        /// <summary>枯木比例（褐色、不挂雪）</summary>
        [Header("河岸（退距 + 河谷密林带）")]
        public int bankClearCells = 1;        // 紧贴水面的几格不长乔木（给水面留视觉通道）
        public int bankForestRadius = 3;      // 河谷带半径：此范围内算「河谷密林」
        // ★ 填 1 = 岸边不再额外加树。原来 1.20 会让湖/河的岸线长成一整圈均匀的树项链
        //   （2026-10-30 用户：「为什么树会围着一个圈圈」）—— 因为 wdist 是一圈圈等距的，
        //   整圈一起×1.2 就等于画了个圆。想加密就填 1.1 左右，别超过 1.3。
        public float bankForestBoost = 1.00f;

        [Range(0f, 1f)] public float treeDeadRatio = 0.06f;

        /// <summary>挂边比例：下面两层枝的上沿压薄雪（顶层不压，否则满树白尖）</summary>
        [Range(0f, 1f)] public float treeCollarRatio = 0.80f;

        /// <summary>雪尖比例（格级）：多少格子会挑一棵挂雪尖，一格最多一棵</summary>
        [Range(0f, 1f)] public float treeTipCellRatio = 0.20f;

        [Tooltip("树材质。留空 = 用森林地形材质（会先凑合着能看，正式请跑「重建材质资产」）")]
        public Material treeMaterial;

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

        /// <summary>没有资产时用的默认值（代码 / 测试里 new 出来就能跑）</summary>
        public static PcgSettings CreateDefault()
        {
            return ScriptableObject.CreateInstance<PcgSettings>();
        }

        /// <summary>按河道等级取宽度</summary>
        public float WidthOf(int level)
        {
            if (level == 1) return widthMain;
            if (level == 2) return widthSecondary;
            return widthTributary;
        }
    }
}
