// =============================================================================
//  ExpeditionTerrainRules.cs —— 外出探险地图 · 约束地形生成规则（纯数据）
//  归属：Scripts/Exploration/（和 ExpeditionNodeField / ExpeditionTerrainField 一样不碰引擎）
//
//  为什么单独拆成一个文件：
//    ① 规则 = **数据**，不是散落在生成器里的魔法数字。改手感只改这里，或者改 Inspector；
//    ② 纯 C#（不 using UnityEngine）⇒ 可以离线编译、跑 200 个种子逐条断言；
//    ③ 每条规则都在 Docs/探险地形生成规则.md 里有对应的编号（R01…R10），
//       校验器 ExpeditionTerrainValidator 报错时直接报编号，方便对照文档。
//
//  ★ 单位：世界单位（米）。地图宽 25.46 × 长 16.26（36×23 的一半面积），以**地图板中心**为原点。
//    生成器把本地坐标转成世界坐标时统一加 MapCenterZ（见 ExpeditionPCGGenerator）。
// =============================================================================
using System;

namespace Snowrail.Exploration
{
    /// <summary>规则编号（校验器报错时带编号，和文档一一对应）。</summary>
    public static class ExpeditionRuleId
    {
        public const string MapFrame = "R01";      // 地图/纸边/坐标系
        public const string NodeStand = "R02";     // 节点可站立、节点间距
        public const string Distribution = "R03";  // 地形占比 / 斑块
        public const string Visual = "R04";        // 视觉对比 / 过渡
        public const string Vegetation = "R05";    // 树
        public const string Props = "R06";         // 石 / 小屋
        public const string Links = "R07";         // 连线走廊
        public const string Markers = "R08";       // 节点标记
        public const string Seed = "R09";          // 种子 / 上下文
        public const string Robustness = "R10";    // 重试 / 降级
        public const string Features = "R11";      // 山 / 湖
        public const string Contours = "R12";      // 等高线
        public const string Landmarks = "R13";     // 节点地标占位（令牌 / POI / 名牌）
    }

    /// <summary>不依赖 UnityEngine 的 RGB 颜色（规则里只描述颜色，不直接建材质）。</summary>
    [Serializable]
    public struct ExpeditionRgb
    {
        public float R;
        public float G;
        public float B;

        public ExpeditionRgb(float r, float g, float b) { R = r; G = g; B = b; }
    }

    // =========================================================================
    //  R01 / R02 —— 地图框架与节点布局
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionNodeRules
    {
        public ExpeditionNodeRules Clone() => (ExpeditionNodeRules)MemberwiseClone();
        /// <summary>纸面尺寸（世界单位），必须和场景里的地图板一致。</summary>
        // ★ 横版全景（2026-10-24；2026-11-09 先放大 2 倍、再缩为一半面积）：长边 = X 25.46，短边 = Z 16.26
        public float MapWidth = 25.46f;
        public float MapLength = 16.26f;
        /// <summary>地图板中心的 Z（场景里 MapPlate_Parchment 在 z=-1.6）。</summary>
        public float MapCenterZ = -1.6f;

        /// <summary>
        /// 层数（含起点、终点两层）。
        /// ★ 2026-11-17 用户要求「节点稀疏、每个地图大概只分配 3-4 层」：默认 4 层；
        ///   沙盘上下文装不下时 ExpeditionContextNodes 会压到 3 层（下限 3 由它保证）。
        /// </summary>
        public int Layers = 4;
        public int MinPerLayer = 3;
        public int MaxPerLayer = 4;
        /// <summary>每层 z 的随机抖动；抖太大相邻层会挤到一起，站台圆就打架了。</summary>
        public float LayerJitterZ = 0.2f;
        /// <summary>相邻层「第二条连边」的保留概率（0=只留保证连通的第一条，1=全连）。</summary>
        public float LinkChance = 0.65f;

        /// <summary>同一层内两颗节点最小间距。</summary>
        public float SameLayerSpacing = 2.0f;
        /// <summary>任意两颗节点（跨层也算）最小间距。</summary>
        public float AnyNodeSpacing = 2.0f;

        /// <summary>节点距纸边的安全距离。</summary>
        public float EdgeMarginX = 3.2f;
        public float EdgeMarginZ = 2.4f;

        /// <summary>节点的「站台」半径：这个圆里必须 100% 是节点自己的 biome。</summary>
        public float StandRadius = 0.8f;
        /// <summary>节点周围不放道具的半径（比站台略大，留出可读空白）。</summary>
        public float PropClearRadius = 1.0f;
        /// <summary>起点/终点营地空地半径（这片区域必须是雪原）。</summary>
        public float StartClearingRadius = 1.9f;
        public float GoalClearingRadius = 1.8f;
    }

