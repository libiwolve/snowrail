// =============================================================================
//  ExpeditionTerrainField.cs —— 在已生成节点的基础上铺地形（纯算法）
//  归属：Scripts/Exploration/
//
//  顺序（用户口径）：**先生成节点，再在已有节点基础上生成地形**。
//  所以这里只接收节点列表，不自己造点。
//
//  做法（v2，2026-10-24 重写）：
//    ① 低频噪声场 + 节点势场（森林节点 +，雪原节点 −）叠加成 signed field；
//    ② 按「目标林地占比」反解阈值（不是拍脑袋定 0.5），保证占比落在规则区间；
//    ③ 域扭曲（domain warp）把边界揉成有机曲线 —— 旧版看起来是直线楔形，
//       原因是噪声频率太低（噪声在整张图上只跨了 2 个格），这次一并修掉；
//    ④ 节点站台 / 纸边雪带 / 起点终点空地先“钉死”，再做多数投票平滑、
//       碎斑吞并、斑块数合并 —— 每一步之后都把“钉死”的区域重新盖回去。
//
//  ★ 仍然是纯 C#（不 using UnityEngine），200 个种子可以离线跑断言。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public static class ExpeditionTerrainField
    {
        private struct Lcg
        {
            private uint _s;
            public Lcg(int seed) { _s = seed == 0 ? 0x85EBCA6Bu : (uint)seed; }
            public uint NextU() { _s = _s * 1664525u + 1013904223u; return _s; }
            public float Next01() => (NextU() >> 8) / 16777216f;
        }

        // ------------------------------------------------------------------
        //  ① 给每颗节点分配 biome
        // ------------------------------------------------------------------
        /// <summary>
        /// 给每颗节点分配一个 biome。
        /// 起点/终点是语义锚点（营地 / 风口），固定为规则里的 StartBiome / GoalBiome；
        /// 其余节点用哈希做 50/50，保证同 seed + 同节点数稳定，并且两种地形都出现。
        /// </summary>
        public static ExpeditionBiome[] AssignNodeBiomes(int seed, IList<ExpeditionNodeSpec> nodes,
                                                         ExpeditionTerrainRules rules)
        {
            int count = nodes != null ? nodes.Count : 0;
            var result = new ExpeditionBiome[Math.Max(0, count)];
            var isPinned = new bool[result.Length];
            int forest = 0, snow = 0;

            for (int i = 0; i < result.Length; i++)
            {
                ExpeditionBiome b;
                if (nodes[i].IsStart) { b = rules.Biome.StartBiome; isPinned[i] = true; }
                else if (nodes[i].IsGoal) { b = rules.Biome.GoalBiome; isPinned[i] = true; }
                else b = FallbackBiome(seed, i);

                result[i] = b;
                if (b == ExpeditionBiome.Forest) forest++; else snow++;
            }

            // 至少各有一颗，否则整张图只有一种地形。优先翻中间的、没被钉死的节点。
            if (result.Length >= 2)
            {
                if (forest == 0) FlipOne(result, isPinned, ExpeditionBiome.Forest, seed);
                if (snow == 0) FlipOne(result, isPinned, ExpeditionBiome.Snow, seed);
            }
            return result;
        }

        private static void FlipOne(ExpeditionBiome[] biomes, bool[] pinned, ExpeditionBiome want, int seed)
        {
            int start = Math.Abs(seed) % biomes.Length;
            for (int k = 0; k < biomes.Length; k++)
            {
                int i = (start + k) % biomes.Length;
                if (pinned[i] || biomes[i] == want) continue;
                biomes[i] = want;
                return;
            }
        }

        /// <summary>没有沙盘事实时的兜底（旧版 50/50 哈希）：同 seed + 同序号稳定。</summary>
        public static ExpeditionBiome FallbackBiome(int seed, int index)
        {
            uint h = (uint)(seed * 2654435761u) ^ (uint)((index + 1) * 0x9E3779B9u);
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
            return (h & 0xFFFF) < 0x8000 ? ExpeditionBiome.Forest : ExpeditionBiome.Snow;
        }

        // ------------------------------------------------------------------
        //  ② 生成 biome 网格
        // ------------------------------------------------------------------
        /// <summary>
        /// 生成 w×h 的 biome 网格（行优先，[y*w + x]；y=0 是地图南边 z=-L/2）。
        /// 返回值即“每个格子是什么地形”，交给表现层去烘焙。
        /// </summary>
        public static byte[] BuildBiomeGrid(
            IList<ExpeditionNodeSpec> nodes,
            ExpeditionBiome[] nodeBiomes,
            int w, int h,
            float mapWidth, float mapLength,
            int seed,
            ExpeditionTerrainRules rules)
        {
            w = Math.Max(8, w);
            h = Math.Max(8, h);
            int n = w * h;

            if (nodes == null || nodes.Count == 0 || nodeBiomes == null || nodeBiomes.Length == 0)
            {
                var flat = new byte[n];
                for (int i = 0; i < n; i++) flat[i] = (byte)ExpeditionBiome.Snow;
                return flat;
            }

            float halfW = mapWidth * 0.5f;
            float halfL = mapLength * 0.5f;

            // —— 场：噪声 + 节点势场 ——
            var field = BuildField(nodes, nodeBiomes, w, h, mapWidth, mapLength, seed, rules);

            // —— 钉死区：纸边雪带 / 起点终点空地 / 节点站台 ——
            var forced = BuildForcedMask(nodes, nodeBiomes, w, h, halfW, halfL,
                                         mapWidth, mapLength, rules);

            // —— 阈值反解 + 形态学清理；占比越界就微调目标再来一次 ——
            float target = rules.Biome.TargetForestShare;
            byte[] grid = null;
            for (int iter = 0; iter < 3; iter++)
            {
                grid = BuildOnce(field, forced, w, h, target, rules);
                float share = ForestShare(grid);
                if (share < rules.Biome.MinForestShare)
                {
                    target += (rules.Biome.MinForestShare - share) + 0.02f;
                }
                else if (share > rules.Biome.MaxForestShare)
                {
                    target -= (share - rules.Biome.MaxForestShare) + 0.02f;
                }
                else break;

                target = Math.Max(0.05f, Math.Min(0.95f, target));
            }

            // 最后再钉一次：碎斑吞并/合并可能动到站台和纸边
            ApplyForced(grid, forced);
            EnsureBothBiomes(grid, w, h, nodes, rules);
            return grid;
        }

        /// <summary>
        /// 沙盘事实模式：基底网格由 PcgExplorationContext 采样得到（0=开阔地 1=林地），
        /// 这里只钉死节点站台，不再按目标占比反解阈值 —— 地貌由沙盘决定，规则无权改写。
        /// </summary>
        public static byte[] BuildBiomeGridFromBase(
            IList<ExpeditionNodeSpec> nodes,
            ExpeditionBiome[] nodeBiomes,
            int w, int h,
            float mapWidth, float mapLength,
            ExpeditionTerrainRules rules,
            byte[] baseGrid)
        {
            w = Math.Max(8, w);
            h = Math.Max(8, h);
            int n = w * h;
            var grid = new byte[n];
            if (baseGrid != null && baseGrid.Length == n) Array.Copy(baseGrid, grid, n);
            else for (int i = 0; i < n; i++) grid[i] = (byte)ExpeditionBiome.Snow;

            if (nodes == null || nodes.Count == 0 || nodeBiomes == null || nodeBiomes.Length == 0)
                return grid;

            var forced = BuildForcedMask(nodes, nodeBiomes, w, h,
                mapWidth * 0.5f, mapLength * 0.5f, mapWidth, mapLength, rules);
            ApplyForced(grid, forced);
            return grid;
        }

        private static float[] BuildField(IList<ExpeditionNodeSpec> nodes, ExpeditionBiome[] biomes,
                                          int w, int h, float mapWidth, float mapLength,
                                          int seed, ExpeditionTerrainRules rules)
        {
            var field = new float[w * h];
            float halfW = mapWidth * 0.5f;
            float halfL = mapLength * 0.5f;

            // 3 个八度的值噪声；每层格点数不同，避免对齐
            var fbm = new FbmNoise(seed ^ 0x5F3759DF, rules.Biome.NoiseOctaves, 32);
            var warpNoise = new FbmNoise(seed ^ 0x27D4EB2F, 2, 16);

            float scale = Math.Max(0.02f, rules.Biome.WarpScale);
            float amp = rules.Biome.WarpAmplitude;
            float sigma = Math.Max(0.25f, rules.Biome.StampRadius * 0.9f);
            float twoSigma2 = 2f * sigma * sigma;

            for (int y = 0; y < h; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;

                    // 域扭曲：用更低频的噪声把查询点推偏 → 边界不再是 Voronoi 直线
                    float ox = (warpNoise.Sample(wx * scale * 0.42f + 13.7f,
                                                 wz * scale * 0.42f + 5.1f) - 0.5f) * amp;
                    float oz = (warpNoise.Sample(wx * scale * 0.42f - 8.3f,
                                                 wz * scale * 0.42f + 21.9f) - 0.5f) * amp;

                    float f = fbm.Sample((wx + ox) * scale, (wz + oz) * scale);

                    // 林带偏置：中段更容易长林子（横向林线），避免森林只在纸边
                    float belt = (wz - rules.Biome.ForestBeltCenterZ) / Math.Max(0.5f, rules.Biome.ForestBeltSigmaZ);
                    f += rules.Biome.ForestBeltWeight * (float)Math.Exp(-belt * belt);

                    // 节点势场：森林节点把周围的场推高，雪原节点压低。
                    // 4σ 以外忽略，省掉大部分 exp。
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        float dx = wx - nodes[i].X;
                        float dz = wz - nodes[i].Z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 > twoSigma2 * 8f) continue;
                        float sign = biomes[i] == ExpeditionBiome.Forest ? 1f : -1f;
                        f += sign * 1.35f * (float)Math.Exp(-d2 / twoSigma2);
                    }

                    field[y * w + x] = f;
                }
            }
            return field;
        }

        /// <summary>
        /// 钉死区：-1 = 自由；0 = 必须雪原；1 = 必须林地。
        /// 顺序很重要：纸边 → 起点/终点空地 → 节点站台（站台最后盖，保证节点不落在边界上）。
        /// </summary>
        private static sbyte[] BuildForcedMask(IList<ExpeditionNodeSpec> nodes, ExpeditionBiome[] biomes,
                                               int w, int h, float halfW, float halfL,
                                               float mapWidth, float mapLength,
                                               ExpeditionTerrainRules rules)
        {
            var forced = new sbyte[w * h];
            for (int i = 0; i < forced.Length; i++) forced[i] = -1;

            float band = rules.Biome.EdgeSnowBand;
            float startR = rules.Node.StartClearingRadius;
            float goalR = rules.Node.GoalClearingRadius;

            for (int y = 0; y < h; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    int idx = y * w + x;

                    // 纸边雪带
                    float edgeDist = Math.Min(Math.Min(wx + halfW, halfW - wx),
                                              Math.Min(wz + halfL, halfL - wz));
                    if (edgeDist < band) { forced[idx] = 0; continue; }

                    // 起点 / 终点空地
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (!nodes[i].IsStart && !nodes[i].IsGoal) continue;
                        float r = nodes[i].IsStart ? startR : goalR;
                        float dx = wx - nodes[i].X, dz = wz - nodes[i].Z;
                        if (dx * dx + dz * dz < r * r) { forced[idx] = 0; break; }
                    }
                }
            }

            // 节点站台（最后盖）
            float stamp = rules.Biome.StampRadius;
            for (int i = 0; i < nodes.Count; i++)
            {
                sbyte want = (sbyte)(biomes[i] == ExpeditionBiome.Forest ? 1 : 0);
                StampDisc(forced, w, h, halfW, halfL, mapWidth, mapLength,
                          nodes[i].X, nodes[i].Z, stamp, want);
            }
            return forced;
        }

        private static void StampDisc(sbyte[] forced, int w, int h, float halfW, float halfL,
                                      float mapWidth, float mapLength,
                                      float cx, float cz, float radius, sbyte value)
        {
            float r2 = radius * radius;
            int x0 = Math.Max(0, (int)((cx - radius + halfW) / mapWidth * w) - 1);
            int x1 = Math.Min(w - 1, (int)((cx + radius + halfW) / mapWidth * w) + 1);
            int y0 = Math.Max(0, (int)((cz - radius + halfL) / mapLength * h) - 1);
            int y1 = Math.Min(h - 1, (int)((cz + radius + halfL) / mapLength * h) + 1);

            for (int y = y0; y <= y1; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    float dx = wx - cx, dz = wz - cz;
                    if (dx * dx + dz * dz <= r2) forced[y * w + x] = value;
                }
            }
        }

        private static byte[] BuildOnce(float[] field, sbyte[] forced, int w, int h,
                                        float targetShare, ExpeditionTerrainRules rules)
        {
            int n = w * h;
            int forcedForest = 0, forcedSnow = 0;
            for (int i = 0; i < n; i++)
            {
                if (forced[i] == 1) forcedForest++;
                else if (forced[i] == 0) forcedSnow++;
            }

            int freeCount = n - forcedForest - forcedSnow;
            int wantForest = (int)Math.Round(Math.Max(0f, Math.Min(1f, targetShare)) * n);
            int freeForest = Math.Max(0, Math.Min(freeCount, wantForest - forcedForest));

            // 阈值：自由格里取第 freeForest 大的场值
            float threshold = float.MaxValue;
            if (freeCount > 0 && freeForest > 0)
            {
                var free = new float[freeCount];
                int k = 0;
                for (int i = 0; i < n; i++) if (forced[i] < 0) free[k++] = field[i];
                Array.Sort(free);
                int idx = freeCount - freeForest;
                if (idx < 0) idx = 0;
                if (idx >= freeCount) idx = freeCount - 1;
                threshold = free[idx];
            }

            var grid = new byte[n];
            for (int i = 0; i < n; i++)
            {
                if (forced[i] >= 0) grid[i] = (byte)forced[i];
                else grid[i] = field[i] >= threshold ? (byte)ExpeditionBiome.Forest : (byte)ExpeditionBiome.Snow;
            }

            ApplyForced(grid, forced);

            for (int p = 0; p < rules.Biome.SmoothPasses; p++)
            {
                Smooth(grid, w, h);
                ApplyForced(grid, forced);
            }

            // 碎斑吞并 → 斑块数合并；每一步之后把钉死区盖回去
            RemoveSmallComponents(grid, w, h, rules.Biome.MinSpeckShare);
            ApplyForced(grid, forced);
            MergeExcessPatches(grid, w, h, rules.Biome.MaxPatchesPerBiome);
            ApplyForced(grid, forced);

            return grid;
        }

        private static void ApplyForced(byte[] grid, sbyte[] forced)
        {
            for (int i = 0; i < grid.Length; i++)
                if (forced[i] >= 0) grid[i] = (byte)forced[i];
        }

        public static float ForestShare(byte[] grid)
        {
            if (grid == null || grid.Length == 0) return 0f;
            int f = 0;
            for (int i = 0; i < grid.Length; i++) if (grid[i] != 0) f++;
            return (float)f / grid.Length;
        }

        /// <summary>多数投票平滑：去掉噪点，让同种地形连成片。</summary>
        private static void Smooth(byte[] grid, int w, int h)
        {
            var copy = (byte[])grid.Clone();
            int[] count = new int[2];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    count[0] = count[1] = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = y + dy; if (yy < 0 || yy >= h) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx; if (xx < 0 || xx >= w) continue;
                            count[copy[yy * w + xx]]++;
                        }
                    }
                    grid[y * w + x] = (byte)(count[1] > count[0] ? 1 : 0);
                }
            }
        }

        /// <summary>把面积小于 minShare 的连通斑块翻成另一种地形（碎点/碎斑清理）。</summary>
        private static void RemoveSmallComponents(byte[] grid, int w, int h, float minShare)
        {
            if (minShare <= 0f) return;
            int n = w * h;
            int minCells = Math.Max(1, (int)Math.Floor(minShare * n));
            var visited = new bool[n];
            var stack = new Stack<int>();
            var comp = new List<int>();

            for (int i = 0; i < n; i++)
            {
                if (visited[i]) continue;
                byte value = grid[i];
                comp.Clear();
                stack.Clear();
                stack.Push(i);
                visited[i] = true;

                while (stack.Count > 0)
                {
                    int a = stack.Pop();
                    comp.Add(a);
                    int ay = a / w, ax = a % w;
                    for (int k = 0; k < 4; k++)
                    {
                        int bx = ax + (k == 0 ? 1 : k == 1 ? -1 : 0);
                        int by = ay + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (bx < 0 || bx >= w || by < 0 || by >= h) continue;
                        int b = by * w + bx;
                        if (visited[b] || grid[b] != value) continue;
                        visited[b] = true;
                        stack.Push(b);
                    }
                }

                if (comp.Count < minCells)
                {
                    byte flipped = (byte)(value == 0 ? 1 : 0);
                    for (int c = 0; c < comp.Count; c++) grid[comp[c]] = flipped;
                }
            }
        }

        /// <summary>每种 biome 的斑块数超过上限时，把最小的那块并进对面。</summary>
        private static void MergeExcessPatches(byte[] grid, int w, int h, int maxPatches)
        {
            for (int guard = 0; guard < 24; guard++)
            {
                var comps = CollectComponents(grid, w, h);
                int snowCount = 0, forestCount = 0;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i].Value == 0) snowCount++; else forestCount++;
                }
                if (snowCount <= maxPatches && forestCount <= maxPatches) return;

                byte over = forestCount > maxPatches ? (byte)1 : (byte)0;
                int smallest = -1;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i].Value != over) continue;
                    if (smallest < 0 || comps[i].Cells.Count < comps[smallest].Cells.Count) smallest = i;
                }
                if (smallest < 0) return;

                byte flipped = (byte)(over == 0 ? 1 : 0);
                var cells = comps[smallest].Cells;
                for (int c = 0; c < cells.Count; c++) grid[cells[c]] = flipped;
            }
        }

        private struct Component
        {
            public byte Value;
            public List<int> Cells;
        }

        private static List<Component> CollectComponents(byte[] grid, int w, int h)
        {
            int n = w * h;
            var visited = new bool[n];
            var result = new List<Component>();
            var stack = new Stack<int>();

            for (int i = 0; i < n; i++)
            {
                if (visited[i]) continue;
                byte value = grid[i];
                var cells = new List<int>();
                stack.Clear();
                stack.Push(i);
                visited[i] = true;
                while (stack.Count > 0)
                {
                    int a = stack.Pop();
                    cells.Add(a);
                    int ay = a / w, ax = a % w;
                    for (int k = 0; k < 4; k++)
                    {
                        int bx = ax + (k == 0 ? 1 : k == 1 ? -1 : 0);
                        int by = ay + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (bx < 0 || bx >= w || by < 0 || by >= h) continue;
                        int b = by * w + bx;
                        if (visited[b] || grid[b] != value) continue;
                        visited[b] = true;
                        stack.Push(b);
                    }
                }
                result.Add(new Component { Value = value, Cells = cells });
            }
            return result;
        }

        /// <summary>保证雪原与林地都出现（否则整张图只有一种地形，没有可读性）。</summary>
        private static void EnsureBothBiomes(byte[] grid, int w, int h,
                                             IList<ExpeditionNodeSpec> nodes,
                                             ExpeditionTerrainRules rules)
        {
            bool hasSnow = false, hasForest = false;
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i] == 0) hasSnow = true; else hasForest = true;
                if (hasSnow && hasForest) return;
            }

            // 找不到某种地形：挑一颗中间节点，在它周围强行种一块
            int mid = 0;
            float best = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float d = nodes[i].X * nodes[i].X + nodes[i].Z * nodes[i].Z;
                if (d < best) { best = d; mid = i; }
            }

            float halfW = rules.Node.MapWidth * 0.5f;
            float halfL = rules.Node.MapLength * 0.5f;
            var forced = new sbyte[grid.Length];
            for (int i = 0; i < forced.Length; i++) forced[i] = -1;
            StampDisc(forced, w, h, halfW, halfL, rules.Node.MapWidth, rules.Node.MapLength,
                      nodes[mid].X, nodes[mid].Z, Math.Max(rules.Biome.StampRadius, 1.4f),
                      (sbyte)(hasSnow ? 1 : 0));
            ApplyForced(grid, forced);
        }

        // ==================================================================
        //  噪声
        // ==================================================================
        /// <summary>多八度值噪声（周期平铺，双线性 + smoothstep 插值）。</summary>
        private sealed class FbmNoise
        {
            private readonly ValueNoise2D[] _layers;
            private readonly float[] _freq;
            private float _norm;

            public FbmNoise(int seed, int octaves, int baseSize)
            {
                octaves = Math.Max(1, Math.Min(6, octaves));
                _layers = new ValueNoise2D[octaves];
                _freq = new float[octaves];
                _norm = 0f;
                float amp = 1f;
                for (int i = 0; i < octaves; i++)
                {
                    _layers[i] = ValueNoise2D.Create(seed + i * 1013, baseSize << i, baseSize << i);
                    _freq[i] = 1f + i * 1.03f;   // 1, 2.03, 3.06…（不取整数倍，避免格点对齐）
                    _norm += amp;
                    amp *= 0.5f;
                }
            }

            public float Sample(float x, float y)
            {
                float sum = 0f, amp = 1f;
                for (int i = 0; i < _layers.Length; i++)
                {
                    sum += _layers[i].Sample(x * _freq[i], y * _freq[i]) * amp;
                    amp *= 0.5f;
                }
                return sum / _norm;
            }
        }

        private sealed class ValueNoise2D
        {
            private readonly float[] _v;
            private readonly int _w, _h;

            private ValueNoise2D(int w, int h, float[] v) { _w = w; _h = h; _v = v; }

            public static ValueNoise2D Create(int seed, int w, int h)
            {
                var rng = new Lcg(seed);
                var v = new float[w * h];
                for (int i = 0; i < v.Length; i++) v[i] = rng.Next01();
                return new ValueNoise2D(w, h, v);
            }

            public float Sample(float x, float y)
            {
                int x0 = FloorMod((int)Math.Floor(x), _w);
                int y0 = FloorMod((int)Math.Floor(y), _h);
                int x1 = (x0 + 1) % _w, y1 = (y0 + 1) % _h;
                float fx = x - (float)Math.Floor(x);
                float fy = y - (float)Math.Floor(y);
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);

                float a = _v[y0 * _w + x0] * (1 - fx) + _v[y0 * _w + x1] * fx;
                float b = _v[y1 * _w + x0] * (1 - fx) + _v[y1 * _w + x1] * fx;
                return a * (1 - fy) + b * fy;
            }

            private static int FloorMod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
        }
    }
}
