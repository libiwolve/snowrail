using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 聚落判定：给人住的地方定级（0 = 没人 / 1 = 村 / 2 = 镇 / 3 = 城）。
    /// 算法本体在这，所有旋钮都在 `PcgSettlement.asset`。
    ///
    /// 原始设计（`snowrail\Docs\pcg-prototype\PCG-上下文包.md` 第 151~160 行）：
    ///   宜居分   = 水 + 资源 + 平坦 + 避风（各带权重）
    ///   人气     = 低频噪声（尺度 7~9 格）
    ///   定居强度 = 宜居分 × 人气
    ///   → 分位数阈值切二值图 → 连通域 = 一个聚落 → 圆核平滑去毛刺 → 按面积分级
    ///
    /// ★ 关键：**不是逐格打分选点**。先有一片连续的「人愿意住」的场，聚落由阈值和连通域自己切出来。
    /// 用户原话：「先有人定居，才有运输需求，才修铁轨」—— 站点不是地形好的地方，是人聚起来的地方。
    ///
    /// 顺序：① 到水面距离 → ② 坡度 → ③ 宜居分 → ④ 人气噪声 → ⑤ 定居强度 → ⑥ 分位阈值
    ///       → ⑦ 圆核平滑 → ⑧ 连通域 + 面积过滤 → ⑨ 按面积分级 → ⑩ 写回 + 统计
    /// </summary>
    public static class PcgSettlement
    {
        public static void Apply(MapData data, PcgSettlementSettings set)
        {
            if (data == null || set == null || !set.applyOnLoad) return;

            MapCell[] cells = data.Cells;
            int n = cells.Length;
            if (n == 0) return;

            var byIndex = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++) byIndex[cells[i].Index] = i;

            // ---------- ① 到水面距离（BFS，和 TreeLayer 同一把尺子） ----------
            var wd = new int[n];
            for (int i = 0; i < n; i++) wd[i] = -1;
            var queue = new Queue<int>(256);
            for (int i = 0; i < n; i++)
            {
                if (!cells[i].IsRiver && !cells[i].IsFlatWet) continue;
                wd[i] = 0;
                queue.Enqueue(i);
            }
            int reach = Mathf.Max(1, Mathf.CeilToInt(set.waterRange));
            while (queue.Count > 0)
            {
                int u = queue.Dequeue();
                if (wd[u] >= reach) continue;
                int[] nb = cells[u].Neighbours;
                if (nb == null) continue;
                for (int k = 0; k < nb.Length; k++)
                {
                    int j;
                    if (!byIndex.TryGetValue(nb[k], out j)) continue;
                    if (wd[j] >= 0) continue;
                    wd[j] = wd[u] + 1;
                    queue.Enqueue(j);
                }
            }

            // ---------- ② 坡度：六邻居里的最大高差 ÷ 格距 ----------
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
                        if (dist < 0.0001f) dist = 1.7320508f;
                        float sv = Mathf.Abs(o.Height - c.Height) / dist;
                        if (sv > smax) smax = sv;
                    }
                }
                slope[i] = smax;
            }

            // ---------- ③ 宜居分 ----------
            float wWater = Mathf.Max(0f, set.weightWater);
            float wFlat = Mathf.Max(0f, set.weightFlat);
            float wWood = Mathf.Max(0f, set.weightWood);
            float wWind = Mathf.Max(0f, set.weightWind);
            float wSum = wWater + wFlat + wWood + wWind;
            float waterRange = Mathf.Max(1f, set.waterRange);
            float flatSlope = Mathf.Max(0.01f, set.flatSlope);
            float woodRef = Mathf.Max(0.01f, set.woodRef);

            var livable = new float[n];
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                if (c.IsRiver) continue;                        // 河 / 湖都不住人

                float s = 0f;
                if (wWater > 0f && wd[i] >= 0)
                {
                    // 平方衰减：只有真正挨着水的才高分。线性衰减会让整片低地一起沾光，聚落连成一条带。
                    float q = wd[i] / waterRange;
                    s += wWater * (1f / (1f + q * q * 8f));
                }

                if (wFlat > 0f)
                {
                    float fs = Mathf.Clamp01(1f - slope[i] / flatSlope);
                    if (c.Flat) fs = Mathf.Clamp01(fs + set.flatBonus);
                    s += wFlat * fs;
                }

                // 资源：这一版只认「木」（森林场）。鹿 / 农地两层以后接进来改这里。
                if (wWood > 0f) s += wWood * Mathf.Clamp01(c.Forest / woodRef);

                // 避风：风向 + 遮挡度场还没做，权重默认 0，这里留位。
                if (wWind > 0f) s += wWind * 0f;

                livable[i] = wSum > 0.0001f ? Mathf.Clamp01(s / wSum) : 0f;
            }

            // ---------- ④/⑤ 人气噪声 × 宜居分 = 定居强度 ----------
            var settle = new float[n];
            float popFloor = Mathf.Clamp01(set.popFloor);
            float scale = Mathf.Max(0.001f, data.CellW) * Mathf.Max(1f, set.popScale);
            for (int i = 0; i < n; i++)
            {
                if (cells[i].IsRiver) continue;
                float pop = PopNoise(cells[i].X, cells[i].Z, scale, set.popSeed);
                pop = Mathf.Pow(pop, Mathf.Max(0.1f, set.popPower));   // 幂次拉高对比度：只有峰值处才成团
                pop = popFloor + (1f - popFloor) * pop;
                settle[i] = livable[i] * pop;
            }

            // ---------- ⑥ 分位数阈值（★ 固定阈值换地图尺寸就崩） ----------
            var land = new List<float>(n);
            for (int i = 0; i < n; i++)
            {
                if (cells[i].IsRiver) continue;
                land.Add(settle[i]);
            }
            if (land.Count == 0) return;
            land.Sort();
            int cut = Mathf.Clamp(Mathf.FloorToInt(land.Count * Mathf.Clamp(set.threshold, 0.5f, 0.99f)),
                                  0, land.Count - 1);
            float thr = land[cut];
            float p50 = land[land.Count / 2];

            var occupied = new bool[n];
            for (int i = 0; i < n; i++) occupied[i] = !cells[i].IsRiver && settle[i] > thr;

            // ---------- ⑦' 腐蚀：切断只有 1 格宽的「桥」，聚落才会是团不是带 ----------
            occupied = Erode(occupied, cells, byIndex, set.erodePasses);

            // ---------- ⑦ 圆核平滑（吃掉 1 格毛刺，让边界是圆的） ----------
            occupied = Smooth(occupied, cells, byIndex, set.smoothPasses);

            // ---------- ⑧ 连通域 + 面积过滤、⑨ 按面积分级 ----------
            var level = new int[n];
            var seen = new bool[n];
            var stack = new Stack<int>(256);
            var blob = new List<int>(256);
            var blobs = new List<List<int>>(32);

            for (int start = 0; start < n; start++)
            {
                if (seen[start] || !occupied[start]) continue;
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
                        if (seen[j] || !occupied[j]) continue;
                        seen[j] = true;
                        stack.Push(j);
                    }
                }
                blobs.Add(new List<int>(blob));
            }

            int minV = Mathf.Max(1, set.minVillageCells);
            int townAt = Mathf.Max(minV + 1, set.townCells);
            int capitalAt = Mathf.Max(townAt + 1, set.capitalCells);
            // blobs 已按面积从大到小排好。数量两种口径：
            //   ① cellsPerSettlement > 0 ⇒ 随陆地面积自动缩放（60656 格 ⇒ 15 个）
            //   ② 否则用固定的 maxSettlements（0 = 不限）
            int maxCount = set.maxSettlements;
            if (set.cellsPerSettlement > 0)
            {
                maxCount = Mathf.Max(1, land.Count / set.cellsPerSettlement);
            }
            int villages = 0, towns = 0, capitals = 0, covered = 0;

            // 先把够格（>= minV）的块收进来，再按排名分档 —— 否则「按绝对格数分档」会把
            // 一堆大小相近的块全判成同一级（实测 434/357/351/293/222 全 > 门槛 ⇒ 全是城）。
            var kept = new List<int>();
            for (int b = 0; b < blobs.Count; b++)
            {
                if (blobs[b].Count < minV) continue;
                kept.Add(b);
                if (maxCount > 0 && kept.Count >= maxCount) break;
            }

            int keptN = kept.Count;
            int capitalN = Mathf.Max(1, Mathf.RoundToInt(keptN * Mathf.Clamp01(set.capitalRatio)));
            int townN = Mathf.Max(capitalN, Mathf.RoundToInt(keptN * Mathf.Clamp01(set.townRatio)));

            for (int k = 0; k < keptN; k++)
            {
                List<int> one = blobs[kept[k]];
                int size = one.Count;
                // 排名在前 + 体格够大才算城/镇；排名够但太小会掉回下一级（20 格的小村子当不了城）
                int lv;
                if (k < capitalN && size >= capitalAt) lv = 3;
                else if (k < townN && size >= townAt) lv = 2;
                else lv = 1;
                if (lv == 3) capitals++;
                else if (lv == 2) towns++;
                else villages++;
                for (int u = 0; u < one.Count; u++) level[one[u]] = lv;
                covered += size;
            }

            for (int i = 0; i < n; i++) cells[i].Settlement = level[i];

            // ---------- ⑩ 统计 ----------
            Debug.Log(string.Format(
                "[PCG] 聚落：{0} 个（村 {1} / 镇 {2} / 城 {3}），覆盖 {4} 格（陆地 {5} 格的 {6:P0}）；" +
                "宜居分 p50={7:F2}，定居强度阈值 {8:F3}",
                villages + towns + capitals, villages, towns, capitals, covered, land.Count,
                (float)covered / Mathf.Max(1, land.Count), p50, thr));

            if (villages + towns + capitals == 0)
            {
                Debug.LogWarning("[PCG] 聚落一个都没成 —— 阈值太高或 minVillageCells 太大。" +
                                 "去 PcgSettlement.asset 把 threshold 调回 0.75，或把 minVillageCells 降到 6。");
            }
        }

        /// <summary>腐蚀：邻居里少于 2/3 是聚落就自己也不算了。专治「沿河的 1 格宽长条」。</summary>
        private static bool[] Erode(bool[] occ, MapCell[] cells, Dictionary<int, int> byIndex, int passes)
        {
            if (passes <= 0) return occ;

            int n = occ.Length;
            bool[] src = occ;
            var dst = new bool[n];

            for (int p = 0; p < passes; p++)
            {
                System.Array.Copy(src, dst, n);
                for (int i = 0; i < n; i++)
                {
                    if (!src[i]) continue;
                    int[] nb = cells[i].Neighbours;
                    if (nb == null || nb.Length == 0) continue;

                    int cnt = 0, total = 0;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb[k], out j)) continue;
                        total++;
                        if (src[j]) cnt++;
                    }
                    if (total > 0 && cnt * 3 < total * 2) dst[i] = false;
                }
                src = (bool[])dst.Clone();
            }
            return src;
        }

        /// <summary>圆核平滑：半数以上邻居有人 ⇒ 补进来；半数以下 ⇒ 判成毛刺去掉。</summary>
        private static bool[] Smooth(bool[] occ, MapCell[] cells, Dictionary<int, int> byIndex, int passes)
        {
            if (passes <= 0) return occ;

            int n = occ.Length;
            bool[] src = occ;
            var dst = new bool[n];

            for (int p = 0; p < passes; p++)
            {
                System.Array.Copy(src, dst, n);
                for (int i = 0; i < n; i++)
                {
                    int[] nb = cells[i].Neighbours;
                    if (nb == null || nb.Length == 0) continue;

                    int cnt = 0, total = 0;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!byIndex.TryGetValue(nb[k], out j)) continue;
                        total++;
                        if (src[j]) cnt++;
                    }
                    if (total == 0) continue;

                    if (src[i])
                    {
                        if (cnt * 2 < total) dst[i] = false;
                    }
                    else
                    {
                        if (cnt * 2 > total) dst[i] = true;
                    }
                }
                src = (bool[])dst.Clone();
            }
            return src;
        }

        /// <summary>人气场：两个八度的值噪声叠起来，尺度 8 格左右换一片「人多/人少」。</summary>
        private static float PopNoise(float x, float z, float scale, int seed)
        {
            float a = ValueNoise(x / scale, z / scale, seed);
            float b = ValueNoise(x / scale * 2.37f + 17.3f, z / scale * 2.37f + 5.9f, seed + 977);
            return Mathf.Clamp01(a * 0.65f + b * 0.35f);
        }

        private static float ValueNoise(float fx, float fz, int seed)
        {
            int x0 = Mathf.FloorToInt(fx);
            int z0 = Mathf.FloorToInt(fz);
            float tx = fx - x0;
            float tz = fz - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);
            float a = Hash01(x0, z0, seed);
            float b = Hash01(x0 + 1, z0, seed);
            float c = Hash01(x0, z0 + 1, seed);
            float d = Hash01(x0 + 1, z0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }

        private static float Hash01(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695040);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }
    }
}