    // =========================================================================
    //  R03 / R04 —— 地形分布与视觉
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionBiomeRules
    {
        public ExpeditionBiomeRules Clone() => (ExpeditionBiomeRules)MemberwiseClone();
        /// <summary>林地面积占比目标。</summary>
        public float TargetForestShare = 0.36f;
        /// <summary>硬约束区间：林地占比必须落在这里面。</summary>
        public float MinForestShare = 0.30f;
        public float MaxForestShare = 0.46f;

        /// <summary>单块斑块至少占地图的比例（至少约 4 平方单位；再小就并进对面）。</summary>
        public float MinPatchShare = 0.004f;
        /// <summary>小于这个比例的碎点/碎斑直接抹掉。</summary>
        public float MinSpeckShare = 0.004f;
        /// <summary>每种 biome 最多几块（超过就合并最小的）。</summary>
        public int MaxPatchesPerBiome = 4;

        /// <summary>距纸边这么宽的一圈必须是雪原（雪 → 纸的过渡带）。</summary>
        public float EdgeSnowBand = 0.8f;
        /// <summary>节点周围强制铺成自己 biome 的半径（保证站台不被边界切）。</summary>
        public float StampRadius = 1.15f;

        /// <summary>
        /// 林带偏置：把林地往地图中段拉，形成一条横向林线。
        /// 不平铺在地图边缘，玩家的行进路线才有“穿过林子”的段落。
        /// </summary>
        public float ForestBeltCenterZ = 0.6f;
        public float ForestBeltSigmaZ = 3.2f;
        public float ForestBeltWeight = 0.40f;

        /// <summary>边界噪声的频率与振幅（越大边界越碎/越弯）。</summary>
        public float WarpScale = 0.16f;
        public float WarpAmplitude = 2.4f;
        public int NoiseOctaves = 3;
        /// <summary>多数投票平滑轮数（去锯齿，让同种地形连成片）。</summary>
        public int SmoothPasses = 2;

        /// <summary>起点/终点的 biome（语义锚点：营地与风口都是雪原）。</summary>
        public ExpeditionBiome StartBiome = ExpeditionBiome.Snow;
        public ExpeditionBiome GoalBiome = ExpeditionBiome.Snow;
    }

