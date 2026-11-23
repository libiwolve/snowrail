// =============================================================================
//  ExpeditionNodeField.cs —— 外出探险节点布局生成（纯算法，不引用 UnityEngine）
//  归属：Scripts/Exploration/（探险子系统自己的生成层）
//
//  为什么单独拆出来：
//    和 Map 子系统的 HexTerrainField 一样，**不碰引擎**才能离线跑断言。
//    同一个 seed 必须给出逐位相同的结果 —— 用户要求「相同下车上下文生成相同图形」，
//    所以这里只用自带的 LCG，不依赖 System.Random / Time / 场景顺序。
//
//  布局语言：杀戮尖塔式卷轴 · 横版全景（2026-10-24 用户拍板）
//    第 0 层 = 起点（1 个节点），第 N-1 层 = 终点（1 个节点），中间每层 1~4 个。
//    x 从 -halfWidth（起点，左侧）递增到 +halfWidth（终点，右侧），层内沿 z 铺开。
//    这样 16:9 一屏能看全整条路线（旧竖版 11.5×18 一屏只看到 44%）。
//
//  ★ 2026-11-09 改成杀戮尖塔式分层 DAG：
//    · 单根 → 单终点；边只连相邻层（x 递增），绝不跨层。
//    · 每层按 z 排序后，下一层的连边是**单调区间**：源 i 的区间右端 ≤ 源 i+1 的左端
//      （允许共享同一个目标）。这样直线画出来不会交叉，玩家看到的是清晰的分叉/汇合。
//    · 每个中间节点至少 1 条入边、1 条出边；根/终点自然满足。
//    · 为什么不用「最近邻连边」：最近邻会让 A→b、B→a 这种交叉随机出现，
//      路线一多就糊成一团；单调区间从构造上消灭交叉，不靠事后修。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    /// <summary>生成出来的一颗节点（索引指向返回列表，方便建边）。</summary>
    public struct ExpeditionNodeSpec
    {
        /// <summary>稳定 Node_ID（如 "N03"）。后续分配事件就认这个。</summary>
        public string Id;
        public int Layer;
        public int IndexInLayer;
        public float X;
        public float Z;
        public bool IsStart;
        public bool IsGoal;
        /// <summary>邻居在列表里的下标（而不是 Id），避免字符串查表。</summary>
        public int[] Links;
    }

    /// <summary>生成参数。想调手感就改这里，别改算法。</summary>
    [Serializable]
    public struct ExpeditionNodeConfig
    {
        public int Seed;
        public int Layers;
        public int MinPerLayer;
        public int MaxPerLayer;
        public float MapWidth;
        public float MapLength;
        public float MarginX;
        public float MarginZ;
        public float MinSpacing;
        /// <summary>任意两个节点的最小距离（跨层也要满足，校验器 R02 认这条）。</summary>
        public float AnySpacing;
        /// <summary>每层推进轴（横版 = X）的随机抖动，0 = 严格等距。</summary>
        public float LayerJitterZ;
        /// <summary>相邻层「第二条连边」的保留概率（0=只留保证连通的第一条，1=全连）。</summary>
        public float LinkChance;

        public static ExpeditionNodeConfig Default(int seed = 20261024)
        {
            return new ExpeditionNodeConfig
            {
                Seed = seed,
                Layers = 4,
                MinPerLayer = 3,
                MaxPerLayer = 4,
                MapWidth = 25.46f,
                MapLength = 16.26f,
                MarginX = 3.2f,
                MarginZ = 2.4f,
                MinSpacing = 2.0f,
                AnySpacing = 2.0f,
                LayerJitterZ = 0.2f,
                LinkChance = 0.65f,
            };
        }
    }

    public static class ExpeditionNodeField
    {
        /// <summary>小而确定的线性同余发生器（跨平台逐位一致）。</summary>
        private struct Lcg
        {
            private uint _s;
            public Lcg(int seed) { _s = seed == 0 ? 0x9E3779B9u : (uint)seed; }
            public uint NextU()
            {
                _s = _s * 1664525u + 1013904223u;
                return _s;
            }
            /// <summary>[0,1)</summary>
            public float Next01() => (NextU() >> 8) / 16777216f;
            /// <summary>[a,b)</summary>
            public float Range(float a, float b) => a + (b - a) * Next01();
            public int Range(int a, int b) => a + (int)(NextU() % (uint)Math.Max(1, b - a));
        }

        public static List<ExpeditionNodeSpec> Generate(ExpeditionNodeConfig cfg)
        {
            if (cfg.Layers < 3) cfg.Layers = 3;
            if (cfg.MinPerLayer < 1) cfg.MinPerLayer = 1;
            if (cfg.MaxPerLayer < cfg.MinPerLayer) cfg.MaxPerLayer = cfg.MinPerLayer;

            var rng = new Lcg(cfg.Seed);
            var nodes = new List<ExpeditionNodeSpec>(cfg.Layers * cfg.MaxPerLayer);
            var layers = new List<List<int>>(cfg.Layers);

            // ★ 横版：推进轴 = X（长边），层内铺开轴 = Z（短边）
            float halfAdvance = Math.Max(0.5f, cfg.MapWidth * 0.5f - cfg.MarginX);
            float halfSpread = Math.Max(0.5f, cfg.MapLength * 0.5f - cfg.MarginZ);
            float layerGap = cfg.Layers > 1 ? (halfAdvance * 2f) / (cfg.Layers - 1) : 0f;
            // x 抖动不能把相邻层压进 AnySpacing；留 0.35 的余量，宁可抖动小一点。
            float xJitter = Math.Min(cfg.LayerJitterZ,
                                     Math.Max(0f, (layerGap - cfg.AnySpacing) * 0.35f));

            for (int layer = 0; layer < cfg.Layers; layer++)
            {
                bool isStart = layer == 0;
                bool isGoal = layer == cfg.Layers - 1;

                int count;
                if (isStart || isGoal) count = 1;
                else if (layer == 1) count = rng.Range(cfg.MinPerLayer, Math.Min(cfg.MaxPerLayer, 3) + 1);
                else count = rng.Range(cfg.MinPerLayer, cfg.MaxPerLayer + 1);

                float t = (float)layer / (cfg.Layers - 1);
                float x = -halfAdvance + t * (halfAdvance * 2f);
                if (!isStart && !isGoal && xJitter > 0.0001f)
                    x += rng.Range(-xJitter, xJitter);

                // 层内 z：先按槽位均分，再加小于 0.16 槽宽的抖动；排序后就是玩家的从上到下顺序
                var zs = new List<float>(count);
                if (count == 1)
                {
                    zs.Add(0f);
                }
                else
                {
                    float span = halfSpread * 2f;
                    float slot = span / count;
                    float jitter = Math.Min(0.35f, slot * 0.16f);
                    float last = -halfSpread - slot;
                    for (int i = 0; i < count; i++)
                    {
                        float z = -halfSpread + (i + 0.5f) * slot;
                        z += rng.Range(-jitter, jitter);
                        z = Clamp(z, -halfSpread, halfSpread);
                        // 抖动后仍要保证同层有一个下限间距
                        float minZ = last + Math.Max(0.01f, cfg.MinSpacing * 0.9f);
                        if (z < minZ) z = minZ;
                        z = Clamp(z, -halfSpread, halfSpread);
                        zs.Add(z);
                        last = z;
                    }
                }
                zs.Sort();

                var layerIndices = new List<int>(count);
                for (int i = 0; i < zs.Count; i++)
                {
                    var spec = new ExpeditionNodeSpec
                    {
                        Id = string.Empty,          // 最后统一编号
                        Layer = layer,
                        IndexInLayer = i,
                        X = x,
                        Z = zs[i],
                        IsStart = isStart,
                        IsGoal = isGoal,
                        Links = Array.Empty<int>(),
                    };
                    nodes.Add(spec);
                    layerIndices.Add(nodes.Count - 1);
                }
                layers.Add(layerIndices);
            }

            AssignIds(nodes, layers);
            BuildStsEdges(nodes, layers, cfg, ref rng);
            return nodes;
        }

        /// <summary>
        /// 杀戮尖塔式连边：根 → 第一层全部；中间层按 z 排序做单调区间；最后一层全部 → 终点。
        /// 单调区间 = 源 i 的目标集合右端 ≤ 源 i+1 的目标集合左端（可共享端点）⇒ 无交叉。
        /// </summary>
        public static void Reconnect(List<ExpeditionNodeSpec> nodes, ExpeditionNodeConfig cfg)
        {
            nodes.Sort((a,b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : a.Z.CompareTo(b.Z));
            var layers = new List<List<int>>();
            for (int layer=0;layer<cfg.Layers;layer++)
            {
                var indices=new List<int>();
                for(int i=0;i<nodes.Count;i++)if(nodes[i].Layer==layer)indices.Add(i);
                layers.Add(indices);
            }
            var rng=new Lcg(cfg.Seed);
            AssignIds(nodes,layers);BuildStsEdges(nodes,layers,cfg,ref rng);
        }

        private static void BuildStsEdges(List<ExpeditionNodeSpec> nodes, List<List<int>> layers,
                                          ExpeditionNodeConfig cfg, ref Lcg rng)
        {
            var links = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) links[i] = new List<int>();

            // 根：发散到第一层全部节点（2~3 个）
            for (int k = 0; k < layers[1].Count; k++)
                AddEdge(links, layers[0][0], layers[1][k]);

            // 中间层：相邻层之间做单调连边；最后一跳直接全部连到终点
            for (int layer = 1; layer < layers.Count - 1; layer++)
            {
                var src = layers[layer];
                var dst = layers[layer + 1];

                if (dst.Count == 1)
                {
                    for (int i = 0; i < src.Count; i++)
                        AddEdge(links, src[i], dst[0]);
                    continue;
                }

                ConnectMonotone(links, src, dst, cfg.LinkChance, ref rng);
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                var s = nodes[i];
                s.Links = links[i].ToArray();
                nodes[i] = s;
            }
        }

        /// <summary>
        /// 把 src（按 z 升序）连到 dst（按 z 升序）：每个 src 至少一条出边，每个 dst 至少一条入边，
        /// 且任意跨层边对都不交叉。
        /// </summary>
        private static void ConnectMonotone(List<int>[] links, List<int> src, List<int> dst,
                                            float linkChance, ref Lcg rng)
        {
            int n = src.Count, m = dst.Count;
            if (n == 0 || m == 0) return;

            var lo = new int[n];
            var hi = new int[n];
            for (int i = 0; i < n; i++) { lo[i] = m; hi[i] = -1; }

            // ① 每个目标 j 先挂到源 floor(j*n/m)：源/目标都按 z 排序，所以天然单调，且覆盖全部目标。
            for (int j = 0; j < m; j++)
            {
                int i = (int)((long)j * n / m);
                if (i >= n) i = n - 1;
                if (lo[i] == m) lo[i] = j;
                hi[i] = j;
            }

            // ② 空源补一个目标（源多于目标时会出现），保证每个源都有出边。
            for (int i = 0; i < n; i++)
            {
                if (hi[i] >= 0) continue;
                lo[i] = hi[i] = Math.Min(i, m - 1);
            }

            // ③ 整理成单调区间；跨源重叠只允许共享端点（相等），不允许 hi[i] > lo[i+1]。
            for (int i = 1; i < n; i++)
            {
                if (lo[i] < lo[i - 1]) lo[i] = lo[i - 1];
                if (hi[i] < hi[i - 1]) hi[i] = hi[i - 1];
                if (hi[i] < lo[i]) hi[i] = lo[i];
                if (hi[i] >= m) hi[i] = m - 1;
                if (lo[i] > hi[i]) lo[i] = hi[i];
            }
            for (int i = 0; i < n - 1; i++)
            {
                if (hi[i] > lo[i + 1]) hi[i] = lo[i + 1];
                if (hi[i] < lo[i]) hi[i] = lo[i];
            }

            // ④ 额外选择：若源 i 只有 1 个目标，而下一个源正好从「i+1 的下一个目标」开始，
            //    就让 i 也连到那个共享目标（端点相等，仍然不交叉），多一条分叉选择。
            for (int i = 0; i < n - 1; i++)
            {
                if (hi[i] - lo[i] != 0) continue;
                if (hi[i] + 1 >= m) continue;
                if (hi[i] + 1 == lo[i + 1]) hi[i] = hi[i] + 1;
            }

            // ⑤ 概率连边：第一条（lo）永远保留，保证每个源有出边；
            //    其余候选目标按 LinkChance 保留。只在目标还有别的入边时才允许丢，
            //    保证每个目标仍被覆盖、图仍连通；丢边不会引入交叉（只是单调边的子集）。
            var indeg = new int[m];
            for (int i = 0; i < n; i++)
                for (int j = lo[i]; j <= hi[i] && j < m; j++)
                    indeg[j]++;

            float chance = linkChance;
            if (chance < 0f) chance = 0f;
            if (chance > 1f) chance = 1f;

            for (int i = 0; i < n; i++)
            {
                int a = src[i];
                AddEdge(links, a, dst[lo[i]]);   // 第一条必留
                for (int j = lo[i] + 1; j <= hi[i] && j < m; j++)
                {
                    if (indeg[j] > 1 && rng.Next01() > chance)
                    {
                        indeg[j]--;
                        continue;
                    }
                    AddEdge(links, a, dst[j]);
                }
            }
        }

        private static void AddEdge(List<int>[] links, int a, int b)
        {
            if (links[a].Contains(b)) return;
            links[a].Add(b);
            if (!links[b].Contains(a)) links[b].Add(a);
        }

        private static void AssignIds(List<ExpeditionNodeSpec> nodes, List<List<int>> layers)
        {
            // 按「层 → 层内序号」顺序编号，保证同 seed 下 Node_ID 逐位一致。
            int n = 1;
            foreach (var layer in layers)
                foreach (var idx in layer)
                {
                    var s = nodes[idx];
                    s.Id = "N" + n.ToString("D2");
                    nodes[idx] = s;
                    n++;
                }
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        // ------------------------------------------------------------------
        /// <summary>
        /// 交叉边计数：只统计相邻层、且两端都不相同的边对。
        /// 由于连边是单调区间构造的，正常应为 0；校验器拿它兜底。
        /// </summary>
        public static int CountCrossings(IList<ExpeditionNodeSpec> nodes)
        {
            if (nodes == null) return 0;
            int count = 0;
            int n = nodes.Count;

            for (int a = 0; a < n; a++)
            {
                var sa = nodes[a];
                if (sa.Links == null) continue;
                int nextLayer = sa.Layer + 1;

                for (int ka = 0; ka < sa.Links.Length; ka++)
                {
                    int b = sa.Links[ka];
                    if (b <= a || b >= n) continue;
                    if (nodes[b].Layer != nextLayer) continue;

                    for (int c = a + 1; c < n; c++)
                    {
                        var sc = nodes[c];
                        if (sc.Layer != sa.Layer || sc.Links == null) continue;
                        for (int kc = 0; kc < sc.Links.Length; kc++)
                        {
                            int d = sc.Links[kc];
                            if (d <= c || d >= n) continue;
                            if (nodes[d].Layer != nextLayer) continue;
                            if (b == d) continue;
                            if ((sa.Z - sc.Z) * (nodes[b].Z - nodes[d].Z) < -0.0001f) count++;
                        }
                    }
                }
            }
            return count;
        }

        /// <summary>连通性 + 交叉自检：从起点能到所有点、所有点都能到终点、且无交叉边。</summary>
        public static bool Validate(List<ExpeditionNodeSpec> nodes, out string reason)
        {
            reason = null;
            if (nodes == null || nodes.Count == 0) { reason = "空图"; return false; }

            int start = -1, goal = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].IsStart) start = i;
                if (nodes[i].IsGoal) goal = i;
                if (nodes[i].Links == null)
                {
                    reason = nodes[i].Id + " 缺少连线列表";
                    return false;
                }
                foreach (int linkedNode in nodes[i].Links)
                {
                    if (linkedNode < 0 || linkedNode >= nodes.Count)
                    {
                        reason = nodes[i].Id + " 的连线目标索引越界：" + linkedNode;
                        return false;
                    }
                }
            }
            if (start < 0) { reason = "没有起点"; return false; }
            if (goal < 0) { reason = "没有终点"; return false; }

            var seen = new bool[nodes.Count];
            var q = new Queue<int>();
            q.Enqueue(start); seen[start] = true;
            while (q.Count > 0)
            {
                int a = q.Dequeue();
                foreach (var b in nodes[a].Links)
                    if (!seen[b]) { seen[b] = true; q.Enqueue(b); }
            }
            for (int i = 0; i < nodes.Count; i++)
                if (!seen[i]) { reason = "起点到不了 " + nodes[i].Id; return false; }

            // 反向：所有点都要能到终点
            var rev = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) rev[i] = new List<int>();
            for (int i = 0; i < nodes.Count; i++)
                foreach (var b in nodes[i].Links) rev[b].Add(i);

            var seen2 = new bool[nodes.Count];
            var q2 = new Queue<int>();
            q2.Enqueue(goal); seen2[goal] = true;
            while (q2.Count > 0)
            {
                int a = q2.Dequeue();
                foreach (var b in rev[a])
                    if (!seen2[b]) { seen2[b] = true; q2.Enqueue(b); }
            }
            for (int i = 0; i < nodes.Count; i++)
                if (!seen2[i]) { reason = nodes[i].Id + " 到不了终点"; return false; }

            int crossings = CountCrossings(nodes);
            if (crossings > 0) { reason = "存在 " + crossings + " 条交叉边"; return false; }

            return true;
        }
    }
}
