using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 群落（biome）判定：给每格定一个「这是哪种自然景」。算法本体在这，所有旋钮都在 `PcgBiome.asset`。
    ///
    /// 判据三轴：温度（`PcgClimate` 算好写在 `cell.Temperature`）× 湿度（moi）× 森林（frst），
    /// 外加 terr 硬门槛、海拔、坡度上下限。规则按 priority 从高到低逐条试，**第一条全过的就是它**。
    /// 水面格（河 / 湖）不参与判定，编号保持 -1。
    ///
    /// 顺序：① 算坡度 → ② 逐格试规则 → ③ 多数票平滑 → ④ 写回 + 打统计。
    /// </summary>
    public static class PcgBiome
    {
        public static void Apply(MapData data, PcgBiomeSettings set)
        {
            if (data == null || set == null || !set.applyOnLoad) return;

            MapCell[] cells = data.Cells;
            int n = cells.Length;
            if (n == 0 || set.rules == null || set.rules.Length == 0) return;

            var byIndex = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++) byIndex[cells[i].Index] = i;

            // ---------- ① 坡度：六个邻居里的最大高差 ÷ 格距（和 TerrainLayer 同一把尺子） ----------
            var slope = new float[n];
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                float smax = 0f;
                int[] nb = c.Neighbours;
                if (nb != null)
                {
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb[k], out j)) continue;
                        MapCell o = cells[j];
                        float dx = o.X - c.X, dz = o.Z - c.Z;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist < 0.0001f) dist = 1.7320508f;      // 六边形格距，兜底用
                        float sv = Mathf.Abs(o.Height - c.Height) / dist;
                        if (sv > smax) smax = sv;
                    }
                }
                slope[i] = smax;
            }

            // ---------- ② 按优先级排好的规则序 ----------
            if (float.IsNaN(cells[0].Temperature))
            {
                Debug.LogWarning("[PCG] 温度场还没算过（PcgSettings.climate 没挂 PcgClimate.asset）——" +
                                 "温度门槛全部失效，群落只能按湿度/海拔/坡度分。");
            }
            int[] order = SortedRules(set.rules);
            if (order.Length == 0)
            {
                Debug.LogWarning("[PCG] 群落：一条规则都没开，全部格子保持未定。");
                return;
            }

            // ---------- ③ 逐格试规则 ----------
            float hmin = data.MinHeight;
            float hspan = Mathf.Max(0.001f, data.MaxHeight - data.MinHeight);
            var biome = new int[n];
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                biome[i] = -1;
                if (c.IsRiver) continue;                    // 河 / 湖都不参与（IsRiver 在湖格上也成立）
                float alt01 = Mathf.Clamp01((c.Height - hmin) / hspan);
                for (int k = 0; k < order.Length; k++)
                {
                    if (!Match(set.rules[order[k]], c, alt01, slope[i])) continue;
                    biome[i] = order[k];
                    break;
                }
            }

            // ---------- ④ 多数票平滑（吃掉 1 格碎斑） ----------
            int changed = Smooth(biome, cells, byIndex, set.smoothPasses, set.smoothVote);

            // ---------- ④' 小块合并（把「洒点」挤成「一片林」） ----------
            int merged = MergeSmallBlobs(biome, cells, byIndex, set);
            for (int i = 0; i < n; i++)
            {
                // 平滑和小块合并不能把温泉扩散到没有地热或水源的陆地。
                int b = biome[i];
                if (b >= 0 && !MatchesSource(set.rules[b], cells[i]))
                {
                    biome[i] = -1;
                    float alt01 = Mathf.Clamp01((cells[i].Height - hmin) / hspan);
                    foreach (int candidate in order)
                        if (Match(set.rules[candidate], cells[i], alt01, slope[i]))
                        {
                            biome[i] = candidate;
                            break;
                        }
                }
                cells[i].Biome = biome[i];
            }

            // ---------- ⑤ 统计 ----------
            var count = new int[set.rules.Length];
            int undecided = 0;
            for (int i = 0; i < n; i++)
            {
                int b = biome[i];
                if (b < 0) undecided++;
                else count[b]++;
            }

            var sb = new System.Text.StringBuilder(256);
            sb.Append("[PCG] 群落：");
            int listed = 0;
            for (int k = 0; k < order.Length; k++)
            {
                int idx = order[k];
                if (count[idx] == 0) continue;
                if (listed > 0) sb.Append(" / ");
                sb.Append(set.rules[idx].name).Append(' ').Append(count[idx]).Append(" 格");
                listed++;
            }
            if (undecided > 0)
            {
                if (listed > 0) sb.Append(" / ");
                sb.Append("水面 ").Append(undecided).Append(" 格");
            }
            sb.Append("；平滑改了 ").Append(changed).Append(" 格");
            if (merged > 0) sb.Append("，小块合并 ").Append(merged).Append(" 格");
            Debug.Log(sb.ToString());

            for (int k = 0; k < order.Length; k++)
            {
                int idx = order[k];
                if (count[idx] > 0) continue;
                Debug.LogWarning("[PCG] 群落「" + set.rules[idx].name + "」一格都没命中 —— 门槛太严，" +
                                 "或它的地盘被优先级更高的几条吃光了。去 PcgBiome.asset 放宽它，或把 priority 调高。");
            }
        }

        /// <summary>一条规则的全部门槛。任何一条不满足就 false（硬门槛，不做加权打分）。</summary>
        private static bool Match(BiomeRule r, MapCell c, float alt01, float slope)
        {
            if (r == null) return false;

            if (r.terrainMask != null && r.terrainMask.Length > 0)
            {
                bool ok = false;
                for (int k = 0; k < r.terrainMask.Length; k++)
                {
                    if (r.terrainMask[k] != c.Terrain) continue;
                    ok = true;
                    break;
                }
                if (!ok) return false;
            }

            // 温度没算过（NaN）时，这条门槛视为「满足」——别把所有格子都推给兜底
            float t = c.Temperature;
            if (!float.IsNaN(t) && (t < r.temperature.x || t > r.temperature.y)) return false;

            if (c.Moisture < r.moisture.x || c.Moisture > r.moisture.y) return false;
            if (alt01 < r.altitude.x || alt01 > r.altitude.y) return false;
            if (r.maxSlope > 0.0001f && slope > r.maxSlope) return false;
            if (r.minSlope > 0.0001f && slope < r.minSlope) return false;

            // 地热：温泉的成因是「有热 + 刚好有水」，不是温度积出来的
            //（2026-11-06 用户：「温泉的条件应该是根据地热决定的……因为我们有温泉所以那里温度才高」）
            return MatchesSource(r, c);
        }

        private static bool MatchesSource(BiomeRule rule, MapCell cell)
        {
            return (rule.minGeo <= 0.0001f || cell.Geo >= rule.minGeo)
                && (rule.maxWaterDist >= 99 || cell.WaterDist <= rule.maxWaterDist);
        }

        /// <summary>按 priority 降序排好的规则下标（同优先级按原表顺序，保证每次生成结果一样）。</summary>
        private static int[] SortedRules(BiomeRule[] rules)
        {
            var pick = new List<int>(rules.Length);
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i] != null && rules[i].enabled) pick.Add(i);
            }
            pick.Sort((a, b) =>
            {
                int d = rules[b].priority.CompareTo(rules[a].priority);
                return d != 0 ? d : a.CompareTo(b);
            });
            return pick.ToArray();
        }

        /// <summary>
        /// 多数票平滑：六邻居里某一群落的票占比够了，就改成本群落。多轮迭代、每轮基于上一轮结果算。
        /// 平票取编号小的，保证同一份数据每次生成结果完全一致。
        /// </summary>
        private static int Smooth(int[] biome, MapCell[] cells, Dictionary<int, int> byIndex,
                                 int passes, float vote)
        {
            if (passes <= 0) return 0;

            int n = biome.Length;
            var src = new int[n];
            var dst = new int[n];
            System.Array.Copy(biome, src, n);

            var tally = new Dictionary<int, int>(8);
            int changed = 0;

            for (int pass = 0; pass < passes; pass++)
            {
                System.Array.Copy(src, dst, n);
                for (int i = 0; i < n; i++)
                {
                    if (src[i] < 0 || cells[i].IsRiver) continue;
                    int[] nb = cells[i].Neighbours;
                    if (nb == null || nb.Length == 0) continue;

                    tally.Clear();
                    int total = 0;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb[k], out j)) continue;
                        int b = src[j];
                        if (b < 0) continue;
                        int v;
                        tally.TryGetValue(b, out v);
                        tally[b] = v + 1;
                        total++;
                    }
                    if (total == 0) continue;

                    int maxCount = 0;
                    foreach (KeyValuePair<int, int> kv in tally)
                    {
                        if (kv.Value > maxCount) maxCount = kv.Value;
                    }
                    int best = int.MaxValue;
                    foreach (KeyValuePair<int, int> kv in tally)
                    {
                        if (kv.Value == maxCount && kv.Key < best) best = kv.Key;
                    }
                    if (best == src[i] || best == int.MaxValue) continue;
                    if ((float)maxCount / total < vote) continue;

                    dst[i] = best;
                    changed++;
                }
                System.Array.Copy(dst, src, n);
            }

            System.Array.Copy(src, biome, n);
            return changed;
        }

        /// <summary>
        /// 小块合并：某条群落的连通片小于它自己的 minBlobCells，就整片改判成周围出现最多的那个群落。
        /// 治的是「洒点」——同一条群落被地形切成几十片小碎块时，画面上不是一片林子而是几十处斑点
        /// （2026-10-29 用户看图：「这个排布感觉稍微还差点意思」）。
        /// minBlobCells = 0 的群落整块跳过。平票取编号小的，保证同一份数据每次生成结果一致。
        /// </summary>
        private static int MergeSmallBlobs(int[] biome, MapCell[] cells, Dictionary<int, int> byIndex,
                                           PcgBiomeSettings set)
        {
            int n = biome.Length;
            var seen = new bool[n];
            var blob = new List<int>(64);
            var stack = new Stack<int>(64);
            var edge = new Dictionary<int, int>(8);
            int merged = 0;

            for (int start = 0; start < n; start++)
            {
                if (seen[start]) continue;
                int b = biome[start];
                if (b < 0)
                {
                    seen[start] = true;
                    continue;
                }

                // 先整块 BFS 出来（不管这条群落要不要合并，都要标记 seen，否则重复遍历很慢）
                blob.Clear();
                stack.Clear();
                stack.Push(start);
                seen[start] = true;
                while (stack.Count > 0)
                {
                    int u = stack.Pop();
                    blob.Add(u);
                    int[] nb = cells[u].Neighbours;
                    if (nb == null) continue;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb[k], out j)) continue;
                        if (seen[j] || biome[j] != b) continue;
                        seen[j] = true;
                        stack.Push(j);
                    }
                }

                BiomeRule rule = set.RuleOf(b);
                if (rule == null || rule.minBlobCells <= 0) continue;
                if (blob.Count >= rule.minBlobCells) continue;

                // 这块太小：数一圈周围的邻居群落，整片并给最多的那个
                edge.Clear();
                int bestCount = 0;
                for (int u = 0; u < blob.Count; u++)
                {
                    int[] nb2 = cells[blob[u]].Neighbours;
                    if (nb2 == null) continue;
                    for (int k = 0; k < nb2.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb2[k], out j)) continue;
                        int ob = biome[j];
                        if (ob < 0 || ob == b) continue;
                        int v;
                        edge.TryGetValue(ob, out v);
                        edge[ob] = v + 1;
                        if (v + 1 > bestCount) bestCount = v + 1;
                    }
                }
                if (bestCount == 0) continue;

                int target = int.MaxValue;
                foreach (KeyValuePair<int, int> kv in edge)
                {
                    if (kv.Value == bestCount && kv.Key < target) target = kv.Key;
                }
                if (target == int.MaxValue) continue;

                for (int u = 0; u < blob.Count; u++) biome[blob[u]] = target;
                merged += blob.Count;
            }

            return merged;
        }
    }
}