    // =========================================================================
    //  R05 / R06 —— 植被、岩石、小屋
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionPropRules
    {
        public ExpeditionPropRules Clone() => (ExpeditionPropRules)MemberwiseClone();
        /// <summary>树（含丛）密度：每 100 平方单位多少棵。</summary>
        public float TreeDensityPer100 = 400f;
        public int MinTrees = 70;
        public int MaxTrees = 800;

        // ★ 树缩小（原来 1.7–2.6 占地图长边 9–14%，概念图约 3.5%）：“林”靠数量，不靠单棵体积
        // ★ 2026-10-25：单棵树不再是主体（0.62–0.95），森林靠密集树丛堆成
        public float TreeHeightMin = 0.62f;
        public float TreeHeightMax = 0.95f;
        public float ClusterHeightMin = 0.95f;
        public float ClusterHeightMax = 1.25f;

        /// <summary>一簇几棵、簇半径、簇心间距。</summary>
        public int ClusterMin = 2;
        public int ClusterMax = 6;
        public float ClusterRadiusMin = 0.45f;
        public float ClusterRadiusMax = 0.85f;
        public float ClusterCenterSpacing = 0.80f;
        /// <summary>多大比例的簇用「树丛」整图（一张图顶 2~3 棵，省 draw call）。</summary>
        public float ClusterSpriteShare = 0.75f;
        /// <summary>一个簇心最多叠几片树丛图（叠太多会糊成一片黑）。</summary>
        public int ClusterMaxPerCenter = 2;
        /// <summary>林缘处的树丛高度（比林心矮一点，远处自然收缩）。</summary>
        public float ClusterRimHeightMin = 0.88f;
        public float ClusterRimHeightMax = 1.12f;

        // ★ 2026-10-26 第四轮：按「离林缘多远」分林心 / 林缘两层
        /// <summary>距林缘多远算林心（≥ 这个值用密林图 + 宽冠松）。</summary>
        public float TreeCoreDepth = 1.15f;
        /// <summary>树根距林缘的额外随机量：每棵树 0.12–0.28，树线才会毛糙。</summary>
        public float TreeEdgeMarginJitter = 0.16f;
        /// <summary>林缘密度渐变宽度：0.35 → 1.0 的过渡距离。</summary>
        public float TreeEdgeDensityRamp = 1.6f;
        /// <summary>贴着林缘处的相对密度（1 = 不衰减）。</summary>
        public float TreeEdgeDensityMin = 0.35f;

        /// <summary>树与树的最小间距；树根距林地边界的最小距离（不骑边界）。</summary>
        public float TreeSpacing = 0.06f;   // 允许树冠重叠，堆成林块
        /// <summary>树对节点/连线的清空半径折算；完整树冠占位不能进入可通行路径。</summary>
        public float TreeClearanceScale = 1f;
        public float ForestEdgeMargin = 0.12f;

        /// <summary>岩石密度与尺寸。</summary>
        public float RockDensityPer100 = 6f;
        public int MinRocks = 12;
        public int MaxRocks = 24;
        public float RockHeightMin = 0.55f;
        public float RockHeightMax = 0.95f;
        public float RockSpacing = 0.7f;

        // ★ 2026-10-26 第四轮：岩石只出现在「地貌交界」，而且成组
        /// <summary>岩石锚点权重：林缘 / 山脚 / 湖岸（三者会归一化）。</summary>
        public float RockAnchorForestShare = 0.45f;
        public float RockAnchorMountainShare = 0.30f;
        public float RockAnchorLakeShare = 0.25f;
        /// <summary>雪地到林缘的最大距离（林缘锚点）。</summary>
        public float RockForestRange = 1.7f;
        /// <summary>到山体/湖泊格子的距离区间（山脚 / 湖岸锚点）。</summary>
        public float RockMountainRangeMin = 0.25f;
        public float RockMountainRangeMax = 0.80f;
        public float RockLakeRangeMin = 0.18f;
        public float RockLakeRangeMax = 0.55f;
        /// <summary>一组几块、组内散开半径。</summary>
        public int RockGroupMin = 1;
        public int RockGroupMax = 3;
        public float RockGroupRadius = 0.55f;
        /// <summary>组里的小石头高度（比主石矮，读起来是「碎块」）。</summary>
        public float RockSmallHeightMin = 0.42f;
        public float RockSmallHeightMax = 0.62f;
        /// <summary>水彩大石（Rock_B）墨迹更宽，单独一套高度区间，避免过大。</summary>
        public float RockBHeightMin = 0.50f;
        public float RockBHeightMax = 0.78f;

        /// <summary>小屋：唯一，落在起点附近的雪地空地上。</summary>
        public float CabinHeight = 1.55f;
        public float CabinMinDistFromStart = 2.0f;
        public float CabinMaxDistFromStart = 4.2f;
        public float CabinClearRadius = 1.25f;
        /// <summary>小屋偏好贴着林缘（背风、有柴）；这段区间之外会扣分。</summary>
        public float CabinForestEdgeMin = 0.45f;
        public float CabinForestEdgeMax = 1.60f;

        /// <summary>道具贴图底边距纸边的最小距离。</summary>
        public float BorderInset = 0.55f;
        /// <summary>节点连线两侧的走廊半宽：里面不放道具。</summary>
        public float LinkCorridorHalfWidth = 0.20f;   // 2026-10-25：密林允许贴近连线
    }

