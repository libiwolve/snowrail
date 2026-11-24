using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 树层：按森林权重（数据里的 frst，来自湿润度）撒低模针叶树。
    ///
    /// ★ 树是程序化拼的（树干 + 三层"平顶锥"，约 60 个三角），不依赖任何模型资产。
    ///   一片森林几千棵，787 面的模型铺满就是几百万面；而沙盘的美术语言本来就是
    ///   "低模 + 硬边 + 羊皮纸后期"，简笔针叶树反而更贴。
    ///
    /// ★ 雪的处理是这一层的重点（2026-10-25 与用户逐轮调出来的）：
    ///   · 树体一律"平顶锥"，**没有尖** —— 尖顶在航拍里就是一个个小白点，几千个排成阵
    ///     会读成"密集恐惧"。
    ///   · 挂边（collar）：在**下面两层**枝的上沿压一圈横向薄雪。顶层故意不压，
    ///     否则 80% 的树顶都发白 = 满树白尖（踩过这个坑）。
    ///   · 雪尖（tip）：**一格最多一棵**，只扣在顶层顶上。因为一格最多一棵，相邻格
    ///     不可能各有一棵白尖挤在一起，白点天然被拉开最小间距。
    ///   · 两者互不干扰：同一棵树可以既有挂边又有雪尖。
    ///   · 三种树混撒：深绿针叶（背景量）/ 带雪 / 枯木（褐色），打破同质性。
    /// </summary>
    public sealed class TreeLayer : IPcgLayer
    {
        readonly float grouping, crownWidth;
        readonly bool bareDeadTrees;
        public TreeLayer(float grouping = 0, float crownWidth = 1, bool bareDeadTrees = false)
        { this.grouping = Mathf.Clamp01(grouping); this.crownWidth = Mathf.Clamp(crownWidth, .4f, 1.5f); this.bareDeadTrees = bareDeadTrees; }
        public string Name { get { return "树"; } }
        public bool Enabled { get { return true; } }

        private const float CellW = 1.7320508f;
        private const float Unit = 1.15f;      // 树高 1.15 米 = 单位 1

        // 颜色按"顶点色"写（材质只有一张白底 + 顶点色）。数值取在旧版可用的区间里。
        // 林下地面片：★★ 直接用最早那套色表（原 HexTreeScatterTool.EnsureFootTierMaterials），
        // 一个数都没改 —— 用户 2026-10-25 明确要求"看回一开始那个颜色是怎么铺的，不要自己再编"。
        // 档位门槛也照抄原版：1 / 2 / 4 / 6 / 9 / 12 棵。
        internal static readonly Color32[] FootRamp =
        {
            new Color32(224, 231, 228, 255),   // 1 棵：几乎和雪地一色，只把枝缝里的白点压住
            new Color32(179, 194, 184, 255),   // 2 棵起：淡灰绿
            new Color32(133, 161, 139, 255),   // 4 棵起：林缘外围
            new Color32(87, 120, 98, 255),     // 6 棵起：林缘
            new Color32(52, 85, 68, 255),      // 9 棵起：林地核心外围
            new Color32(29, 57, 45, 255)       // 12 棵以上：核心，密不透风
        };
        private const float FootLift = 0.022f;   // 高于雪层(0.006)：林下的绿必须压在雪上面
        private const float FootRadius = 0.92f;

        private static readonly Color32 BarkCol = new Color32(46, 40, 36, 255);
        // 2026-10-25：针叶从墨绿提亮一档（原来 (44,60,50) 在航拍下糊成一片黑绿块），
        // 雪从灰 (150,162,158) 提到近白 —— 大雪封山，树上的雪要和白地面同一个色系。
        // 2026-10-25 晚：用户要"混元那个模型的深绿"（不是翠绿）。
        // 深绿＝低明度 + 偏冷的绿，暗面几乎墨绿，受光面才透出绿意。
        private static readonly Color32 NeedleDark = new Color32(16, 46, 40, 255);
        private static readonly Color32 NeedleLit = new Color32(34, 78, 62, 255);
        private static readonly Color32 SnowCol = new Color32(222, 230, 232, 255);
        /// <summary>密林里的针叶再压一层青黑（同色相调明暗不出层次，得换到更暗的青）</summary>
        private static readonly Color32 NeedleDeep = new Color32(10, 34, 34, 255);
        // 枯树改成偏橙的枯针色（2026-10-26 用户：原来的褐色和泥土太像了）
        // 想要偏黄那版就换成 (136,112,48) / (178,152,80)
        private static readonly Color32 DeadDark = new Color32(104, 78, 48, 255);
        private static readonly Color32 DeadLit = new Color32(142, 108, 66, 255);

        /// <summary>
        /// 一套树冠色：受光 / 暗面 / 密林最深。默认是那套墨绿针叶；
        /// 某条群落勾了 useTreeColor 就从它的 treeColor 推出来（落叶松金黄就是这么来的）。
        /// 三档都由同一个色相按明暗梯度生成，所以金黄林压暗了仍然是暗金，不会压回绿色。
        /// </summary>
        // 两种树形的分层表。提到类级是因为每棵树都建一个 float[] 就是几千次分配。
        // 针叶：三层厚伞、上下连成一座塔（雪松/云杉那种"实心"轮廓）
        private static readonly float[] NeedleTierY = { 0.26f, 0.56f, 0.86f };
        private static readonly float[] NeedleTierR = { 0.42f, 0.32f, 0.22f };
        // 落叶松（Larix）：六层薄伞、层间留缝 —— 秋黄时能透出后面的雪地。
        // 2026-10-30 用户：「我觉得可能需要另一套模型，想精益求精」⇒ 不再靠拉宽窄糊弄，
        //   直接换一套几何：层数 ×2、每层厚度砍一半、层间 0.06 的空隙。
        private static readonly float[] LarchTierY = { 0.16f, 0.36f, 0.56f, 0.76f, 0.96f, 1.14f };
        private static readonly float[] LarchTierR = { 0.50f, 0.44f, 0.37f, 0.29f, 0.20f, 0.11f };

        private struct CrownPalette
        {
            public Color32 Dark, Lit, Deep;

            /// <summary>
            /// true = 这条群落的树是有色树种（金黄落叶松）。
            /// 密林压暗对它要手下留情：针叶压到 Deep 是"更深的墨绿"，好看；
            /// 金黄压到 Deep 会变成泥巴褐，远看就是一堆棕点（2026-10-30 用户实测反馈）。
            /// </summary>
            public bool accent;

            public static CrownPalette Needle()
            {
                CrownPalette p;
                p.Dark = NeedleDark;
                p.Lit = NeedleLit;
                p.Deep = NeedleDeep;
                p.accent = false;
                return p;
            }

            public static CrownPalette From(Color c)
            {
                return From(c, 1f, 0f);
            }

            /// <summary>
            /// 同一片林子里每棵树的秋色深浅不一样：gain 拉明暗，tilt 往橙（大于 0）或往黄绿（小于 0）偏。
            /// 不做 HSV 转换，直接在 RGB 上错开通道 —— 够用，也不用每棵树建个 Color 对象。
            /// </summary>
            public static CrownPalette From(Color c, float gain, float tilt)
            {
                float r = Mathf.Clamp01((c.r + tilt * 0.55f) * gain);
                float g = Mathf.Clamp01((c.g - tilt * 0.35f) * gain);
                float b = Mathf.Clamp01((c.b - tilt * 0.30f) * gain);
                CrownPalette p;
                p.Lit = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), 255);
                p.Dark = new Color32((byte)(r * 150f), (byte)(g * 150f), (byte)(b * 150f), 255);
                // 有色树种的最深档不能压太狠（针叶是 92），否则金黄会发黑发脏
                p.Deep = new Color32((byte)(r * 132f), (byte)(g * 132f), (byte)(b * 132f), 255);
                p.accent = true;
                return p;
            }
        }

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            int chunkCells = set.terrain.terrainChunkCells > 0 ? Mathf.Clamp(set.terrain.terrainChunkCells, 1, 64) : 8;
            float spanX = chunkCells * CellW;
            float spanZ = chunkCells * 1.5f;

            float minX = float.MaxValue, minZ = float.MaxValue;
            var byIdx = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c0 = data.Cells[i];
                byIdx[c0.Index] = c0;
                if (c0.X < minX) minX = c0.X;
                if (c0.Z < minZ) minZ = c0.Z;
            }

            // ---- 到水面的格距（BFS，最多 bankForestRadius 圈）----
            // 两件事都靠这张表：① 紧贴水岸的乔木要退掉，否则 1.55 米高的树把 0.84 宽的
            // 水面整条盖住，55° 俯视下读成「水断了」（2026-10-26 用户实测）；
            // ② 2~3 圈是"河谷密林带"，树更密更高更暗，反过来把水系衬出来。
            int[] wdist = new int[data.Cells.Length];
            for (int i = 0; i < wdist.Length; i++) wdist[i] = 99;
            var idxToPos = new Dictionary<int, int>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) idxToPos[data.Cells[i].Index] = i;

            var frontier = new List<int>();
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c0 = data.Cells[i];
                if (c0.IsRiver || c0.IsLake) { wdist[i] = 0; frontier.Add(i); }
            }
            int reach = Mathf.Clamp(set.tree.bankForestRadius, 0, 6);
            for (int ring = 1; ring <= reach && frontier.Count > 0; ring++)
            {
                var next = new List<int>();
                for (int fi = 0; fi < frontier.Count; fi++)
                {
                    MapCell c0 = data.Cells[frontier[fi]];
                    if (c0.Neighbours == null) continue;
                    for (int ni = 0; ni < c0.Neighbours.Length; ni++)
                    {
                        int pos;
                        if (!idxToPos.TryGetValue(c0.Neighbours[ni], out pos)) continue;
                        if (wdist[pos] <= ring) continue;
                        wdist[pos] = ring;
                        next.Add(pos);
                    }
                }
                frontier = next;
            }

            var chunks = new Dictionary<int, MeshBuilder>();
            int trees = 0, snowTip = 0, snowCollar = 0, deadCount = 0, bankCleared = 0;
            float minF = set.tree.treeMinForest > 0.01f ? set.tree.treeMinForest : 0.01f;
            float span = 1f - minF;
            if (span < 0.01f) span = 0.01f;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver || c.IsLake) continue;
                if (grouping > 0 && Mathf.PerlinNoise(c.X * .22f + 17, c.Z * .22f + 4) < grouping * .52f) continue;

                int wd = wdist[i];
                // 河岸退距：贴着水的那几格不长乔木（水面本身已经有水岸留白的亮边）
                if (wd > 0 && wd <= Mathf.Clamp(set.tree.bankClearCells, 0, 6)) { bankCleared++; continue; }
                bool inBank = wd >= 2 && wd <= reach;

                // 2026-10-25：山上也要有树（"山里不可能光石头"）。
                // 山的格子不看 frst（山上 frst 天然低），改成按坡度：陡壁不长，缓坡/山麓散着长几棵。
                bool isMtn = c.Terrain == 0;
                float mSlope = 0f;
                if (isMtn)
                {
                    if (c.Neighbours != null)
                    {
                        for (int ni = 0; ni < c.Neighbours.Length; ni++)
                        {
                            MapCell nb;
                            if (!byIdx.TryGetValue(c.Neighbours[ni], out nb)) continue;
                            float dx = nb.X - c.X, dz = nb.Z - c.Z;
                            float dist = Mathf.Sqrt(dx * dx + dz * dz);
                            if (dist < 1e-4f) dist = 1.7320508f;
                            float sv = Mathf.Abs(nb.Height - c.Height) / dist;
                            if (sv > mSlope) mSlope = sv;
                        }
                    }
                    if (mSlope >= 0.95f) continue;    // 陡壁：不长树
                    if (Hash01(c.Index, 77) >= 0.32f) continue;   // 缓坡上也只挑 32% 的格子长
                }
                else
                {
                    float ff = c.Forest;
                    if (ff < minF) continue;
                }

                // ★ 群落：树密度 / 树高 / 冠幅倍率（冰原几乎不长树、密林加倍、白桦细高）。
                //   biome 留空、或这格没定出群落 ⇒ 三个倍率都是 1 ⇒ 和上一版画面完全一致。
                BiomeRule br = set.biome != null ? set.biome.RuleOf(c.Biome) : null;
                // ★ 温泉格不长树（2026-11-06 用户：「有些树长在了蓝色的温泉上面」）。
                //   温泉是 40~90℃ 的酸性泉，树活不了；而且泉眼要冒气，长树立在里头会挡视线。
                if (br != null && br.steamPerCell > 0) continue;

            // ★ 聚落格不长树（2026-11-07 用户：「树也没砍」）—— 据点里是踩实的院子，
            //   而且楼立起来之后树会穿模、挡视线
                if (ctx.Data.Placement == null && MapUtils.IsTaken(c.Settlement, c.IsRiver || c.IsLake)) continue;
                float bDensity = br != null ? Mathf.Max(0f, br.treeDensity) : 1f;
                if (bDensity <= 0.001f) continue;              // 这个群落不长树（冰川/雪脊）
                float bHeight = br != null ? Mathf.Max(0.05f, br.treeHeight) : 1f;
                float bCrown = br != null ? Mathf.Max(0.05f, br.treeCrown) : 1f;
            int bShape = br != null ? br.treeShape : 0;
                // 树冠配色：默认墨绿针叶；这条群落勾了 useTreeColor 就换成它自己的（落叶松金黄）
                CrownPalette crownCol = (br != null && br.useTreeColor)
                    ? CrownPalette.From(br.treeColor)
                    : CrownPalette.Needle();
                // 混交：只有 treeColorMix 比例的树换群落色，其余保持针叶墨绿。
                // 整片统一金黄会像一块色块，真实的落叶松林本来就是混交的（2026-10-29 用户反馈后加的）
                // -1 = 这条群落根本不换色（走默认针叶）；0~1 = 换色比例（0 = 一棵都不换）
                float colorMix = (br != null && br.useTreeColor) ? Mathf.Clamp01(br.treeColorMix) : -1f;
                CrownPalette needleCol = CrownPalette.Needle();

                float f = c.Forest;
                // t² 让"林缘"稀、"林心"密
                float t = (f - minF) / span;
                if (t > 1f) t = 1f;
                float want = isMtn
                    ? 1f + (float)(int)(Hash01(c.Index, 78) * 2f)   // 山上：1~2 棵，疏
                    : t * t * set.tree.treeMaxPerCell;
                want *= bDensity;
                int n = Mathf.FloorToInt(want);
                if (Hash01(c.Index, 11) < want - n) n++;
                // 2026-10-25：林区的格子至少给 1 棵 —— 否则 t² 曲线让"林缘"全是 0 棵，
                // 既没树也没林下绿片，整片森林看上去还是白的（用户实测）。
                // 2026-10-29：这个兜底只在群落没压低密度时才给（冰原本来就不该硬塞一棵）；
                //   bDensity == 1 时判断结果与旧版完全一致。
                if (n < 1 && bDensity >= 0.99f) n = 1;

                if (inBank && !isMtn)
                {
                    // 河谷密林带：加密，把水系"框"出来
                    float boosted = want * Mathf.Max(1f, set.tree.bankForestBoost);
                    int extra = Mathf.FloorToInt(boosted) - n;
                    if (Hash01(c.Index, 606) < boosted - Mathf.FloorToInt(boosted)) extra++;
                    if (extra > 0) n += extra;
                }

                // ★ 雪尖是"格级"的：一格最多一棵
                bool hasTip = Hash01(c.Index, 555) < set.tree.treeTipCellRatio;
                int tipIdx = hasTip ? Mathf.FloorToInt(Hash01(c.Index, 556) * n) : -1;

                int col = (int)((c.X - minX) / spanX + 0.0001f);
                int row = (int)((c.Z - minZ) / spanZ + 0.0001f);
                int key = row * 4096 + col;
                MeshBuilder mb;
                if (!chunks.TryGetValue(key, out mb)) { mb = new MeshBuilder(); chunks[key] = mb; }

                // 2026-10-25：林下铺一块地面片，颜色按【本格树的数量】给（1 棵淡绿 → 越密越深）。
                // 这样"林子有多密"在地面上直接读得出来，而不是按地形类型一刀切成深绿。
                // 档位按"本格林有多浓"给（t = frst 归一化），形成淡绿→深绿的连续渐变；
                // 同时不低于"按树数"那一档，保证树密的地方一定更深。
                // ★ 2026-10-30：这里原来判的是 set.terrain.perCellObjects（"物体逐格拆开"），
                //   但那是性能选项、不是画面选项 —— perCellObjects 默认关掉后会顺手把绿片打开，
                //   他一直在看的画面就变了。现在由独立开关 treeFootDisc 管，默认 false = 不铺。
                if (!set.tree.treeFootDisc || (ctx.Data.Placement != null && ctx.Data.Placement.Blocks(c.X, c.Z, true, FootRadius)))
                {
                    // 不铺：格子自己已经是深绿（TerrainLayer 按森林浓郁度上色），不需要再叠一块绿片
                }
                else
                {
                int tierByT = Mathf.Clamp((int)(t * 5.999f), 0, 5);
                int tierByN = n >= 12 ? 5 : (n >= 9 ? 4 : (n >= 6 ? 3 : (n >= 4 ? 2 : (n >= 2 ? 1 : 0))));
                int tier = tierByT > tierByN ? tierByT : tierByN;
                mb.Tint(FootRamp[tier]);
                mb.AddHexDisc(c.X, c.Height + FootLift, c.Z, FootRadius);
                }

                // 密林里的树本身再压暗一点：地面深 + 树冠深，远看才是"一片林子"而不是"绿地上插了几棵亮树"
                float dens = Mathf.Clamp01((c.Forest - minF) * 3f);
                if (inBank) dens = Mathf.Clamp01(dens * 1.30f);   // 河谷带树冠更暗

                for (int k = 0; k < n; k++)
                {
                    // 格内撒点：极角均匀、半径按 sqrt 均匀（否则会挤在圆心）
                    float ang = Hash01(c.Index, 100 + k * 7) * 6.2831853f;
                    float rad = Mathf.Sqrt(Hash01(c.Index, 200 + k * 13)) * 0.60f;
                    float px = c.X + Mathf.Cos(ang) * rad;
                    float pz = c.Z + Mathf.Sin(ang) * rad;

                    if (ctx.Data.Placement != null && ctx.Data.Placement.Blocks(px, pz, true)) continue;

                    float jit = 0.80f + Hash01(c.Index, 300 + k * 17) * (set.tree.treeJitter * 2f);
                    float s = set.tree.treeHeight * jit * bHeight;
                    if (inBank) s *= 1.06f;                      // 河谷带乔木更高，衬出水系走向
                    float yaw = Hash01(c.Index, 400 + k * 19) * 360f;
                    float shade = Hash01(c.Index, 500 + k * 23);

                    bool dead = Hash01(c.Index, 700 + k * 29) < set.tree.treeDeadRatio;
                    bool tipped = !dead && k == tipIdx;
                    bool collared = !dead && Hash01(c.Index, 800 + k * 31) < set.tree.treeCollarRatio;

                    // 每棵树自己的秋色：同族色里深浅 / 冷暖各抖一点，一片林子才有层次
                    CrownPalette pal = crownCol;
                    if (colorMix >= 0f)
                    {
                        pal = Hash01(c.Index, 900 + k * 31) < colorMix
                            ? CrownPalette.From(br.treeColor,
                                    0.84f + Hash01(c.Index, 990 + k * 41) * 0.34f,
                                    (Hash01(c.Index, 950 + k * 37) - 0.5f) * 0.20f)
                            : needleCol;
                    }
                    if (dead && bareDeadTrees) AddSnag(mb, px, c.Height, pz, s, yaw, bCrown * crownWidth);
                    else AddTree(mb, px, c.Height, pz, s, yaw, shade, dead, tipped, collared, dens, bCrown * crownWidth, bShape, pal, set.tree.crownSeparation);
                    trees++;
                    if (tipped) snowTip++;
                    if (collared) snowCollar++;
                    if (dead) deadCount++;
                }
            }

            var root = ctx.CreateChild("[PCG树]");
            Material mat = set.tree.treeMaterial;
            if (mat == null && ctx.TerrainMats != null && ctx.TerrainMats.Length > 3) mat = ctx.TerrainMats[3];

            int meshes = 0;
            foreach (KeyValuePair<int, MeshBuilder> kv in chunks)
            {
                if (kv.Value.IsEmpty) continue;
                TerrainLayer.Attach(root.transform, "树_" + meshes, kv.Value, mat);
                meshes++;
            }

            Debug.Log(string.Format(
                "[PCG] 树层完成：{0} 棵 / {1} 块 / {2} 个 mesh（枯木 {3}、挂边 {4}、雪尖 {5} 棵；frst 阈值 {6:F2}，上限 {7} 棵/格）",
                trees, chunks.Count, meshes, deadCount, snowCollar, snowTip, minF, set.tree.treeMaxPerCell));
            return root;
        }

        /// <summary>一棵树：树干 + 三层平顶锥树冠。s 是整棵树的目标高度（米），
        /// crown 是树冠宽窄倍率（1 = 现在这版针叶；0.6 细高如雪松；0.25 极细如白桦）</summary>
        private static void AddSnag(MeshBuilder mb, float x, float y, float z, float s, float yaw, float crown)
        {
            float unit = s / Unit;
            var origin = new Vector3(x, y, z);
            mb.Tint(BarkCol);
            Branch(mb, origin, origin + new Vector3(.04f, 1.12f, -.02f) * unit, .075f * unit, .025f * unit);
            for (int i = 0; i < 5; i++)
            {
                float angle = (yaw + i * 137.5f) * Mathf.Deg2Rad;
                float reach = (.30f - i * .025f) * unit * crown;
                var start = origin + Vector3.up * ((.30f + i * .14f) * unit);
                var tip = start + new Vector3(Mathf.Cos(angle) * reach, (.10f + i * .01f) * unit, Mathf.Sin(angle) * reach);
                Branch(mb, start, tip, .038f * unit, .012f * unit);
            }
        }

        // Closed tapered five-sided branch; used only by the optional close-view dead-tree silhouette.
        private static void Branch(MeshBuilder mb, Vector3 a, Vector3 b, float ra, float rb)
        {
            var axis = (b - a).normalized;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var v = Vector3.Cross(axis, u);
            for (int i = 0; i < 5; i++)
            {
                float t = i * Mathf.PI * 2 / 5, next = (i + 1) * Mathf.PI * 2 / 5;
                var n0 = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                var n1 = u * Mathf.Cos(next) + v * Mathf.Sin(next);
                var a0 = a + n0 * ra; var a1 = a + n1 * ra;
                var b0 = b + n0 * rb; var b1 = b + n1 * rb;
                mb.AddTri(a0, a1, b1); mb.AddTri(a0, b1, b0);
                mb.AddTri(a, a1, a0); mb.AddTri(b, b0, b1);
            }
        }

        private static void AddTree(MeshBuilder mb, float x, float y, float z, float s,
                                    float yaw, float shade, bool dead, bool tipped, bool collared, float dens,
                                    float crown, int shape, CrownPalette pal, float separation)
        {
            float unit = s / Unit;

            Color32 body = dead
                ? Lerp(DeadDark, DeadLit, shade)
                : Lerp(pal.Dark, pal.Lit, shade);
            if (!dead && dens > 0.001f)
                body = Lerp(body, pal.Deep, dens * (pal.accent ? 0.22f : 0.55f));

            // 树干
            Frustum(mb, x, y, z, 0.085f * unit, 0f, 0.070f * unit, 0.34f * unit, 4, yaw, BarkCol);

            bool larch = shape == 1;
            float[] tierY = larch ? LarchTierY : NeedleTierY;
            float[] tierR = larch ? LarchTierR : NeedleTierR;
            int tiers = tierY.Length;
            // 落叶松每层只 0.14 高（针叶 0.34）—— 薄 + 层间 0.06 的缝，才透得出光
            float tierH = (larch ? 0.14f : 0.34f) * unit;
            float topRatio = larch ? 0.55f : 0.34f;
            separation = Mathf.Clamp01(separation);
            // Optional close-view silhouette: expose the tier edges without changing placement or density.
            tierH *= Mathf.Lerp(1f, 0.78f, separation);
            topRatio = Mathf.Lerp(topRatio, larch ? 0.3f : 0.08f, separation);
            for (int t = 0; t < tiers; t++)
            {
                float r = tierR[t] * unit * crown;
                float y0 = y + tierY[t] * unit;
                float y1 = y0 + tierH;

                if (dead)
                {
                    Frustum(mb, x, y0, z, r, 0f, r * 0.55f, tierH, 6, yaw + 11f * t, body);
                    continue;
                }

                Color32 tierColor = Lerp(body, pal.Deep, separation * 0.22f * (1f - (float)t / tiers));
                Frustum(mb, x, y0, z, r, 0f, r * topRatio, tierH, 6, yaw + 11f * t, tierColor);

                // 挂边：只压下面几层（顶层压了就是"满树白尖"）
                if (collared && t < tiers - 1)
                {
                    Frustum(mb, x, y1 - tierH * 0.16f, z,
                            r * 0.80f, 0f, r * 0.40f, tierH * 0.30f, 6, yaw + 11f * t, SnowCol);
                }

                // 雪尖：只扣在顶层顶上，一格最多一棵
                if (tipped && t == tiers - 1)
                {
                    Frustum(mb, x, y1 - tierH * 0.35f, z,
                            r * 0.52f, 0f, 0.03f * unit, tierH * 1.18f, 6, yaw + 11f * t, SnowCol);
                }
            }
        }

        /// <summary>
        /// 平顶锥（截头）：侧面 + 顶面扇形封口。**故意不做尖顶** ——
        /// 尖顶在航拍里会变成一个个孤立小白点，几千个排成阵就是"密集恐惧"。
        /// </summary>
        private static void Frustum(MeshBuilder mb, float x, float y, float z,
                                    float r0, float dy0, float r1, float h, int sides, float yaw, Color32 col)
        {
            mb.Tint(col);
            float yBot = y + dy0;
            float yTop = yBot + h;
            Vector3 center = new Vector3(x, yTop, z);

            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.Deg2Rad * (yaw + 360f * i / sides);
                float a1 = Mathf.Deg2Rad * (yaw + 360f * (i + 1) / sides);
                Vector3 b0 = new Vector3(x + Mathf.Cos(a0) * r0, yBot, z + Mathf.Sin(a0) * r0);
                Vector3 b1 = new Vector3(x + Mathf.Cos(a1) * r0, yBot, z + Mathf.Sin(a1) * r0);
                Vector3 t0 = new Vector3(x + Mathf.Cos(a0) * r1, yTop, z + Mathf.Sin(a0) * r1);
                Vector3 t1 = new Vector3(x + Mathf.Cos(a1) * r1, yTop, z + Mathf.Sin(a1) * r1);

                // ★ 绕序：外法线 = cross(v1-v0, v2-v0) 指向外。
                //   侧面照抄已验证可用的 AddCone 写法（apex, p1, p0）⇒ 这里就是 (t0, b1, b0)。
                mb.AddTri(t0, b1, b0);
                mb.AddTri(t0, t1, b1);
                //   顶盖要朝上：cross(t1, t0) 才是 +Y。
                mb.AddTri(center, t1, t0);
            }
        }

        private static Color32 Lerp(Color32 a, Color32 b, float t)
        {
            return new Color32(
                (byte)(a.r + (b.r - a.r) * t),
                (byte)(a.g + (b.g - a.g) * t),
                (byte)(a.b + (b.b - a.b) * t), 255);
        }

        /// <summary>确定性哈希 → [0,1)。同一个格同样的 k 永远得到同一个数</summary>
        private static float Hash01(int index, int salt)
        {
            int h = index * 0x27220A95 + salt * 0x165667B1;
            h ^= h >> 13;
            h *= 0x27D4EB2D;
            h ^= h >> 15;
            return (h & 0x7FFFFFFF) / 2147483648f;
        }
    }
}
