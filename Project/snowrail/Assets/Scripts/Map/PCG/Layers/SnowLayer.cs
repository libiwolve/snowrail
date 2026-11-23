using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 积雪层：地形和水定完之后，才盖上去的一层。
    ///
    /// 物理逻辑（用户 2026-10-25 口述）：雪在陡的地方挂不住，只有比较平的地方能挂住。
    /// 所以这里不看"是不是山"，只看【坡度】：
    ///   坡度小 → 铺满整格（0.9 半径）
    ///   坡度接近阈值 → 片收缩（边角挂不住，露出下面的灰岩）
    ///   坡度超阈值 → 不铺（陡崖裸露）
    ///
    /// ★ 2026-10-26 用户「雪的分层不够明显」+「现在是全局光源，先不用考虑光源」：
    ///   改成【纯地形的明暗分层】——不看光，只看高矮：
    ///   ① 按高度做五档等量分档（分位数切档，保证五档都有雪，不会全挤一档）
    ///   ② 再叠"脊 / 窝"：比六个邻居平均高 = 脊（提一档），比平均矮 = 窝（压一档）
    ///   结果雪面读得出「山脊亮 / 平坡中 / 沟窝暗」，五档是真深浅差，不是同一白的明度微调。
    /// </summary>
    public sealed class SnowLayer : IPcgLayer
    {
        readonly float paletteBlend;
        public SnowLayer(float paletteBlend = 0) { this.paletteBlend = Mathf.Clamp01(paletteBlend); }
        public string Name { get { return "积雪"; } }
        public bool Enabled { get { return true; } }

        /// <summary>雪面比格顶略高一点，避免和地形顶面共面闪面</summary>
        // ★ 2026-10-25：原来和林下绿片都是 0.012 ⇒ 两者完全共面，雪把绿片盖掉了（用户实测"看不到绿格"）。
        // 现在雪压到 0.006、林下绿片抬到 0.022：雪 → 绿片的顺序是固定的，绿永远在最上面。
        private const float Lift = 0.006f;
        /// <summary>坡度阈值（每格宽的高度差）：超过这个坡度就挂不住雪</summary>
        private const float StepDrop = 0.55f;
        /// <summary>满铺半径（比格略小，留出格缝，六边形才读得出来）</summary>
        private const float MaxRadius = 0.90f;
        /// <summary>格间距离（pointy-top：水平 √3、竖向 1.5 格宽）</summary>
        private const float CellW = 1.7320508f;
        /// <summary>明暗分档数</summary>
        private const int Tiers = 5;
        /// <summary>脊/窝判定：与邻居平均高差超过「高度跨度 × 这个系数」才算</summary>
        private const float ReliefBand = 0.055f;

        /// <summary>雪的明暗阶梯：0 = 最暗（沟窝），4 = 最亮（山脊/高处近白）</summary>
        /// <remarks>
        /// 2026-10-31 整体提亮：原来 0 档 (126,146,162) 是偏蓝的深灰，
        /// 反射率只有 0.49~0.64 —— 煤油灯照上去只会「变暖变亮」，变不成白雪。
        /// 现在最低档也有 0.72，起伏还在，但不再像积了脏东西。
        /// </remarks>
        private static readonly Color32[] SnowRamp = new Color32[]
        {
            new Color32(170, 186, 200, 255),
            new Color32(198, 212, 224, 255),
            new Color32(222, 234, 242, 255),
            new Color32(240, 247, 251, 255),
            new Color32(252, 254, 255, 255),
        };

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];

            float span = Mathf.Max(0.001f, data.MaxHeight - data.MinHeight);
            int skipped = 0;

            // 按群落统计（只做 Console 体检用，不影响画面）
            int ruleCount = (set.biome != null && set.biome.rules != null) ? set.biome.rules.Length : 0;
            int[] biomeTotal = new int[ruleCount];
            int[] biomeSnow = new int[ruleCount];

            // ---------- 第一趟：决定谁有雪、雪片多大 ----------
            var idx = new List<int>();
            var rad = new List<float>();
            var bankFlag = new List<bool>();
            var core = new ForestCoreMap(data, set);

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver || c.IsLake) continue;   // 水面自己有冰面，别盖雪

                int bIdx = c.Biome;
                bool bOk = bIdx >= 0 && bIdx < ruleCount;
                if (bOk) biomeTotal[bIdx]++;

                // 水岸留白：紧贴河/湖的陆格铺近白大雪片 —— 给水镶一圈亮边。
                // 否则深绿植被直接贴到水边，青色水面被夹在暗背景里读成一道黑缝。
                bool bank = false;
                if (c.Neighbours != null)
                {
                    for (int bi = 0; bi < c.Neighbours.Length; bi++)
                    {
                        MapCell w;
                        if (!byIndex.TryGetValue(c.Neighbours[bi], out w)) continue;
                        if (w.IsRiver || w.IsLake) { bank = true; break; }
                    }
                }

                // 森林格：树越稀 → 越容易露雪；密林里雪基本被树冠压住（用户 2026-10-26）
                bool forestSpeck = false;
                uint hf2 = (uint)c.Index * 2654435761u;
                if (c.Terrain == 3 && !bank)
                {
                    float minF = set.tree.treeMinForest;
                    float dens = Mathf.Clamp01((c.Forest - minF) / Mathf.Max(0.01f, 1f - minF));
                    float pct = Mathf.Lerp(60f, 14f, dens);   // 稀林 60% ~ 密林 14%（2026-10-26 要求雪斑更大胆）
                    forestSpeck = ((hf2 >> 11) % 100u) < (uint)pct && !core.IsCore(c);   // 密林核心不露残雪
                    if (!forestSpeck) { skipped++; continue; }
                }

                // 坡度 = 六个邻居里最大的 |高差| / 格距
                float slope = 0f;
                if (c.Neighbours != null)
                {
                    for (int n = 0; n < c.Neighbours.Length; n++)
                    {
                        MapCell nb;
                        if (!byIndex.TryGetValue(c.Neighbours[n], out nb)) continue;
                        float dx = nb.X - c.X, dz = nb.Z - c.Z;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist < 1e-4f) dist = CellW;
                        float s = Mathf.Abs(nb.Height - c.Height) / dist;
                        if (s > slope) slope = s;
                    }
                }

                // 雪挂不住的临界坡度：★ 这个数从 PcgSettings 读，必须跟着地图尺寸走。
                //   原来这里写死 1.0 / 山 0.55 —— 那是配 64×64 的（全图坡度 p50 就到 1.1）。
                //   128×128 坡度整体减半（p50 0.27 / p90 0.63）⇒ 1.0 等于全图都不超阈值，
                //   除陡山以外每格都铺满雪，群落的地面色全被盖住（用户 2026-10-30 实测反馈）。
                float thr = c.Terrain == 0 ? set.snow.snowMaxSlopeMountain : set.snow.snowMaxSlope;
                if (thr <= 0.001f) thr = 0.001f;
                if (!bank && slope >= thr) { skipped++; continue; } // 陡：雪挂不住，露岩（水岸例外）

                // 群落削减积雪（2026-10-30）：温泉 snowCover=0 一格雪都不留、冻沼/碎石坡留大半底色。
                // ★ 2026-10-31 回到【整格抽签】。用户原话：「我要的就是原本那个整格子抽签啊，
                //   现在这片雪全变成灰绿色的……在苔原上对于一个格子雪有 50% 的概率覆盖它，
                //   剩下就是不覆盖」。中间试过一轮低频噪声成片，结果是"整片露苔原、一格雪都没有"
                //   —— 那不是他要的交叉感，噪声只适合做「大片过渡」，做不了「格与格的交织」。
                //   snowCover = 这格被雪盖住的概率；snowFull = 抽中之后用【整格白】的比例
                //   （0 = 格心小雪圆片，1 = 贴满整格；苔原要的就是贴满）。
                BiomeRule snowRule = set.biome != null ? set.biome.RuleOf(c.Biome) : null;
                bool fullSnow = false;
                if (!bank && !forestSpeck)
                {
                    float cover = snowRule != null ? Mathf.Clamp01(snowRule.snowCover) : 1f;
                    // ★ 2026-10-31 密度调制：整格抽签保证「格与格交织」，但固定概率会让整片雪一样密
                    //   （用户实录：「50% 有点均匀了」）。先把这个点的低频噪声重新映射到 0~1（q），
                    //   再拿 q 放大/缩小这一带的覆盖概率 ⇒ 一片近乎全白、另一片只剩零星几格，
                    //   而格子之间仍然【独立抽签】，边界是格子交织出来的，不是硬拼的雪原。
                    //   n 实际落在 0.32~0.68（四条正弦叠加、σ≈0.18），所以映射区间取 0.32→0、0.68→1。
                    //   系数 0.12 + 1.76q 的均值正好 1.0 ⇒ 平均密度仍等于 snowCover。
                    float q = Mathf.Clamp01((MapUtils.GroundNoise(c.X, c.Z) - 0.32f) / 0.36f);
                    float coverLocal = Mathf.Clamp01(cover * (0.12f + 1.76f * q));
                    if (coverLocal < 0.999f && ((hf2 >> 5) % 1000u) >= (uint)(coverLocal * 1000f)) { skipped++; continue; }
                    float full = snowRule != null ? Mathf.Clamp01(snowRule.snowFull) : 0f;
                    fullSnow = full > 0.0001f && ((hf2 >> 19) % 100u) < (uint)(full * 100f);
                }

                float k = 1f - slope / thr;                          // 1 = 平地, 0 = 临界陡
                // 2026-10-30：雪片半径可缩（snowRadiusScale）。默认 0.82 ⇒ 缓坡每格露出边缘一圈，
                // 格缝里透出底下群落的地面色 —— 用户"大部分地方被雪盖住"的那口气就出在这里。
                float maxR = MaxRadius * Mathf.Clamp(set.snow.snowRadiusScale, 0.4f, 1.1f);
                float radius = Mathf.Lerp(maxR * 0.55f, maxR, k);
                // 林隙雪占满整格（0.96~1.00 的外接圆半径，几乎贴格边）
                if (forestSpeck) radius = 0.96f + ((hf2 >> 17) % 6u) * 0.008f;
                if (bank) radius = 0.94f;                            // 水岸亮边：整格铺满
                if (fullSnow) radius = 0.97f + ((hf2 >> 19) % 5u) * 0.006f;   // 整格白：贴到格边

                if (bOk) biomeSnow[bIdx]++;
                idx.Add(i);
                rad.Add(radius);
                bankFlag.Add(bank);
            }

            // ---------- 第二趟：按【高度分位数】切五档，保证五档都有雪 ----------
            var hs = new float[idx.Count];
            for (int n = 0; n < idx.Count; n++) hs[n] = data.Cells[idx[n]].Height;
            var sorted = (float[])hs.Clone();
            System.Array.Sort(sorted);

            var cuts = new float[Tiers - 1];
            for (int t = 0; t < cuts.Length; t++)
            {
                int p = Mathf.Clamp((int)(sorted.Length * (t + 1) / (float)Tiers), 0, sorted.Length - 1);
                cuts[t] = sorted[p];
            }

            var tierCount = new int[Tiers];
            var mb = new MeshBuilder();

            for (int n = 0; n < idx.Count; n++)
            {
                MapCell c = data.Cells[idx[n]];

                int tier = 0;
                for (int t = 0; t < cuts.Length; t++)
                {
                    if (c.Height >= cuts[t]) tier = t + 1;
                }

                // 脊 / 窝：和六个邻居的平均高比 —— 高 = 脊提一档，低 = 窝压一档（纯地形，不看光）
                float sum = 0f;
                int cnt = 0;
                if (c.Neighbours != null)
                {
                    for (int m = 0; m < c.Neighbours.Length; m++)
                    {
                        MapCell nb;
                        if (!byIndex.TryGetValue(c.Neighbours[m], out nb)) continue;
                        sum += nb.Height;
                        cnt++;
                    }
                }
                if (cnt > 0)
                {
                    float rel = c.Height - sum / cnt;
                    if (rel > span * ReliefBand) tier += 1;
                    else if (rel < -span * ReliefBand) tier -= 1;
                }
                tier = Mathf.Clamp(tier, 0, Tiers - 1);
                if (bankFlag[n]) tier = Tiers - 1;   // 水岸留白：一律最亮档
                tierCount[tier]++;

                // 每格再叠一点明度抖动，避免大片同色看起来像贴了色块
                float jit = 0.95f + 0.05f * ((c.Index * 7919) % 5) / 4f;
                Color32 col = SnowRamp[tier];
                Color32 tint = new Color32(
                    (byte)Mathf.Clamp(col.r * jit, 0f, 255f),
                    (byte)Mathf.Clamp(col.g * jit, 0f, 255f),
                    (byte)Mathf.Clamp(col.b * jit, 0f, 255f),
                    (byte)255);
                if (paletteBlend > 0)
                {
                    // A small unfolded board needs a continuous snow field.
                    // Preserve coverage, relief and shore facts; only compress the palette.
                    float height = Mathf.InverseLerp(data.MinHeight, data.MaxHeight, c.Height);
                    var quietSnow = Color.Lerp(new Color(.84f, .88f, .90f),
                        new Color(.90f, .93f, .95f), height);
                    tint = Color.Lerp(tint, quietSnow, paletteBlend);
                }
                mb.Tint(tint);
                mb.AddHexDisc(c.X, c.Height + Lift, c.Z, rad[n]);
            }

            var root = ctx.CreateChild("[PCG积雪]");
            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 1)
                    ? ctx.TerrainMats[1] : null;   // 借「雪原」材质的白色底
                TerrainLayer.Attach(root.transform, "积雪面", mb, mat);
            }

            Debug.Log(string.Format("[PCG] 积雪层完成：铺 {0} 格 / 陡崖裸岩 {1} 格（明暗档 0:{2} 1:{3} 2:{4} 3:{5} 4:{6}）",
                idx.Count, skipped, tierCount[0], tierCount[1], tierCount[2], tierCount[3], tierCount[4]));

            // 按群落报「实际铺雪 / 候选格数」，一眼看出 snowCover 有没有真的生效。
            // ★ 判据：苔原应当 ≈ 25%，若打出 90%+ 说明规则没读到（biome 没算 / 资产没重置）。
            if (set.biome != null && set.biome.rules != null && biomeTotal != null)
            {
                var sb = new System.Text.StringBuilder("[PCG] 各群落铺雪比例：");
                for (int r = 0; r < set.biome.rules.Length; r++)
                {
                    if (biomeTotal[r] < 20) continue;   // 太少的群落不占版面
                    float pct = biomeSnow[r] * 100f / biomeTotal[r];
                    sb.Append(string.Format("\n  {0} {1}/{2} = {3:F0}% (snowCover {4:F2})",
                        set.biome.rules[r].name, biomeSnow[r], biomeTotal[r], pct, set.biome.rules[r].snowCover));
                }
                Debug.Log(sb.ToString());
            }
            return root;
        }
    }
}