    // =========================================================================
    //  R11 —— 山体 / 湖泊（地形特征，装饰层；节点仍是唯一通路）
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionFeatureRules
    {
        public ExpeditionFeatureRules Clone() => (ExpeditionFeatureRules)MemberwiseClone();
        /// <summary>山体数量与单块面积（占地图比例）。</summary>
        public int MountainMinCount = 1;
        public int MountainMaxCount = 2;
        public float MountainAreaMin = 0.06f;
        public float MountainAreaMax = 0.22f;
        public float MountainRadiusMin = 1.7f;
        public float MountainRadiusMax = 2.5f;
        public float MountainAspectMin = 0.55f;
        public float MountainAspectMax = 0.85f;
        public float MountainHeightBoost = 0.85f;

        /// <summary>湖泊数量与单块面积。</summary>
        public int LakeMinCount = 1;
        public int LakeMaxCount = 2;
        public float LakeAreaMin = 0.02f;
        public float LakeAreaMax = 0.10f;
        public float LakeRadiusMin = 0.9f;
        public float LakeRadiusMax = 1.7f;
        public float LakeAspectMin = 0.50f;
        public float LakeAspectMax = 0.80f;

        /// <summary>特征离节点站台的最小额外距离；太近会盖住节点。</summary>
        public float NodeClearance = 0.45f;
        /// <summary>特征之间允许的最小间隙。</summary>
        public float FeatureSpacing = 0.45f;
        /// <summary>离纸边的最小距离。</summary>
        public float BorderInset = 1.0f;

        /// <summary>湖面高度与山体抬升（归一化高度）。</summary>
        public float WaterLevel = 0.16f;
        public float MountainBaseHeight = 0.18f;

        /// <summary>湖/山的视觉锚点：贴图高度与贴图数量上限。</summary>
        public float MountainSpriteHeight = 2.2f;
        public float LakeSpriteHeight = 1.6f;
        public int MaxFeatureSprites = 6;

        // ★ 2026-10-26 第四轮：贴图按**墨迹**摆，尺寸由椭圆反推
        /// <summary>精灵墨迹宽 = 2 × RadiusX × 这个系数（再把墨迹换算成 quad 高）。</summary>
        public float FeatureSpriteFit = 1.02f;
        /// <summary>山脚锚在椭圆南缘的哪个位置（1 = 正南缘）。</summary>
        public float MountainFootZScale = 0.90f;
        /// <summary>
        /// 湖泊贴图墨迹宽 = 2 × RadiusX × 这个系数。
        /// 略小于 1：湖的椭圆带 ±20% 角度摆动，贴图按 1.0 倍做会比窄的那几侧鼓出来，
        /// 树/石头就会「站在冰面上」（0.92 让贴图整体收在格子范围内）。
        /// </summary>
        public float LakeSizeFit = 0.92f;

        /// <summary>小雪堆 / 雪痕：抬高度场 + 烘焙时画轮廓，让雪原不空。</summary>
        public int DriftMinCount = 24;
        public int DriftMaxCount = 32;
        public float DriftRadiusMin = 0.22f;
        public float DriftRadiusMax = 0.55f;
        public float DriftAspectMin = 0.45f;
        public float DriftAspectMax = 0.80f;
        public float DriftHeightMin = 0.07f;
        public float DriftHeightMax = 0.13f;
        public float DriftSpacing = 0.65f;
        public float DriftNodeClear = 0.55f;
        public float DriftLinkClear = 0.50f;

        // ★ 2026-10-26 第四轮：雪堆只堆在会积雪的地方（林缘 / 山脚），开阔雪原少量
        /// <summary>雪堆到林缘的最大距离（主要锚点）。</summary>
        public float DriftForestRangeMax = 0.85f;
        /// <summary>雪堆到山体的距离区间（第二锚点）。</summary>
        public float DriftMountainRangeMin = 0.10f;
        public float DriftMountainRangeMax = 1.20f;
        /// <summary>不在任何交界、纯开阔雪原的雪堆比例（只用「山脊线」那张淡图）。</summary>
        public float DriftOpenSnowShare = 0.10f;
        /// <summary>雪堆精灵的 quad 高区间（按墨迹宽 = 2×RadiusX×DriftSpriteSize 反推后夹在这里）。</summary>
        public float DriftSpriteHeightMin = 0.42f;
        public float DriftSpriteHeightMax = 0.85f;
        public float DriftSpriteSize = 1.25f;
    }

    // =========================================================================
    //  R07 —— 节点连线（墨线虚线）
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionLinkRules
    {
        public ExpeditionLinkRules Clone() => (ExpeditionLinkRules)MemberwiseClone();
        public float HalfWidth = 0.028f;
        public float DashLength = 0.26f;
        public float GapLength = 0.20f;
        /// <summary>线端缩进节点标记的半径，避免线穿过标记。</summary>
        public float EndTrim = 0.55f;
    }

