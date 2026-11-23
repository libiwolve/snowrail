using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 地形层：一格一个六棱柱，**按地形类型（山/雪原/平原/森林/湖/河）分桶**，
    /// 再按 chunk 分组 —— 块 × 类型 = 最终的 mesh。高度差靠顶点色做明暗，不再占额外 mesh。
    /// 保留台阶/硬边/格缝——那是"桌面沙盘"的美术语言，不是缺陷。
    /// </summary>
    public sealed class TerrainLayer : IPcgLayer
    {
        readonly float snowPaletteBlend;
        public TerrainLayer(float snowPaletteBlend = 0) { this.snowPaletteBlend = Mathf.Clamp01(snowPaletteBlend); }
        Color32 SurfaceTint(MapCell cell, Color32 original)
        {
            if (snowPaletteBlend <= 0 || cell.IsLake || cell.IsRiver) return original;
            // Presentation only: retain original terrain and biome data.
            float variation = Mathf.PerlinNoise(cell.X * .16f + 8, cell.Z * .16f + 13);
            return Color.Lerp(original, Color.Lerp(new Color(.76f,.81f,.82f), new Color(.88f,.91f,.92f), variation), snowPaletteBlend);
        }
        public string Name { get { return "地形"; } }
        public bool Enabled { get { return true; } }

        /// <summary>一格宽（pointy-top 六边形，√3 ≈ 1.732）</summary>
        private const float CellW = 1.7320508f;

        /// <summary>
        /// 森林地面的五档绿：嫩黄绿 → 深青墨绿。
        /// 2026-10-26 用户指出"林区底下的绿只是把一个色相调明暗，没有层次感"——
        /// 所以除了压明度，色相也从 ~95 度（黄绿）一路转到 ~165 度（青绿），饱和同时抬上去。
        /// </summary>
        private static readonly Color32[] ForestGround = new Color32[]
        {
            new Color32(206, 212, 208, 255),   // 稀林：苔原残雪（明度贴近雪，弱对比过渡）
            new Color32(176, 190, 180, 255),
            new Color32(104, 136, 116, 255),
            new Color32( 40,  86,  68, 255),
            new Color32( 20,  54,  48, 255),
        };

        /// <summary>森林浓郁度的分位阈值（等量切五档 ⇒ 最密的那批一定吃到最深一档）</summary>
        private static float[] _forestCuts;

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;
            ComputeForestCuts(data, set.tree.treeMinForest);

            // 贴地资源的染色要按「第几个资源」去查 cell.Resources 的位掩码。
            // data.ResourceIds 是 PcgResource 排过序的那份（位序就是它的下标），直接用它查。
            // 资源层没跑（列表为空）时返回 -1，染色那段自动跳过。
            PcgResourceSettings rset = set.resource;
            int peatIdx = data.ResourceIndexOf(ResourceIds.Peat);
            int lichenIdx = data.ResourceIndexOf(ResourceIds.Lichen);
            int chunkCells = set.terrain.terrainChunkCells > 0
                ? Mathf.Clamp(set.terrain.terrainChunkCells, 1, 64) : 64;
            bool split = set.terrain.terrainChunkCells > 0;
            float spanX = chunkCells * CellW;
            float spanZ = chunkCells * 1.5f;

            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];

            // 每格坡度（六个邻居的最大 |高差|/格距）—— 顶点色要用它决定"草还是岩"。
            var slope = new float[data.Cells.Length];
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c0 = data.Cells[i];
                float smax = 0f;
                if (c0.Neighbours != null)
                {
                    for (int n = 0; n < c0.Neighbours.Length; n++)
                    {
                        MapCell nb;
                        if (!byIndex.TryGetValue(c0.Neighbours[n], out nb)) continue;
                        float dx = nb.X - c0.X, dz = nb.Z - c0.Z;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist < 1e-4f) dist = 1.7320508f;
                        float sv = Mathf.Abs(nb.Height - c0.Height) / dist;
                        if (sv > smax) smax = sv;
                    }
                }
                slope[i] = smax;
            }

            float minX = float.MaxValue;
            float minZ = float.MaxValue;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                if (data.Cells[i].X < minX) minX = data.Cells[i].X;
                if (data.Cells[i].Z < minZ) minZ = data.Cells[i].Z;
            }

            float bottomY = data.MinHeight - set.terrain.skirtDepth;
            var edgeFloor = new float[6];

            // ★ 暴力建图：每格一个 GameObject，各自一块 hex、各自一个颜色。
            //   用户 2026-10-25：先别管性能，先让每格能带自己的属性（林区深绿、雪几乎没有…）。
            if (set.terrain.perCellObjects)
            {
                var cellRoot = ctx.CreateChild("[PCG地形 每格]");
                Material shared = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 1)
                    ? ctx.TerrainMats[1] : null;    // 基色纯白，颜色全靠顶点色
                for (int i = 0; i < data.Cells.Length; i++)
                {
                    MapCell cell = data.Cells[i];

                    for (int k = 0; k < 6; k++) edgeFloor[k] = bottomY;
                    if (cell.Neighbours != null)
                    {
                        for (int n2 = 0; n2 < cell.Neighbours.Length; n2++)
                        {
                            MapCell nb;
                            if (!byIndex.TryGetValue(cell.Neighbours[n2], out nb)) continue;
                            int k = EdgeIndexTowards(cell, nb);
                            float f = Mathf.Max(bottomY, nb.Height - set.terrain.groutDepth);
                            if (f > edgeFloor[k]) edgeFloor[k] = f;
                        }
                    }

                    var one = new MeshBuilder();
                    one.Tint(SurfaceTint(cell, TintOf(cell, data, slope[i], set.tree.treeMinForest, set.biome, rset, peatIdx, lichenIdx)));
                    one.AddHexPrism(cell.X, cell.Z, cell.Height, bottomY, set.terrain.cellRadius, edgeFloor);
                    GameObject go = Attach(cellRoot.transform, "格" + cell.Index, one, shared);
                    if (!set.terrain.terrainCastShadows)
                    {
                        var r = go.GetComponent<MeshRenderer>();
                        if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                Debug.Log(string.Format("[PCG] 地形层完成（每格一个物体）：{0} 格 → {1} 个物体（底 y={2:F2}）",
                    data.Cells.Length, cellRoot.transform.childCount, bottomY));
                return cellRoot;
            }

            // 每个分块一套 6 档 builder：块与块不共享顶点，才能各自被视锥剔除
            var chunks = new Dictionary<int, MeshBuilder[]>();

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell cell = data.Cells[i];

                // 每条边往下画到邻居的格顶为止：邻居同高 ⇒ 这条墙整块跳过。
                // 否则每格自带一圈深色侧壁，远看像给每个六边形描了黑边。
                for (int k = 0; k < 6; k++) edgeFloor[k] = bottomY;
                if (cell.Neighbours != null)
                {
                    for (int n = 0; n < cell.Neighbours.Length; n++)
                    {
                        MapCell nb;
                        if (!byIndex.TryGetValue(cell.Neighbours[n], out nb)) continue;
                        int k = EdgeIndexTowards(cell, nb);
                        float f = Mathf.Max(bottomY, nb.Height - set.terrain.groutDepth);
                        if (f > edgeFloor[k]) edgeFloor[k] = f;
                    }
                }

                int col = (int)((cell.X - minX) / spanX + 0.0001f);
                int row = (int)((cell.Z - minZ) / spanZ + 0.0001f);
                int key = row * 4096 + col;

                MeshBuilder[] builders;
                if (!chunks.TryGetValue(key, out builders))
                {
                    builders = new MeshBuilder[MapData.TerrainCount];
                    for (int b = 0; b < builders.Length; b++) builders[b] = new MeshBuilder();
                    chunks[key] = builders;
                }

                MeshBuilder bucket = builders[cell.Terrain];
                bucket.Tint(SurfaceTint(cell, TintOf(cell, data, slope[i], set.tree.treeMinForest, set.biome, rset, peatIdx, lichenIdx)));
                // ★ 2026-11-03：湖底高度读 PcgLakeBasin 预先算好的 LakeSurface。
                //   数据侧湖格高度是「水面基准」、比盆外的岸还高 0.3~0.9 米（生成时按盆内最高-0.05 填平），
                //   直接画出来就是「地上悬河」。压一个全局固定值是偷懒：压少了还悬河、压多了岸壁成悬崖。
                //   正解 = 每个湖按它自己最低的岸算水面，湖底再低 BottomDrop，岸壁永远只露 margin + BottomDrop。
                float cellH = cell.IsLake ? cell.LakeSurface - PcgLakeBasin.BottomDrop : cell.Height;
                bucket.AddHexPrism(cell.X, cell.Z, cellH, bottomY, set.terrain.cellRadius, edgeFloor);
            }

            var root = ctx.CreateChild("[PCG地形]");
            int meshCount = 0;

            foreach (var kv in chunks)
            {
                int key = kv.Key;
                string chunkName = split
                    ? "[PCG地形 " + (key % 4096) + "_" + (key / 4096) + "]"
                    : "[PCG地形 整图]";
                var chunkGo = new GameObject(chunkName);
                chunkGo.transform.SetParent(root.transform, false);

                MeshBuilder[] builders = kv.Value;
                for (int b = 0; b < builders.Length; b++)
                {
                    if (builders[b].IsEmpty) continue;
                    Material mat = (ctx.TerrainMats != null && b < ctx.TerrainMats.Length)
                        ? ctx.TerrainMats[b] : null;
                    GameObject go = Attach(chunkGo.transform, MapData.TerrainName(b), builders[b], mat);
                    if (!set.terrain.terrainCastShadows)
                    {
                        // 沙盘是一块块薄饼，自己投自己的阴影只会在地表刷出一圈黑边（自阴影 acne），
                        // 关掉投射、保留接收（树和铁轨还能往上投影）。
                        var r = go.GetComponent<MeshRenderer>();
                        if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    meshCount++;
                }
            }

            Debug.Log(string.Format("[PCG] 地形层完成：{0} 格 → {1} 块 / {2} 个 mesh（按地形分桶，底 y={3:F2}）",
                data.Cells.Length, chunks.Count, meshCount, bottomY));

            // ★ 2026-10-31 群落配色体检：把每个群落【实际写进顶点的平均色】打出来。
            //   用户连续两轮反馈「苔原还是灰绿一个色」，肉眼在暖光 + 后期下判断不了到底是
            //   颜色没变、还是被光照吃掉了。这行数字是唯一的客观判据。
            //   判据：苔原那行 G−R 应当 > +15、B 明显低于 G（偏黄绿）；若 G−R 只有个位数就是没混进暖色。
            if (set.biome != null && set.biome.rules != null)
            {
                int rc = set.biome.rules.Length;
                var accR = new double[rc]; var accG = new double[rc]; var accB = new double[rc];
                var accN = new int[rc];
                for (int i = 0; i < data.Cells.Length; i++)
                {
                    MapCell c = data.Cells[i];
                    int bi = c.Biome;
                    if (bi < 0 || bi >= rc) continue;
                    Color32 t = SurfaceTint(c, TintOf(c, data, slope[i], set.tree.treeMinForest, set.biome, rset, peatIdx, lichenIdx));
                    accR[bi] += t.r; accG[bi] += t.g; accB[bi] += t.b; accN[bi]++;
                }
                var sb = new System.Text.StringBuilder("[PCG] 各群落地面色（实际写入顶点的平均值）：\n");
                for (int b = 0; b < rc; b++)
                {
                    if (accN[b] < 20) continue;
                    int r2 = (int)(accR[b] / accN[b]), g2 = (int)(accG[b] / accN[b]), b2 = (int)(accB[b] / accN[b]);
                    sb.AppendFormat("  {0}  {1} 格  #{2:X2}{3:X2}{4:X2}  (G-R {5:+#;-#;0})\n",
                        set.biome.rules[b].name, accN[b], r2, g2, b2, g2 - r2);
                }
                Debug.Log(sb.ToString());
            }
            return root;
        }

        /// <summary>
        /// 每格的明暗抖动（0.90~1.10）。
        /// 为什么需要：同一材质、同一地形类型的相邻格渲染出来完全同色，六边形边界会消失；
        /// 这些边界正是"桌面沙盘"的块面语言（2026-10-23 用户实测：边界看不见）。
        /// 用确定性哈希而不是随机数：重跑生成器颜色不能变脸。
        /// </summary>
        /// <summary>把森林格的 frst 按分位数切成四道门槛（等量五档），供地面着色与树色共用。</summary>
        private static void ComputeForestCuts(MapData data, float minForest)
        {
            var vals = new List<float>();
            for (int i = 0; i < data.Cells.Length; i++)
            {
                if (data.Cells[i].Terrain != 3) continue;
                vals.Add(data.Cells[i].Forest);
            }
            _forestCuts = null;
            if (vals.Count < 10) return;
            vals.Sort();
            _forestCuts = new float[4];
            for (int k = 0; k < 4; k++)
            {
                int at = Mathf.Clamp((k + 1) * vals.Count / 5, 0, vals.Count - 1);
                _forestCuts[k] = vals[at];
            }
        }

        /// <summary>森林浓郁度 → 0~4 档（优先分位数；无数据时退回线性）</summary>
        public static int ForestTier(float forest, float minForest)
        {
            if (_forestCuts != null)
            {
                int t = 0;
                for (int k = 0; k < _forestCuts.Length; k++)
                {
                    if (forest >= _forestCuts[k]) t = k + 1;
                }
                return t;
            }
            float ft = Mathf.Clamp01((forest - minForest) / Mathf.Max(0.01f, 1f - minForest));
            return Mathf.Clamp((int)(ft * 4.999f), 0, 4);
        }

        /// <summary>
        /// 本格顶面的最终顶点色 = 地形基色（TerrainTint）× 群落色。
        ///
        /// 群落只换【色相/饱和】，不动【明暗】：把群落色按亮度缩放到本格原本的亮度再混，
        /// 所以格缝、山脊起伏、高度明暗那套结构一个字没改（顶点色是乘法，绝不靠加白提亮）。
        /// 强度 = 规则自己的 groundMix（2026-10-31 起：原来还要再乘 PcgBiome.asset 上的
        /// groundMixScale，两级相乘没人记得住，砍掉了）。
        /// 哪条群落觉得画面变脏，就把那条的 groundMix 拨回 0，别的都不会坏。
        /// </summary>
        private static Color32 TintOf(MapCell cell, MapData data, float slope, float minForest,
                                      PcgBiomeSettings bset, PcgResourceSettings rset,
                                      int peatIdx, int lichenIdx)
        {
            Color32 b = TerrainTint(cell, data, slope, minForest);
            if (bset == null) return b;

            BiomeRule br = bset.RuleOf(cell.Biome);
            if (br == null) return b;

            float mix = Mathf.Clamp01(br.groundMix);   // 2026-10-31 化简：不再乘全局 groundMixScale
            if (mix <= 0.0001f) return b;

            float lumaBase = 0.299f * b.r + 0.587f * b.g + 0.114f * b.b;              // 0~255
            float lumaRule = (0.299f * br.groundColor.r + 0.587f * br.groundColor.g
                              + 0.114f * br.groundColor.b) * 255f;
            // 群落色按「本格亮度 ÷ 群落亮度」等比缩，保住格缝/山脊的明暗结构。
            // ★ 2026-10-31 化简：原来是 gain 再 clamp 两步，其实就是这一个比例。
            //   上限 1.15 防止暗群落色落在亮底上被连根提亮（苔原曾因此变成浅黄绿 #CDE5BE）。
            float gain = Mathf.Clamp(lumaBase / Mathf.Max(1f, lumaRule), 0.70f, 1.15f);
            float tr = br.groundColor.r * 255f * gain;
            float tg = br.groundColor.g * 255f * gain;
            float tb = br.groundColor.b * 255f * gain;

            // 地面起伏（2026-10-30 加）：一格仍然只有一个色、格内平涂，
            // 但「这一格取哪个色」交给低频噪声 —— 相邻几格算出来接近 ⇒ 成片的微差，
            // 不会像刷了油漆，也不会把六边形块面和格缝弄糊。
            float noiseAmt = Mathf.Clamp01(br.groundNoise);
            if (noiseAmt > 0.0001f)
            {
                float n = MapUtils.GroundNoise(cell.X, cell.Z);
                float lum = 1f + (n - 0.5f) * 0.10f * noiseAmt;                    // 明暗 ±5%
                tr *= lum; tg *= lum; tb *= lum;

                // ★ 2026-10-31 加黄（第二版）：上一版 (n-0.42)*1.4*noiseAmt 里 noiseAmt=0.55，
                //   而 n 实际只落在 0.32~0.68（四条正弦叠加、σ≈0.18，永远到不了 1）
                //   ⇒ 实际最高只混到 20% 的黄，肉眼还是纯灰绿（用户实录：「还是灰绿一个色」）。
                //   现在：阈值 0.40、斜率 2.4、苔原 groundNoise 提到 1.0
                //   ⇒ n=0.68 处混 67%、0.75 处混 84%、n<0.40 处一点不黄，黄绿才真成片交替。
                float warm = Mathf.Clamp01((n - 0.40f) * 2.4f) * noiseAmt;
                tr = Mathf.Lerp(tr, br.groundWarm.r * 255f * gain, warm);
                tg = Mathf.Lerp(tg, br.groundWarm.g * 255f * gain, warm);
                tb = Mathf.Lerp(tb, br.groundWarm.b * 255f * gain, warm);
            }

            byte rr = (byte)Mathf.Clamp(Mathf.Lerp(b.r, tr, mix), 0f, 255f);
            byte rg = (byte)Mathf.Clamp(Mathf.Lerp(b.g, tg, mix), 0f, 255f);
            byte rb = (byte)Mathf.Clamp(Mathf.Lerp(b.b, tb, mix), 0f, 255f);

            // ---------- 贴地资源的染色（2026-11-05） ----------
            // 只染「这一格真的长了」的格子（查 cell.Resources 位掩码），不动整片群落色 ——
            // 否则没长泥炭的冻沼也会跟着变深，就再也看不出哪儿有泥炭了。
            // 石头不在这里染：它靠 StoneLayer 的低面石块表现。
            if (rset != null)
            {
                // 泥炭：压深 + 偏褐。G/B 压得比 R 多一点 ⇒ 土色更暖，不是死黑。
                if (peatIdx >= 0 && PcgResource.AmountOf(cell, peatIdx) > 0)
                {
                    float k = Mathf.Clamp01(rset.peatDarken);
                    rr = (byte)(rr * (1f - k * 0.55f));
                    rg = (byte)(rg * (1f - k * 0.68f));
                    rb = (byte)(rb * (1f - k * 0.78f));
                }
                // 地衣苔藓：往黄绿偏（R 略升、G 升、B 降）
                if (lichenIdx >= 0 && PcgResource.AmountOf(cell, lichenIdx) > 0)
                {
                    float k = Mathf.Clamp01(rset.lichenTint);
                    rr = (byte)Mathf.Clamp(rr * (1f + k * 0.10f), 0f, 255f);
                    rg = (byte)Mathf.Clamp(rg * (1f + k * 0.16f), 0f, 255f);
                    rb = (byte)Mathf.Clamp(rb * (1f - k * 0.22f), 0f, 255f);
                }
            }

            return new Color32(rr, rg, rb, 255);
        }

        /// <summary>地形基色（只看地形类型 / 森林浓淡 / 高度 / 坡度，与群落无关）</summary>
        private static Color32 TerrainTint(MapCell cell, MapData data, float slope, float minForest)
        {
            // ★ 2026-10-25 修掉"斜条纹"：
            //   旧写法 step=(index*7919)%5 是线性同余 ⇒ 亮度沿对角线周期重复（等值线就是斜条纹），
            //   而且 step=3/4 时 230+step*12 = 266/278 溢出 byte（回卷成 10/22 = 近黑）⇒ 黑带。
            //   改：先做位哈希打散（不再与 index 线性相关），端值留在 byte 内（222~254 ≈ ±6%）。
            int h = cell.Index * 0x27220A95;
            h ^= h >> 13;
            h *= 0x165667B1;
            h ^= h >> 15;
            int step = (h & 0x7fffffff) % 5;
            float jit = 0.958f + step * 0.0105f;          // 0.958 / 0.9685 / 0.979 / 0.9895 / 1.000（只够看出六边形边界）
            float hv0 = Mathf.Clamp01((cell.Height - data.MinHeight)
                                      / Mathf.Max(0.001f, data.MaxHeight - data.MinHeight));
            // 2026-10-25 晚：光修好之后，可以恢复"很轻"的高度明暗（只压 6%）。
            // 全白无层次=一张白纸；6% 足够让山脊/谷地读出体积，又不会发灰。
            float hf = 0.94f + 0.06f * hv0;

            // 平原：枯草黄 ↔ 嫩苔绿 按格交替（日系平涂的色块感，不用贴图就有"生机"）。
            // 材质基色是白，所以颜色完全由顶点色决定，两档都放得进 byte。
            if (cell.Terrain == 2)
            {
                // 2026-10-26：平原两色改成【露土 / 压雪】。
                // 旧版是枯草黄↔嫩苔绿，全图铺开就是"春天草原"，完全不像雪国（用户实测）。
                // 现在默认压雪（75%），只留 25% 露土透气 —— 雪国的底色是雪，不是草。
                // 2026-10-25 晚：恢复"对比法"——平原落到中间调（暖），雪原才最亮，
                // 两者拉开明度差，森林再压到中绿，三种地形一眼分得开（左图那套打法）。
                // 2026-10-25：平原一律纯白。之前那 10% 的"露土褐斑"就是画面发脏的主要来源之一。
                // ★ 2026-10-27（豆包评审第 3 条）：在平原里切出「苔原带」——
                //   frst 在 0.24~0.34（够湿但不够成林）读作苔原残雪：浅灰绿、明度贴着雪原，
                //   把亮色块从山顶一路连到森林边缘。数据不用改（terr 仍是平原）。
                if (cell.Forest >= 0.24f)
                {
                    float tr = 0.847f * jit * hf;   // #D8DED8 浅灰绿
                    float tg = 0.871f * jit * hf;
                    float tb = 0.847f * jit * hf;
                    return new Color32(
                        (byte)Mathf.Clamp(tr * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(tg * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(tb * 255f, 0f, 255f), 255);
                }
                float r = 1f * jit * hf;
                float g = 1f * jit * hf;
                float b = 1f * jit * hf;
                return new Color32(
                    (byte)Mathf.Clamp(r * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(g * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(b * 255f, 0f, 255f), 255);
            }

            // 高度明暗档：低处压一点、高处提一点（0.90~1.00），起伏就"看得出来"了。
            // 这是左图对比法的第 2 条，和色相分区互补。
            // 森林格：直接按"本格有多浓"给绿 —— 用户 2026-10-25 的原话：
            // "这个格子里面是林区，林区就是深绿色的，因为上面有 3 棵或 6 棵树"。
            // 颜色表沿用最早那套六档（TreeLayer.FootRamp），一个数没改。
            if (cell.Terrain == 3)
            {
                // ★ 森林地面用自己的四档绿（2026-10-26 按量化对比调过）：
                //   不再借用"树脚片"那张表 —— 它是给"一格一棵树"用的，起点近白，
                //   拿来当林地底会得到"雪地上撒了点灰绿"，用户原话"林区底下还是惨白"。
                //   现在最浅也是中绿，最深接近墨绿 ⇒ 绿占比和饱和度都能顶上来。
                int tier = ForestTier(cell.Forest, minForest);
                Color32 g = ForestGround[tier];
                float k = 0.94f + 0.06f * jit;
                return new Color32(
                    (byte)Mathf.Clamp(g.r * k, 0f, 255f),
                    (byte)Mathf.Clamp(g.g * k, 0f, 255f),
                    (byte)Mathf.Clamp(g.b * k, 0f, 255f), 255);
            }

            // 山：岩石色（五种灰）+ 少量积雪斑 + 越高越白。
            // 2026-10-25 晚：之前把山压成纯白是错的 —— 当时看着"脏"是暖光灯造成的，
            // 光修好后山就该露出石头，不同灰度让山脊/岩层读得出来。
            if (cell.Terrain == 0)
            {
                // ★ 2026-10-27（豆包评审第 2 条）：岩石色不再按哈希随机五色，改成【随高度走五档】——
                //   高差只有 1.2，纯明度差容易灰成一片；让色相同步走（冷褐岩 → 冷青灰 → 灰蓝白 → 冷青白 → 近纯白）
                //   视觉穿透力强得多，而且天然符合"垂直带谱"的地理逻辑。
                //   哈希只留一点抖动（±3%）打散同一档内部的方块感。
                int rock = (h >> 7) & 0x7fffffff;
                int pick = rock % 12;
                float rr, gg, bb;
                // ★ 关键：五档必须按【山体自己的高差范围】切，不能按全图 hv0 ——
                //   山格 hv0 都落在 0.78~1.0 这一小段里，用全图阈值会让整座山直接跳到最白两档
                //   （那就又回到"岩石看不见"的老毛病）。MtnLo 取山体带的下沿（≈MTN_H/maxH）。
                const float MtnLo = 0.46f;
                float hm = Mathf.Clamp01((hv0 - MtnLo) / Mathf.Max(0.02f, 1f - MtnLo));
                // ★ 2026-10-28（用户："山还是太白"）：旧 MtnLo=0.78 是按全图归一猜的，
                //   实测山格 hv0 只落在 0.466~0.988，用 0.78 切 ⇒ 89% 的山挤进最暗一档，
                //   剩下 11% 直接跳到最白两档 ⇒ 山体要么发黑要么一片白，中间没有过渡。
                //   现在 MtnLo=0.46 + 四道切线上移到 0.30/0.52/0.72/0.90：
                //   约 30% 露岩 / 22% 青灰 / 20% 灰蓝白 / 18% 冷青白 / 10% 制高点近白。
                if (hm < 0.30f)      { rr = 0.462f; gg = 0.455f; bb = 0.440f; }  // 1档 冷褐灰（山脚裸岩）
                else if (hm < 0.52f) { rr = 0.531f; gg = 0.567f; bb = 0.594f; }  // 2档 冷青灰（岩石主色）
                else if (hm < 0.72f) { rr = 0.690f; gg = 0.742f; bb = 0.786f; }  // 3档 灰蓝白（雪线过渡）
                else if (hm < 0.90f) { rr = 0.858f; gg = 0.902f; bb = 0.930f; }  // 4档 冷青白（积雪主色）
                else                  { rr = 0.945f; gg = 0.966f; bb = 0.978f; }  // 5档 近纯白（制高点）
                float rj = 0.97f + 0.06f * (pick / 11f);                          // 同档内 ±3% 抖动
                rr *= rj; gg *= rj; bb *= rj;
                // 积雪斑（缓坡）仍保留：山上的"雪由雪层给"，这里只给一点点顶面提亮
                if (pick == 5 && slope < 0.55f) { rr = 0.900f; gg = 0.910f; bb = 0.930f; }
                // 2026-10-25 晚：原来 0.72 以上就往白里掺 55% ⇒ 山几乎全白、岩石看不见。
                // 现在只在 0.90 以上的极高处掺 18%，山的主体保持岩石色。
                // ★ 2026-10-31 化简：删掉「山麓掺苔草绿」和「高处掺白」两道叠加。
                //   雪国山顶长草本就不对（绿由树层/雪层负责），高处掺白也由雪层负责。
                //   山现在只剩「五档岩石色 + 同档抖动」，规则少两道、画面更干净。
                rr *= jit; gg *= jit; bb *= jit;
                return new Color32(
                    (byte)Mathf.Clamp(rr * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(gg * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(bb * 255f, 0f, 255f), 255);
            }

            // ★ 2026-10-28（用户："山还是太白"）：雪原原本落到这里就是「白 × 抖动」，
            //   等于一整片没有结构的白块。现在按坡度分两路：陡面 = 冷蓝灰（背光雪），
            //   缓面 = 略压白的雪面；整体比纯白低 4%，制高点才留得住最亮那一点。
            float hv = Mathf.Clamp01((cell.Height - data.MinHeight)
                                     / Mathf.Max(0.001f, data.MaxHeight - data.MinHeight));
            float steep = Mathf.Clamp01((slope - 0.42f) / 0.55f);        // 0 = 平地，1 = 陡面
            float sr = Mathf.Lerp(0.930f, 0.706f, steep) * jit * hf;
            float sg = Mathf.Lerp(0.945f, 0.774f, steep) * jit * hf;
            float sb = Mathf.Lerp(0.968f, 0.858f, steep) * jit * hf;
            return new Color32(
                (byte)Mathf.Clamp(sr * 255f, 0f, 255f),
                (byte)Mathf.Clamp(sg * 255f, 0f, 255f),
                (byte)Mathf.Clamp(sb * 255f, 0f, 255f), 255);
        }

        /// <summary>邻居方向对应哪条边（六边形第 k 条边在 60k+60 度方向）</summary>
        private static int EdgeIndexTowards(MapCell a, MapCell b)
        {
            float ang = Mathf.Atan2(b.Z - a.Z, b.X - a.X) * Mathf.Rad2Deg;
            int k = Mathf.RoundToInt((ang - 60f) / 60f) % 6;
            if (k < 0) k += 6;
            return k;
        }

        /// <summary>把一块 MeshBuilder 变成一个带 MeshFilter/MeshRenderer 的子物体</summary>
        public static GameObject Attach(Transform parent, string name, MeshBuilder builder, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = builder.ToMesh(name);
            var owner = parent.GetComponentInParent<PcgGeneratedContent>();
            if (owner) owner.Own(filter.sharedMesh);

            var renderer = go.AddComponent<MeshRenderer>();
            if (mat != null) renderer.sharedMaterial = mat;
            return go;
        }
    }
}
