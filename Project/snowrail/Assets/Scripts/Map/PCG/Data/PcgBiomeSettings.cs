using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 一条群落规则 = 一句「什么样的格子算它」。按 priority 从高到低逐条试，
    /// **第一条全部门槛都满足的就是这格的群落**（硬门槛，不做打分加权——打分很难调，也没法向组员解释）。
    /// </summary>
    [System.Serializable]
    public sealed class BiomeRule
    {
        [Tooltip("显示名。Console 统计表里用的就是它，改成中文名方便对着看")]
        public string name = "新群落";

        [Tooltip("关掉 = 这条不参与判定（不用删，留着对比用）")]
        public bool enabled = true;

        [Tooltip("优先级：数字越大越先试。兜底那条写 0，并把所有门槛放到最宽")]
        public int priority = 0;

        [Header("硬门槛（任何一条不满足就跳到下一条规则）")]
        [Tooltip("允许的地形类型：0 山 / 1 雪原 / 2 平原 / 3 森林 / 4 湖 / 5 河。留空 = 不限")]
        public int[] terrainMask = new int[0];

        [Tooltip("温度区间 ℃：x = 最低，y = 最高。(-60, 60) 就等于不限。" +
                 "这块图实测：山 −24~−8 / 雪原 −26~−12 / 平原 −17~−8 / 森林 −12~0；地热点缀能把自己抬到 +4")]
        public Vector2 temperature = new Vector2(-60f, 60f);

        [Tooltip("湿度区间 0~1：x = 最低，y = 最高（数据里的 moi）。实测：山 0.26~0.41 / 雪原 0.22~0.34 / " +
                 "平原 0.40~0.45 / 森林 0.51~0.61")]
        public Vector2 moisture = new Vector2(0f, 1f);

        [Tooltip("海拔区间 0~1：0 = 全图最低格，1 = 最高格。实测：山 0.56~0.74 / 雪原 0.64~0.78 / " +
                 "平原 0.51~0.57 / 森林 0.33~0.44")]
        public Vector2 altitude = new Vector2(0f, 1f);

        [Tooltip("坡度上限：0 = 不限。★这块图的坡度刻度（相邻格高差 ÷ 格距）：缓坡 0.5~1.0，" +
                 "一般 1.0~1.6，陡壁 2.0 以上。别按 0.5 当陡")]
        public float maxSlope = 0f;

        [Tooltip("坡度下限：0 = 不限。碎石坡这种「只在陡壁出现」的群落才填。" +
                 "参考刻度（六邻居最大 |Δh|/格距）：64×64 山格 p75=2.1 / 128×128 山格 p90=1.35、p95=1.38 —— " +
                 "★ 换地图尺寸时这个数必须跟着改，方格数翻倍会让坡度量级减半")]
        public float minSlope = 0f;

        [Header("外观")]
        [Tooltip("地面色（顶点色 tint）。只换色相/饱和、不动明暗，所以格缝和山脊起伏不会被抹掉")]
        public Color groundColor = new Color(1f, 1f, 1f, 1f);

        [Range(0f, 1f)]
        [Tooltip("这条群落的地面色强度（这就是最终强度，2026-10-31 起没有第二级乘数了）")]
        public float groundMix = 1f;

        [Header("地面起伏（一格一色的前提下让相邻格微微不同）")]
        [Tooltip("偏暖色的第二地面色：低频噪声高起来的地方往这个色偏。苔原做成「绿底里掺点结块苔藓」就靠它")]
        public Color groundWarm = new Color(0.620f, 0.650f, 0.330f, 1f);

        [Range(0f, 1f)]
        [Tooltip("0 = 严格一种色（现在是这个）。\n" +
                 "0.5 = 相邻格明暗差 ±4%、约三成的格偏暖色 —— 一格一色、边界清楚，但整片不会像刷了油漆。\n" +
                 "★ 只影响「每格取哪个色」，不影响格内平涂，所以六边形格缝和块面感都还在")]
        public float groundNoise = 0f;

        [Header("树（1 = 保持现状）")]
        [Tooltip("树密度倍率：1 = 现在这版，0 = 这格不长树，2 = 加一倍")]
        public float treeDensity = 1f;

        [Tooltip("树高倍率")]
        public float treeHeight = 1f;

        [Tooltip("树冠宽窄倍率：1 = 现在这版针叶；0.6 = 细高（雪松/柏）；0.25 = 极细（白桦）")]
        public float treeCrown = 1f;

        [Header("树形")]
        [Tooltip("0 = 针叶塔：三层厚伞、连成实心塔（雪松/云杉那种轮廓）；" +
                 "1 = 落叶松：六层薄伞、层间留缝透光，秋黄时能看见后面的雪地")]
        public int treeShape = 0;

        [Header("树冠配色")]
        [Tooltip("勾上 = 这条群落的树冠改用下面的 treeColor（落叶松改金黄就靠它）。" +
                 "不勾则和所有群落共用同一套深墨绿针叶")]
        public bool useTreeColor = false;

        [Range(0f, 1f)]
        [Tooltip("派色比例：1 = 这片林子的树全染成 treeColor（会像一整块纯色块）；" +
                 "0.6 = 只有六成染，其余保持针叶墨绿 —— 真实的落叶松林是混交林，掺绿才像林子")]
        public float treeColorMix = 0.60f;

        [Tooltip("树冠受光色（最亮那一层）。暗面和最深处由代码按同一套明暗梯度算出来，" +
                 "所以填一个亮金就行，深压不会变回绿色")]
        public Color treeColor = new Color(0.86f, 0.66f, 0.20f, 1f);

        [Header("地块")]
        [Tooltip("小块合并：这条群落如果碎成小于 N 格的小片，就整片并给邻居里最多的那个群落。0 = 不合并。" +
                 "落叶松设 10 是因为默认温度带会被切成 46 片、平均 6.9 格 —— 小片在画面里就是「洒了点黄」")]
        public int minBlobCells = 0;

        [Tooltip("积雪覆盖率：每一格独立掷骰子，这么大概率被雪盖住（0 = 一点雪都不留，1 = 每格都盖）。\n" +
                 "「地热温泉」必须填 0（地热是烫的，物理上不可能积雪）；冻沼/碎石坡这类少盖一点能露出底色。\n" +
                 "★ 2026-10-31 起是【整格抽签】：相邻格互不影响 ⇒ 白格和底色格交织（用户要的就是这个）；\n" +
                 "   坡度判定仍然管（陡崖照样挂不住雪），水岸亮边不受影响。")]
        [Range(0f, 1f)]
        public float snowCover = 1f;

        [Tooltip("被雪盖住的那部分格子里，有多大比例是【整格白】（贴到格边）而不是格心小雪圆片。\n" +
                 "0 = 全是圆片（森林/冰川那种雪粒撒在地上的观感）；\n" +
                 "1 = 全部贴满整格（苔原要的就是这个：白格和灰绿格一半一半地交织）。")]
        [Range(0f, 1f)]
        public float snowFull = 0f;

        [Header("地热")]
        [Tooltip("这条群落的格子上要不要冒热气（0 = 不冒）。填 1 = 每格一股气柱；" +
                 "实际冒不冒还乘 PcgSettings.steamChance 的概率。只有地热温泉该填 1")]
        public int steamPerCell = 0;

        [Tooltip("地热强度下限 0~1（0 = 不看地热）。温泉填 0.55 —— 泉不是温度积出来的，是地热 + 有水")]
        public float minGeo = 0f;

        [Tooltip("到水面最大格数（99 = 不限）。温泉填 2 —— 「有热又刚好有水」，这是因果链的后半截")]
        public int maxWaterDist = 99;
    }

    /// <summary>
    /// 群落（biome）系统的全部旋钮。和 PcgClimate.asset 同一个套路：
    /// 算法本体在 `Core/PcgBiome.cs`，改一个数只要在 Inspector 里改完点「清除地图 → 生成地图」。
    ///
    /// 范式：温度（海拔 + 气候噪声）× 湿度（moi）× 森林（frst）三轴 + terr 硬门槛；
    /// 10 种自然群落按优先级逐条试；生成后做几轮多数票平滑，防止 1 格碎斑。
    ///
    /// ★ 下面所有门槛都是拿 `map_winter16.json` 的**实测分位数**定的，不是拍的：
    ///   整块图温度 −29.5~+4.0℃（中位 −12.7）；分地形看，山 −24~−8、雪原 −26~−12、
    ///   平原 −17~−8、森林 −12~0。四档林按森林格自己的 25/50/75 分位（−9.9 / −7.9 / −5.3）切开，
    ///   所以每档大约各占 1/4 的林子，而不是被某一条吃光。
    /// </summary>
    [CreateAssetMenu(fileName = "PcgBiome", menuName = "Snowrail/地图 PCG 群落")]
    public sealed class PcgBiomeSettings : ScriptableObject
    {
        [Header("总开关")]
        [Tooltip("勾上 = 生成地图时按下面规则算群落。关掉 = 每格都是未定（-1）")]
        public bool applyOnLoad = true;

        [Header("平滑（防 1 格碎斑）")]
        [Range(0, 4)]
        [Tooltip("多数票平滑轮数。0 = 不平滑；2 轮足够吃掉大部分单格噪点")]
        public int smoothPasses = 2;

        [Range(0.5f, 1f)]
        [Tooltip("六边形有 6 个邻居：同群落占比 ≥ 这个值才改这格（0.6 ≈ 4/6）")]
        public float smoothVote = 0.6f;

        [Header("群落规则（按优先级判定）")]
        [Tooltip("10 条自然群落。点菜单 Tools/Snowrail/地图 PCG/群落：新建或定位 PcgBiome.asset 会带好默认表")]
        public BiomeRule[] rules = new BiomeRule[0];

        public int Count { get { return rules == null ? 0 : rules.Length; } }

        /// <summary>按编号取规则（编号就是 rules 的下标；-1 或越界返回 null）</summary>
        public BiomeRule RuleOf(int biome)
        {
            if (rules == null || biome < 0 || biome >= rules.Length) return null;
            return rules[biome];
        }

        /// <summary>编号 → 显示名（没定出来时给「未定」）</summary>
        public string NameOf(int biome)
        {
            BiomeRule r = RuleOf(biome);
            return r != null ? r.name : "未定";
        }

        /// <summary>新建一份带 10 条默认群落的设置（编辑器里由菜单落成 .asset）。</summary>
        public static PcgBiomeSettings CreateDefault()
        {
            var s = CreateInstance<PcgBiomeSettings>();
            s.rules = new[]
            {
                // ---------- 1 地热温泉：只有被 PcgClimate.hotSpots 加温到 4℃ 以上的暖格才命中 ----------
                //   64×64 图：全图最高 +4.0℃，门槛 1℃ 就够（= 地热点缀的量级）。
                //   ★ 2026-10-30 换 128×128 大图后整体暖了 3~4℃（温度中位 −12.7 → −9.3），
                //     门槛 1℃ 会圈出 1267 格（8.8%，左边一整块都红），所以抬到 4℃ ⇒ 回归 305 格 / 2.1%。
                //     若哪天退回 64×64，这里要填回 1。
                new BiomeRule
                {
                    name = "地热温泉", priority = 100,
                    terrainMask = new[] { 0, 1, 2, 3 },
                    // 温度不再是门槛：只要地热够强、离水够近，冷的地方一样能冒泉
                    temperature = new Vector2(-60f, 60f), moisture = new Vector2(0f, 1f),
                    altitude = new Vector2(0f, 1f), maxSlope = 1.20f,
                    minGeo = 0.55f, maxWaterDist = 2,
                    groundColor = new Color(0.360f, 0.500f, 0.450f, 1f), groundMix = 1f,
                    treeDensity = 0f, treeHeight = 0.90f, treeCrown = 1.05f,
                    snowCover = 0f,   // 地热是烫的：一格雪都不该有，否则用户只能看到"被雪盖住的温泉"
                    steamPerCell = 1, // 往上冒白汽 —— 光靠地面色认不出来（2026-10-30 用户：「以为是普通水潭」）
                },
                // ---------- 2 冰川/冰原：最冷的那批（雪原 p25 = −20.9，山 p25 = −19.1） ----------
                new BiomeRule
                {
                    name = "冰川冰原", priority = 90,
                    terrainMask = new[] { 0, 1 },
                    temperature = new Vector2(-60f, -20f), moisture = new Vector2(0f, 1f),
                    altitude = new Vector2(0.55f, 1f),
                    groundColor = new Color(0.851f, 0.906f, 0.933f, 1f), groundMix = 1f,
                    snowCover = 0.85f,   // 冰川本来就该白，留一成多缝露出冰蓝
                    treeDensity = 0.02f, treeHeight = 1f, treeCrown = 1f,
                },
                // ---------- 3 碎石坡：★只吃陡壁 ----------
                //   ★ 2026-11-05 换 256×64（RELIEF 24→55）后坡度回到 64×64 图那个量级
                //     （全图 rough p50 0.88 / p75 1.54 / p90 2.49），minSlope 1.00 会命中
                //     2157 格（14%）—— 到处都是碎石坡。改回 2.00（≈ p75~p80），
                //     只吃真正的陡壁。**这张图的坡度是配 RELIEF 55 的，改 RELIEF 要一起改这里。**
                //   优先级压在雪脊之上：陡壁露岩是这个画风里最重要的结构，不能被雪脊先吃掉
                new BiomeRule
                {
                    name = "碎石坡", priority = 85,
                    terrainMask = new[] { 0, 1, 2 },
                    temperature = new Vector2(-60f, -4f), moisture = new Vector2(0f, 0.55f),
                    altitude = new Vector2(0.25f, 1f), minSlope = 2.00f,
                    groundColor = new Color(0.659f, 0.682f, 0.698f, 1f), groundMix = 1f,
                    treeDensity = 0.20f, treeHeight = 0.85f, treeCrown = 1f,
                    snowCover = 0.45f,   // 碎石坡本来就该露岩：少盖一半雪
                },
                // ---------- 4 风吹雪脊：高处、缓脊、比冰川暖一点（雪原 −20 ~ −14） ----------
                new BiomeRule
                {
                    name = "风吹雪脊", priority = 80,
                    terrainMask = new[] { 0, 1 },
                    temperature = new Vector2(-60f, -14f), moisture = new Vector2(0f, 1f),
                    altitude = new Vector2(0.55f, 1f), maxSlope = 2.00f,
                    groundColor = new Color(0.929f, 0.953f, 0.965f, 1f), groundMix = 0.8f,
                    snowCover = 0.70f,   // 风脊是雪被吹走的地方：露出三条缝的地面
                    treeDensity = 0.10f, treeHeight = 0.95f, treeCrown = 1f,
                },
                // ---------- 5~8 四种林：按森林格自己的 25/50/75 分位（−9.97 / −7.96 / −5.30）切四段 ----------
                //   ⇒ 每档约各占林子 1/4，从冷到暖排成垂直带谱；树形靠 treeCrown 拉开宽高比
                new BiomeRule
                {
                    name = "雪松林", priority = 60,
                    terrainMask = new[] { 3 },
                    temperature = new Vector2(-60f, -9.9f), moisture = new Vector2(0f, 1f),
                    groundColor = new Color(0.118f, 0.227f, 0.196f, 1f), groundMix = 1f,
                    snowCover = 0f,   // 林下不铺雪：雪会盖住树根、把整片林子刷白，树叶自己带雪就够
                    treeDensity = 1.25f, treeHeight = 1.12f, treeCrown = 0.72f,
                    // 小块合并：四档林是按等温线切的，而等温线本身是锯齿 ⇒ 每档都被切成几十片，
                    //   同一片山头四种绿互相穿插 = 用户说的「杂林」。小于阈值的整片并给邻居。
                    //   8 是实测折中：雪松林 315 格 / 43 片 → 约 203 格 / 10 来片，森林不至于被吃空。
                    minBlobCells = 8,
                },
                new BiomeRule
                {
                    name = "落叶松林", priority = 55,
                    terrainMask = new[] { 3 },
                    // 2026-10-29 实测：温度带从 −7.9 抬到 −6.6，落叶松从 316 格/46 片 变成 475 格/43 片，
                    //   最大片从 50 格涨到 102 格 —— 金黄要成"林"，先得让它连成大片（用户："排布差点意思"）。
                    //   再抬到 −6.0 会把白桦挤到只剩 1.3%，所以停在这里（白桦仍有 3.3%）。
                    temperature = new Vector2(-9.9f, -6.6f), moisture = new Vector2(0f, 1f),
                    // 地面从林下苔藓墨绿改成暗橄榄褐：金黄要"有根"，否则黄树插在墨绿地上像霓虹灯
                    groundColor = new Color(0.245f, 0.268f, 0.180f, 1f), groundMix = 1f,
                    snowCover = 0f,   // ★ 金黄落叶松「看不见」的真因就是这里原本是 1：雪把整个林下刷白
                    // 换独立树形（2026-10-30 用户：「可能需要另一套模型，想精益求精」）：
                    //   treeShape = 1 是六层薄伞、层间透光，轮廓和雪松的三层厚塔天生不同，
                    //   所以 crown 不用再硬拉宽，回到 1.0 就够。
                    treeDensity = 1.05f, treeHeight = 1.10f, treeCrown = 1.00f, treeShape = 1,
                    // 落叶松（Larix）秋天整片转金黄 —— 雪原里唯一的暖色带，也是这张图最容易被记住的地方。
                    // 混交（treeColorMix 0.75）+ 每棵秋色深浅不一，才不会像统一刷上去的色块。
                    // 2026-10-30 用户「没看到黄色树林」的实测归因：不是没生效，是树冠被密林压暗成了泥巴褐
                    //   （原来 Deep=×0.36 且权重 0.55）。修法是 CrownPalette.accent：有色树种压暗权重降到 0.22、Deep 提到 ×0.52。
                    useTreeColor = true, treeColorMix = 0.75f,
                    treeColor = new Color(0.93f, 0.70f, 0.20f, 1f),
                    // 小块合并：默认温度带会把落叶松切成几十片，小于 12 格的整片并给邻居
                    minBlobCells = 12,
                },
                new BiomeRule
                {
                    name = "白桦林", priority = 50,
                    terrainMask = new[] { 3 },
                    // 下界跟着落叶松的上界走（−6.6）：否则这一段会被落叶松整段吃掉，白桦一格不剩
                    temperature = new Vector2(-6.6f, -5.3f), moisture = new Vector2(0f, 1f),
                    groundColor = new Color(0.298f, 0.420f, 0.345f, 1f), groundMix = 1f,
                    snowCover = 0f,   // 林下不铺雪
                    treeDensity = 0.85f, treeHeight = 1.00f, treeCrown = 0.45f,
                    // 白桦故意不合并：一共才 65 格、散成 15 片，它本来就该是"绿海里几点发白的树"，
                    //   合并掉就彻底没了。留着当点缀，林线交界处也自然带一点杂 —— 就是用户要的「交接带」。
                    minBlobCells = 0,
                },
                new BiomeRule
                {
                    name = "阔叶枫林", priority = 45,
                    terrainMask = new[] { 3 },
                    temperature = new Vector2(-5.3f, 60f), moisture = new Vector2(0f, 1f),
                    groundColor = new Color(0.231f, 0.361f, 0.243f, 1f), groundMix = 1f,
                    snowCover = 0f,   // 林下不铺雪
                    treeDensity = 1.00f, treeHeight = 0.95f, treeCrown = 1.00f,
                    minBlobCells = 10,
                },
                // ---------- 9 冻沼/泥炭：★平原是「高处台地」（海拔 p5 就已 0.49），所以不卡海拔 ----------
                //   改卡：比平原中位更湿（p75 ≈ 0.45）+ 不陡 + 冷
                new BiomeRule
                {
                    // 2026-10-30：平地块现在也长树了 ⇒ 低洼湿地全被归成 terr=3（森林），
                    //   而四档林覆盖面从 −60℃ 到 +60℃ 全包 ⇒ priority 30 的冻沼一格都轮不到。
                    //   修法两条一起上：terrainMask 加 3（森林地形里也认湿地）、priority 提到 70
                    //   （先于四档林判定 —— 湿的林就该是泥炭沼泽，真实北方森林里就是这样）。
                    name = "冻沼泥炭", priority = 70,
                    terrainMask = new[] { 2, 3 },
                    temperature = new Vector2(-60f, -4f), moisture = new Vector2(0.44f, 1f),
                    maxSlope = 1.00f,
                    groundColor = new Color(0.435f, 0.400f, 0.349f, 1f), groundMix = 1f,
                    treeDensity = 0.45f, treeHeight = 0.85f, treeCrown = 0.80f,
                    snowCover = 0.40f,   // 冻沼是半化开的泥炭地：留出大片深褐底色才认得出
                },
                // ---------- 10 冻土苔原：兜底，不设任何门槛（雪国基底就是它） ----------
                new BiomeRule
                {
                    name = "冻土苔原", priority = 0,
                    terrainMask = new int[0],
                    // 地面色 2026-10-30 改：原来 (0.776,0.816,0.780)->#C6D0C7 饱和度只有 0.05，
                    // 淡到跟雪分不开，用户报「雪把苔原盖住了」有一半是这个原因。
                    // 现在 = 暖灰绿 #97A88C（饱和 0.167）：跟雪差明度、跟墨绿森林差色相、跟冻沼泥炭差「绿 vs 褐」。
                    // 偏暖色 #B4A154 = 结块的苔藓；用低频噪声让约三成的格偏过去，一格一色、边界仍然清楚。
                    groundColor = new Color(0.592f, 0.659f, 0.549f, 1f), groundMix = 1f,
                    snowCover = 0.55f,    // ★ 用户 2026-10-31：苔原上一格雪有五成概率被覆盖，剩下不覆盖
                    snowFull = 1f,       // ★ 而且抽中就是【整格白】，不是小雪片 —— 白格和灰绿格交织
                    groundWarm = new Color(0.706f, 0.631f, 0.329f, 1f), groundNoise = 1f,
                    treeDensity = 0.70f, treeHeight = 1f, treeCrown = 1f,
                },
            };
            return s;
        }
    }
}