    // =========================================================================
    //  R04 —— 地形烘焙（贴图叠加层）
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionBakeRules
    {
        public ExpeditionBakeRules Clone() => (ExpeditionBakeRules)MemberwiseClone();
        /// <summary>biome 网格分辨率（俯视投影前的格子数）。</summary>
        public int GridResX = 424;
        public int GridResY = 272;
        /// <summary>烘焙出来的叠加层贴图尺寸（会被拉满整块板）。</summary>
        // ★ 2026-10-25：800×512 在 16:9 一屏下只有 1.9 屏幕像素/纹素，滚轮放大后发糊；
        //   拉到 2048×1312（≈114 纹素/单位），配合 3.2 倍最小缩放才够清晰。
        public int BakeWidth = 2048;
        public int BakeHeight = 1312;

        /// <summary>地形距纸边的内缩（纸边留白）。</summary>
        public float Inset = 0.45f;
        /// <summary>雪/林过渡带宽度（世界单位，烘焙时换算成像素模糊核）。</summary>
        public float TransitionWidth = 0.15f;
        /// <summary>地面贴图平铺次数（越大纹理越细）。</summary>
        public float Tiling = 2.6f;

        /// <summary>两种地面压在纸上的不透明度：林地透一点纸纹，雪地更实。</summary>
        public float SnowAlpha = 0.90f;
        public float ForestAlpha = 0.86f;

        /// <summary>林地颜色向这个目标色混合，压掉纯黑、贴近木刻版的橄榄绿。</summary>
        public ExpeditionRgb ForestTint = new ExpeditionRgb(0.30f, 0.36f, 0.29f);
        public float ForestTintMix = 0.40f;

        /// <summary>林地边界的一道淡墨线（手绘感）：Alpha 与带宽（掩膜单位，0.14 ≈ 3px）。</summary>
        public float EdgeInkAlpha = 0.60f;
        public float EdgeInkBand = 0.20f;

        /// <summary>山体/湖面底色与不透明度。</summary>
        public ExpeditionRgb MountainColor = new ExpeditionRgb(0.46f, 0.51f, 0.55f);
        public float MountainAlpha = 0.45f;
        public ExpeditionRgb WaterColor = new ExpeditionRgb(0.56f, 0.66f, 0.72f);
        public float WaterAlpha = 0.85f;

        /// <summary>等高线：0 = 关闭（2026-10-24 用户要求不画）；>0 恢复。高度间隔、指数线频率、线宽。</summary>
        public float ContourInterval = 0.05f;
        public int IndexContourEvery = 5;
        public float ContourAlpha = 0f;
        public float ContourMountainAlpha = 0f;
        public float ContourWidthPixels = 1.2f;
        public float ShoreInkAlpha = 0.42f;
        /// <summary>雪堆轮廓/迎风面高光。</summary>
        public float DriftOutlineAlpha = 0.20f;
        public float DriftHighlightAlpha = 0.30f;
    }

    // =========================================================================
    //  R09 / R10 —— 种子、重试、健壮性
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionGenerationRules
    {
        public ExpeditionGenerationRules Clone() => (ExpeditionGenerationRules)MemberwiseClone();
        /// <summary>硬约束失败时最多换几个种子重试。</summary>
        public int MaxAttempts = 8;
        /// <summary>上下文派生的盐（同上下文同图，换上下文换图）。</summary>
        public int SeedSalt = 0x5EED5EED;
    }

    // =========================================================================
    //  规则总表
    // =========================================================================
    [Serializable]
    public sealed class ExpeditionTerrainRules
    {
        public ExpeditionNodeRules Node = new ExpeditionNodeRules();
        public ExpeditionBiomeRules Biome = new ExpeditionBiomeRules();
        public ExpeditionPropRules Prop = new ExpeditionPropRules();
        public ExpeditionFeatureRules Feature = new ExpeditionFeatureRules();
        public ExpeditionLinkRules Link = new ExpeditionLinkRules();
        public ExpeditionBakeRules Bake = new ExpeditionBakeRules();
        public ExpeditionGenerationRules Generation = new ExpeditionGenerationRules();

