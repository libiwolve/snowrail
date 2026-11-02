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
//    第 0 层 = 起点（1 个节点），第 N-1 层 = 终点（1 个节点），中间每层 2~3 个。
//    x 从 -halfWidth（起点，左侧）递增到 +halfWidth（终点，右侧），层内沿 z 铺开。
//    这样 16:9 一屏能看全整条路线（旧竖版 11.5×18 一屏只看到 44%）。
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

        public static ExpeditionNodeConfig Default(int seed = 20261024)
        {
            return new ExpeditionNodeConfig
            {
                Seed = seed,
                Layers = 8,
                MinPerLayer = 2,
                MaxPerLayer = 3,
                MapWidth = 11.5f,
                MapLength = 18f,
                MarginX = 1.6f,
                MarginZ = 1.2f,
                MinSpacing = 2.0f,
                AnySpacing = 1.8f,
                LayerJitterZ = 0.35f,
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
            float halfAdvance = cfg.MapWidth * 0.5f - cfg.MarginX;
            float halfSpread = cfg.MapLength * 0.5f - cfg.MarginZ;

            for (int layer = 0; layer < cfg.Layers; layer++)
            {
                bool isStart = layer == 0;
                bool isGoal = layer == cfg.Layers - 1;
                float t = (float)layer / (cfg.Layers - 1);
                float baseX = -halfAdvance + t * (halfAdvance * 2f);
                float x = baseX + (isStart || isGoal ? 0f : rng.Range(-cfg.LayerJitterZ, cfg.LayerJitterZ));

                int count = (isStart || isGoal) ? 1 : rng.Range(cfg.MinPerLayer, cfg.MaxPerLayer + 1);
                var layerIndices = new List<int>(count);

                for (int i = 0; i < count; i++)
                {
                    float z;
                    if (count == 1)
                    {
                        // 起点/终点居中，允许极小偏移避免完全重合
                        z = isStart || isGoal ? 0f : rng.Range(-0.4f, 0.4f);
                    }
                    else
                    {
                        // 先把 z 均匀摊开，再加抖动；抖动后不满足最小间距就重试几次
                        float slot = (i + 0.5f) / count;
                        z = -halfSpread + slot * (halfSpread * 2f);
                        for (int attempt = 0; attempt < 12; attempt++)
                        {
                            float cand = z + rng.Range(-halfSpread * 0.18f, halfSpread * 0.18f);
                            cand = Clamp(cand, -halfSpread, halfSpread);
                            if (FarEnough(nodes, layerIndices, x, cand, cfg.MinSpacing)
                                && FarEnoughAll(nodes, x, cand, cfg.AnySpacing)) { z = cand; break; }
                        }
                    }

                    // 跨层也要拉开：横版层间距只有 ~2.1，z 对齐时会撞 1.8 的下限
                    if (!FarEnoughAll(nodes, x, z, cfg.AnySpacing))
                    {
                        z = Clamp(z + (rng.Next01() < 0.5f ? -0.45f : 0.45f), -halfSpread, halfSpread);
                    }

                    var spec = new ExpeditionNodeSpec
                    {
                        Id = string.Empty,          // 最后统一编号
                        Layer = layer,
                        IndexInLayer = i,
                        X = x,
                        Z = z,
                        IsStart = isStart,
                        IsGoal = isGoal,
                        Links = Array.Empty<int>(),
                    };
                    nodes.Add(spec);
                    layerIndices.Add(nodes.Count - 1);
                }
                layers.Add(layerIndices);
            }

            RelaxSpacing(nodes, halfAdvance, halfSpread, cfg.AnySpacing);
            AssignIds(nodes, layers);
            BuildEdges(nodes, layers, cfg);
            return nodes;
        }

        /// <summary>
        /// 松弛一遍最小间距：横版层距只有 ~2.1，抖动后偶尔会撞 2.05 的下限。
        /// 直接把过近的两个节点沿连线推开（各一半），再夹回纸边内，迭代到稳定。
        /// 放在建边之前，边仍然按最近的层内/跨层邻居连。
        /// </summary>
        private static void RelaxSpacing(List<ExpeditionNodeSpec> nodes,
                                         float halfX, float halfZ, float minSpacing)
        {
            if (nodes == null || nodes.Count < 2 || minSpacing <= 0f) return;
            float min2 = minSpacing * minSpacing;

            for (int iter = 0; iter < 24; iter++)
            {
                bool moved = false;
                for (int i = 0; i < nodes.Count; i++)
                {
                    for (int j = i + 1; j < nodes.Count; j++)
                    {
                        var a = nodes[i];
                        var b = nodes[j];
                        float dx = b.X - a.X, dz = b.Z - a.Z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= min2) continue;

                        float d = (float)Math.Sqrt(d2);
                        if (d < 0.0001f)
                        {
                            // 完全重合：按序号给一个确定方向
                            dx = (i % 3 - 1) * 0.01f + 0.01f;
                            dz = (j % 3 - 1) * 0.01f + 0.01f;
                            d = (float)Math.Sqrt(dx * dx + dz * dz);
                        }
                        float push = (minSpacing - d) * 0.5f + 0.001f;
                        float ux = dx / d, uz = dz / d;

                        a.X -= ux * push; a.Z -= uz * push;
                        b.X += ux * push; b.Z += uz * push;

                        a.X = Clamp(a.X, -halfX, halfX); a.Z = Clamp(a.Z, -halfZ, halfZ);
                        b.X = Clamp(b.X, -halfX, halfX); b.Z = Clamp(b.Z, -halfZ, halfZ);

                        nodes[i] = a; nodes[j] = b;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }

        // ------------------------------------------------------------------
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

        private static void BuildEdges(List<ExpeditionNodeSpec> nodes, List<List<int>> layers, ExpeditionNodeConfig cfg)
        {
            var links = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) links[i] = new List<int>();

            // ① 正向连边：每个节点连到下一层最近的一两个
            for (int layer = 0; layer < layers.Count - 1; layer++)
            {
                var cur = layers[layer];
                var next = layers[layer + 1];
                foreach (var a in cur)
                {
                    var ordered = new List<int>(next);
                    ordered.Sort((p, q) => Dist(nodes[a], nodes[p]).CompareTo(Dist(nodes[a], nodes[q])));
                    var s = nodes[a];
                    int take = Math.Min(ordered.Count, s.IsStart ? 2 : 2);
                    for (int i = 0; i < take; i++)
                    {
                        int b = ordered[i];
                        // 第二根只在距离不过分时保留，避免出现夸张的长斜线
                        if (i > 0 && Dist(nodes[a], nodes[b]) > cfg.MapLength * 0.55f) break;
                        AddEdge(links, a, b);
                    }
                }
            }

            // ② 补孤儿：下一层没人连进来的节点，从上一层最近的点补一条
            for (int layer = 1; layer < layers.Count; layer++)
            {
                var prev = layers[layer - 1];
                foreach (var b in layers[layer])
                {
                    if (HasIncoming(links, b)) continue;
                    int best = prev[0];
                    foreach (var a in prev)
                        if (Dist(nodes[a], nodes[b]) < Dist(nodes[best], nodes[b])) best = a;
                    AddEdge(links, best, b);
                }
            }

            // ③ 保证每个非终点节点至少有一条出边
            for (int layer = 0; layer < layers.Count - 1; layer++)
            {
                foreach (var a in layers[layer])
                {
                    if (links[a].Count > 0) continue;
                    int best = layers[layer + 1][0];
                    foreach (var b in layers[layer + 1])
                        if (Dist(nodes[a], nodes[b]) < Dist(nodes[a], nodes[best])) best = b;
                    AddEdge(links, a, best);
                }
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                var s = nodes[i];
                s.Links = links[i].ToArray();
                nodes[i] = s;
            }
        }

        private static void AddEdge(List<int>[] links, int a, int b)
        {
            if (links[a].Contains(b)) return;
            links[a].Add(b);
            if (!links[b].Contains(a)) links[b].Add(a);
        }

        private static bool HasIncoming(List<int>[] links, int b)
        {
            foreach (var l in links)
                if (l.Contains(b)) return true;
            return false;
        }

        private static float Dist(ExpeditionNodeSpec a, ExpeditionNodeSpec b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static bool FarEnoughAll(List<ExpeditionNodeSpec> nodes, float x, float z, float minSpacing)
        {
            if (minSpacing <= 0f) return true;
            float m2 = minSpacing * minSpacing;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].X - x, dz = nodes[i].Z - z;
                if (dx * dx + dz * dz < m2) return false;
            }
            return true;
        }

        private static bool FarEnough(List<ExpeditionNodeSpec> nodes, List<int> sameLayer,
                                      float x, float z, float minSpacing)
        {
            foreach (var idx in sameLayer)
            {
                float dx = nodes[idx].X - x, dz = nodes[idx].Z - z;
                if (dx * dx + dz * dz < minSpacing * minSpacing) return false;
            }
            return true;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        // ------------------------------------------------------------------
        /// <summary>连通性自检：从起点能到所有点，且所有点都能到终点。生成失败时返回 false。</summary>
        public static bool Validate(List<ExpeditionNodeSpec> nodes, out string reason)
        {
            reason = null;
            if (nodes == null || nodes.Count == 0) { reason = "空图"; return false; }

            int start = -1, goal = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].IsStart) start = i;
                if (nodes[i].IsGoal) goal = i;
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

            return true;
        }
    }
}