        /// <summary>浅拷贝一份规则（子对象各自复制，数组共享只读），用于生成降级档位。</summary>
        public ExpeditionTerrainRules Clone()
        {
            var c = (ExpeditionTerrainRules)MemberwiseClone();
            c.Node = Node.Clone();
            c.Biome = Biome.Clone();
            c.Prop = Prop.Clone();
            c.Feature = Feature.Clone();
            c.Link = Link.Clone();
            c.Bake = Bake.Clone();
            c.Generation = Generation.Clone();
            return c;
        }

        /// <summary>默认规则 = 文档里的 v1 数值。</summary>
        public static ExpeditionTerrainRules Default()
        {
            var r = new ExpeditionTerrainRules();
            r.Sanitize();
            return r;
        }

        /// <summary>把互相矛盾/越界的参数拉回安全范围，避免 Inspector 手滑炸掉生成器。</summary>
        public void Sanitize()
        {
            if (Node == null) Node = new ExpeditionNodeRules();
            if (Biome == null) Biome = new ExpeditionBiomeRules();
            if (Prop == null) Prop = new ExpeditionPropRules();
            if (Feature == null) Feature = new ExpeditionFeatureRules();
            if (Link == null) Link = new ExpeditionLinkRules();
            if (Bake == null) Bake = new ExpeditionBakeRules();
            if (Generation == null) Generation = new ExpeditionGenerationRules();

            Node.MapWidth = Clamp(Node.MapWidth, 4f, 80f);
            Node.MapLength = Clamp(Node.MapLength, 4f, 120f);
            Node.Layers = ClampInt(Node.Layers, 3, 40);
            Node.MinPerLayer = ClampInt(Node.MinPerLayer, 1, 8);
            Node.MaxPerLayer = ClampInt(Node.MaxPerLayer, Node.MinPerLayer, 10);
            Node.SameLayerSpacing = Clamp(Node.SameLayerSpacing, 0.5f, Node.MapWidth * 0.5f);
            Node.AnyNodeSpacing = Clamp(Node.AnyNodeSpacing, 0.3f, Node.SameLayerSpacing);
            Node.LinkChance = Clamp(Node.LinkChance, 0f, 1f);
            Node.EdgeMarginX = Clamp(Node.EdgeMarginX, 0f, Node.MapWidth * 0.35f);
            Node.EdgeMarginZ = Clamp(Node.EdgeMarginZ, 0f, Node.MapLength * 0.35f);
            Node.StandRadius = Clamp(Node.StandRadius, 0.2f, 4f);
            Node.PropClearRadius = Clamp(Node.PropClearRadius, Node.StandRadius, 6f);

            Biome.TargetForestShare = Clamp(Biome.TargetForestShare, 0.05f, 0.95f);
            Biome.MinForestShare = Clamp(Biome.MinForestShare, 0.02f, Biome.TargetForestShare);
            Biome.MaxForestShare = Clamp(Biome.MaxForestShare, Biome.TargetForestShare, 0.98f);
            Biome.MinSpeckShare = Clamp(Biome.MinSpeckShare, 0.0f, 0.2f);
            Biome.MinPatchShare = Clamp(Biome.MinPatchShare, Biome.MinSpeckShare, 0.5f);
            Biome.MaxPatchesPerBiome = ClampInt(Biome.MaxPatchesPerBiome, 1, 12);
            Biome.WarpScale = Clamp(Biome.WarpScale, 0.01f, 1.5f);
            Biome.WarpAmplitude = Clamp(Biome.WarpAmplitude, 0f, 12f);
            Biome.NoiseOctaves = ClampInt(Biome.NoiseOctaves, 1, 6);
            Biome.SmoothPasses = ClampInt(Biome.SmoothPasses, 0, 6);

            Prop.TreeDensityPer100 = Clamp(Prop.TreeDensityPer100, 0f, 400f);
            Prop.MinTrees = ClampInt(Prop.MinTrees, 0, 400);
            Prop.MaxTrees = ClampInt(Prop.MaxTrees, Prop.MinTrees, 4000);
            Prop.TreeHeightMin = Clamp(Prop.TreeHeightMin, 0.2f, 8f);
            Prop.TreeHeightMax = Clamp(Prop.TreeHeightMax, Prop.TreeHeightMin, 12f);
            Prop.ClusterMin = ClampInt(Prop.ClusterMin, 1, 12);
            Prop.ClusterMax = ClampInt(Prop.ClusterMax, Prop.ClusterMin, 16);
            Prop.TreeSpacing = Clamp(Prop.TreeSpacing, 0.05f, 3f);
            Prop.TreeClearanceScale = Clamp(Prop.TreeClearanceScale, 0.2f, 1f);
            Prop.ForestEdgeMargin = Clamp(Prop.ForestEdgeMargin, 0f, 3f);
            Prop.LinkCorridorHalfWidth = Clamp(Prop.LinkCorridorHalfWidth, 0f, 3f);
            Prop.BorderInset = Clamp(Prop.BorderInset, 0f, 3f);
            Prop.CabinMinDistFromStart = Clamp(Prop.CabinMinDistFromStart, 0.5f, Node.MapLength);
            Prop.CabinMaxDistFromStart = Clamp(Prop.CabinMaxDistFromStart, Prop.CabinMinDistFromStart, Node.MapLength);

            Prop.ClusterMaxPerCenter = ClampInt(Prop.ClusterMaxPerCenter, 1, 4);
            Prop.ClusterRimHeightMin = Clamp(Prop.ClusterRimHeightMin, 0.2f, 6f);
            Prop.ClusterRimHeightMax = Clamp(Prop.ClusterRimHeightMax, Prop.ClusterRimHeightMin, 8f);
            Prop.TreeCoreDepth = Clamp(Prop.TreeCoreDepth, 0f, 6f);
            Prop.TreeEdgeMarginJitter = Clamp(Prop.TreeEdgeMarginJitter, 0f, 1.5f);
            Prop.TreeEdgeDensityRamp = Clamp(Prop.TreeEdgeDensityRamp, 0.1f, 8f);
            Prop.TreeEdgeDensityMin = Clamp(Prop.TreeEdgeDensityMin, 0f, 1f);
            Prop.RockAnchorForestShare = Clamp(Prop.RockAnchorForestShare, 0f, 4f);
            Prop.RockAnchorMountainShare = Clamp(Prop.RockAnchorMountainShare, 0f, 4f);
            Prop.RockAnchorLakeShare = Clamp(Prop.RockAnchorLakeShare, 0f, 4f);
            Prop.RockForestRange = Clamp(Prop.RockForestRange, 0.1f, 6f);
            Prop.RockMountainRangeMin = Clamp(Prop.RockMountainRangeMin, 0f, 4f);
            Prop.RockMountainRangeMax = Clamp(Prop.RockMountainRangeMax, Prop.RockMountainRangeMin, 5f);
            Prop.RockLakeRangeMin = Clamp(Prop.RockLakeRangeMin, 0f, 4f);
            Prop.RockLakeRangeMax = Clamp(Prop.RockLakeRangeMax, Prop.RockLakeRangeMin, 5f);
            Prop.RockGroupMin = ClampInt(Prop.RockGroupMin, 1, 4);
            Prop.RockGroupMax = ClampInt(Prop.RockGroupMax, Prop.RockGroupMin, 6);
            Prop.RockGroupRadius = Clamp(Prop.RockGroupRadius, 0f, 2f);
            Prop.RockSmallHeightMin = Clamp(Prop.RockSmallHeightMin, 0.1f, 4f);
            Prop.RockSmallHeightMax = Clamp(Prop.RockSmallHeightMax, Prop.RockSmallHeightMin, 6f);
            Prop.RockBHeightMin = Clamp(Prop.RockBHeightMin, 0.1f, 4f);
            Prop.RockBHeightMax = Clamp(Prop.RockBHeightMax, Prop.RockBHeightMin, 6f);
            Prop.CabinForestEdgeMin = Clamp(Prop.CabinForestEdgeMin, 0f, 5f);
            Prop.CabinForestEdgeMax = Clamp(Prop.CabinForestEdgeMax, Prop.CabinForestEdgeMin, 8f);

            Feature.MountainMinCount = ClampInt(Feature.MountainMinCount, 0, 6);
            Feature.MountainMaxCount = ClampInt(Feature.MountainMaxCount, Feature.MountainMinCount, 8);
            Feature.MountainRadiusMin = Clamp(Feature.MountainRadiusMin, 0.3f, 8f);
            Feature.MountainRadiusMax = Clamp(Feature.MountainRadiusMax, Feature.MountainRadiusMin, 12f);
            Feature.LakeMinCount = ClampInt(Feature.LakeMinCount, 0, 6);
            Feature.LakeMaxCount = ClampInt(Feature.LakeMaxCount, Feature.LakeMinCount, 8);
            Feature.LakeRadiusMin = Clamp(Feature.LakeRadiusMin, 0.2f, 6f);
            Feature.LakeRadiusMax = Clamp(Feature.LakeRadiusMax, Feature.LakeRadiusMin, 8f);
            Feature.NodeClearance = Clamp(Feature.NodeClearance, 0f, 4f);
            Feature.DriftMinCount = ClampInt(Feature.DriftMinCount, 0, 60);
            Feature.DriftMaxCount = ClampInt(Feature.DriftMaxCount, Feature.DriftMinCount, 80);
            Feature.DriftRadiusMin = Clamp(Feature.DriftRadiusMin, 0.05f, 3f);
            Feature.DriftRadiusMax = Clamp(Feature.DriftRadiusMax, Feature.DriftRadiusMin, 5f);
            Feature.DriftHeightMin = Clamp(Feature.DriftHeightMin, 0f, 0.3f);
            Feature.DriftHeightMax = Clamp(Feature.DriftHeightMax, Feature.DriftHeightMin, 0.4f);
            Feature.BorderInset = Clamp(Feature.BorderInset, 0f, 4f);
            Feature.FeatureSpriteFit = Clamp(Feature.FeatureSpriteFit, 0.5f, 2f);
            Feature.MountainFootZScale = Clamp(Feature.MountainFootZScale, 0f, 1.5f);
            Feature.LakeSizeFit = Clamp(Feature.LakeSizeFit, 0.5f, 2f);
            Feature.MountainSpriteHeight = Clamp(Feature.MountainSpriteHeight, 0.5f, 8f);
            Feature.LakeSpriteHeight = Clamp(Feature.LakeSpriteHeight, 0.5f, 8f);
            Feature.DriftForestRangeMax = Clamp(Feature.DriftForestRangeMax, 0.1f, 5f);
            Feature.DriftMountainRangeMin = Clamp(Feature.DriftMountainRangeMin, 0f, 4f);
            Feature.DriftMountainRangeMax = Clamp(Feature.DriftMountainRangeMax, Feature.DriftMountainRangeMin, 5f);
            Feature.DriftOpenSnowShare = Clamp(Feature.DriftOpenSnowShare, 0f, 1f);
            Feature.DriftSpriteHeightMin = Clamp(Feature.DriftSpriteHeightMin, 0.1f, 4f);
            Feature.DriftSpriteHeightMax = Clamp(Feature.DriftSpriteHeightMax, Feature.DriftSpriteHeightMin, 6f);
            Feature.DriftSpriteSize = Clamp(Feature.DriftSpriteSize, 0.5f, 3f);
            Bake.ContourInterval = Clamp(Bake.ContourInterval, 0.01f, 0.5f);
            Bake.ContourWidthPixels = Clamp(Bake.ContourWidthPixels, 0.5f, 4f);

            Link.HalfWidth = Clamp(Link.HalfWidth, 0.005f, 0.3f);
            Link.DashLength = Clamp(Link.DashLength, 0.03f, 2f);
            Link.GapLength = Clamp(Link.GapLength, 0.02f, 2f);
            Link.EndTrim = Clamp(Link.EndTrim, 0f, 3f);

            Bake.GridResX = ClampInt(Bake.GridResX, 32, 1024);
            Bake.GridResY = ClampInt(Bake.GridResY, 32, 1600);
            Bake.BakeWidth = ClampInt(Bake.BakeWidth, 64, 2048);
            Bake.BakeHeight = ClampInt(Bake.BakeHeight, 64, 2048);
            Bake.Inset = Clamp(Bake.Inset, 0f, Math.Min(Node.MapWidth, Node.MapLength) * 0.2f);
            Bake.TransitionWidth = Clamp(Bake.TransitionWidth, 0.05f, 4f);
            Bake.Tiling = Clamp(Bake.Tiling, 0.5f, 12f);
            Bake.SnowAlpha = Clamp(Bake.SnowAlpha, 0f, 1f);
            Bake.ForestAlpha = Clamp(Bake.ForestAlpha, 0f, 1f);
            Bake.ForestTintMix = Clamp(Bake.ForestTintMix, 0f, 1f);

            Generation.MaxAttempts = ClampInt(Generation.MaxAttempts, 1, 64);
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        private static int ClampInt(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
