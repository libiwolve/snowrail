using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 按温度场给每格算冰。原来这套算法写在 Python（`ice_v2.py`）里，改一个数就要重跑生成链路；
    /// 现在搬到 C#：参数量全在 `PcgClimateSettings` 资产里，Inspector 改完重新生成即可。
    ///
    /// 顺序：① 算温度场 → ② 湖（整湖定温 + 离岸圈数）→ ③ 河（温度 × 流速）→ ④ 平地积水。
    /// </summary>
    public static class PcgClimate
    {
        public static void Apply(MapData data, PcgClimateSettings set)
        {
            if (data == null || set == null) return;

            MapCell[] cells = data.Cells;
            int n = cells.Length;
            if (n == 0) return;

            // 注意：这里**不再**因为 applyOnLoad 为 false 就整段 return。
            // 温度场是群落判定的输入（PcgBiome 要用），关掉气候只关「改冰」那一段，温度照样写回。

            // ---------- 基础量：高差、归一化坐标 ----------
            float hmin = data.MinHeight, hmax = data.MaxHeight;
            float hspan = Mathf.Max(0.001f, hmax - hmin);

            var byIndex = new Dictionary<int, MapCell>(n);
            float xmin = float.MaxValue, xmax = float.MinValue, zmin = float.MaxValue, zmax = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                byIndex[c.Index] = c;
                if (c.X < xmin) xmin = c.X;
                if (c.X > xmax) xmax = c.X;
                if (c.Z < zmin) zmin = c.Z;
                if (c.Z > zmax) zmax = c.Z;
            }
            float xspan = Mathf.Max(0.001f, xmax - xmin);
            float zspan = Mathf.Max(0.001f, zmax - zmin);

            // ---------- 内陆性：离地图边界几格（边界 = 邻居不足 6 个） ----------
            var inland = new Dictionary<int, int>(n);
            var queue = new Queue<MapCell>();
            for (int i = 0; i < n; i++)
            {
                int[] nb = cells[i].Neighbours;
                if (nb == null || nb.Length < 6)
                {
                    inland[cells[i].Index] = 0;
                    queue.Enqueue(cells[i]);
                }
            }
            int inlandMax = 1;
            while (queue.Count > 0)
            {
                MapCell cur = queue.Dequeue();
                int dCur = inland[cur.Index];
                if (dCur > inlandMax) inlandMax = dCur;
                int[] nb = cur.Neighbours;
                if (nb == null) continue;
                for (int k = 0; k < nb.Length; k++)
                {
                    MapCell nbCell;
                    if (!byIndex.TryGetValue(nb[k], out nbCell) || inland.ContainsKey(nbCell.Index)) continue;
                    inland[nbCell.Index] = dCur + 1;
                    queue.Enqueue(nbCell);
                }
            }

            // ---------- ① 温度场 ----------
            var temp = new float[n];
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                float nx = (c.X - xmin) / xspan;
                float nz = (c.Z - zmin) / zspan;
                float hn = (c.Height - hmin) / hspan;
                int dIn;
                if (!inland.TryGetValue(c.Index, out dIn)) dIn = inlandMax;
                float inner = (float)dIn / Mathf.Max(1, inlandMax);

                float t = set.valleyTemp
                          - set.lapseRate * hn
                          + set.climateAmp * ClimateNoise(nx, nz, set.climateScale)
                          - set.inlandAmp * inner
                          + HotBonus(nx, nz, set.hotSpots);
                temp[i] = t;
                cells[i].Temperature = t;   // 写回给群落判定用（不受 applyOnLoad 影响）
            }

            // 温度已经算完并写回。下面开始「按温度改冰」——总开关关掉就到此为止。
            if (!set.applyOnLoad) return;

            for (int i = 0; i < n; i++) cells[i].Ice = set.KindOf(set.ColdOf(temp[i]));   // 先给个默认，后面按水体覆盖

            int lakeCells = 0, riverCells = 0, flatCells = 0;
            int[] hist = new int[4];

            // ---------- ② 湖：整湖定温 + 离岸圈数 ----------
            var visited = new bool[n];
            var lakeIndex = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++) lakeIndex[cells[i].Index] = i;

            var comp = new List<MapCell>();
            for (int i = 0; i < n; i++)
            {
                if (visited[i] || !cells[i].IsLake) continue;

                comp.Clear();
                var q = new Queue<int>();
                q.Enqueue(i);
                visited[i] = true;
                while (q.Count > 0)
                {
                    int cur = q.Dequeue();
                    comp.Add(cells[cur]);
                    int[] nb = cells[cur].Neighbours;
                    if (nb == null) continue;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!lakeIndex.TryGetValue(nb[k], out j) || visited[j] || !cells[j].IsLake) continue;
                        visited[j] = true;
                        q.Enqueue(j);
                    }
                }

                // 离岸圈数：贴岸（有非湖邻居）= 0 圈
                var ring = new Dictionary<int, int>(comp.Count);
                var qr = new Queue<MapCell>();
                var inLake = new HashSet<int>(comp.Count);
                for (int c = 0; c < comp.Count; c++) inLake.Add(comp[c].Index);
                for (int c = 0; c < comp.Count; c++)
                {
                    if (!TouchesNonLake(comp[c], inLake)) continue;
                    ring[comp[c].Index] = 0;
                    qr.Enqueue(comp[c]);
                }
                int maxRing = 0;
                while (qr.Count > 0)
                {
                    MapCell cur = qr.Dequeue();
                    int rCur = ring[cur.Index];
                    if (rCur > maxRing) maxRing = rCur;
                    int[] nb = cur.Neighbours;
                    if (nb == null) continue;
                    for (int k = 0; k < nb.Length; k++)
                    {
                        int j;
                        if (!lakeIndex.TryGetValue(nb[k], out j) || ring.ContainsKey(nb[k])) continue;
                        if (!inLake.Contains(nb[k])) continue;
                        ring[nb[k]] = rCur + 1;
                        qr.Enqueue(cells[j]);
                    }
                }

                // 整湖平均温度 + 每湖独有的抖动
                float tSum = 0f;
                for (int c = 0; c < comp.Count; c++)
                {
                    int j;
                    tSum += lakeIndex.TryGetValue(comp[c].Index, out j) ? temp[j] : 0f;
                }
                float tAvg = tSum / comp.Count;
                float jitter = set.lakeTempJitter * (Hash01(comp[0].Index, 0x5EED) * 2f - 1f);
                float cold = set.ColdOf(tAvg + jitter);
                int freezeRings = Mathf.RoundToInt(cold * (maxRing + Mathf.Max(0f, set.lakeRingExtra)));
                // ★ 2026-11-03：只有【大湖】保底留水洞 —— 面积 ≥ lakeOpenArea 才把冻圈压到最里面几圈之外。
                //   小湖该冻就冻实（小水洼就是一坨冰）；中湖走原来的公式，冻多深算多深。
                int openRings = comp.Count >= set.lakeOpenArea ? Mathf.Max(0, set.lakeOpenRings) : 0;
                if (openRings > 0) freezeRings = Mathf.Min(freezeRings, Mathf.Max(0, maxRing - openRings));

                for (int c = 0; c < comp.Count; c++)
                {
                    MapCell cell = comp[c];
                    int r;
                    if (!ring.TryGetValue(cell.Index, out r)) r = 0;

                    int kind;
                    if (comp.Count < set.smallLakeArea)
                    {
                        kind = cold >= 0.55f ? 3 : 2;            // 小水洼：不管圈数，冻实
                    }
                    else if (r <= freezeRings)
                    {
                        kind = cold >= set.snowAt ? 3 : 2;       // 冻到的圈：很冷是雪盖，否则冰盖
                    }
                    else if (r <= freezeRings + Mathf.Max(0, set.iceEdgeRings))
                    {
                        kind = 1;                                 // 冰缘过渡圈
                    }
                    else
                    {
                        kind = 0;                                 // 湖心：敞水
                    }

                    cell.Ice = kind;
                    hist[kind]++;
                    lakeCells++;
                }
            }

            // ---------- ③ 河：温度 × 流速 ----------
            float slopeN = hspan * Mathf.Max(0.001f, set.steepSlopeRatio);
            int steepSkip = 0;
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                if (c.Level <= 0) continue;

                float dh = 0f;
                MapCell downstream;
                if (c.Downstream >= 0 && byIndex.TryGetValue(c.Downstream, out downstream))
                {
                    dh = Mathf.Max(0f, c.Height - downstream.Height);
                }
                float sN = Mathf.Clamp01(dh / slopeN);
                float cold = set.ColdOf(temp[i]);

                int kind;
                if (sN > set.steepThreshold)
                {
                    kind = 0;                       // 急流：不冻
                    steepSkip++;
                }
                else
                {
                    float speed = Mathf.Sqrt(sN);
                    float f = cold * (1f - set.speedDamping * speed)
                              + (c.Level == 3 ? set.level3Bonus : 0f);
                    kind = set.KindOf(Mathf.Clamp01(f));
                }
                c.Ice = kind;
                hist[kind]++;
                riverCells++;
            }

            // ---------- ④ 平地积水 ----------
            for (int i = 0; i < n; i++)
            {
                MapCell c = cells[i];
                if (!c.IsFlatWet) continue;
                int kind = set.KindOf(Mathf.Clamp01(set.ColdOf(temp[i]) + set.flatWetBonus));
                c.Ice = kind;
                hist[kind]++;
                flatCells++;
            }

            // ---------- 统计（每次生成打一行，方便对比调参前后） ----------
            float tmin = float.MaxValue, tmax = float.MinValue;
            var sorted = new float[n];
            for (int i = 0; i < n; i++)
            {
                sorted[i] = temp[i];
                if (temp[i] < tmin) tmin = temp[i];
                if (temp[i] > tmax) tmax = temp[i];
            }
            System.Array.Sort(sorted);
            Debug.Log(string.Format(
                "[PCG] 气候：温度 {0:F1}~{1:F1}℃（中位 {2:F1}）；湖 {3} 格 / 河 {4} 格（急流不冻 {5}）/ 平地积水 {6} 格；" +
                "冰统计 敞水 {7} / 冰边 {8} / 冰盖 {9} / 雪盖 {10}",
                tmin, tmax, sorted[n / 2], lakeCells, riverCells, steepSkip, flatCells,
                hist[0], hist[1], hist[2], hist[3]));
        }

        private static bool TouchesNonLake(MapCell c, HashSet<int> inLake)
        {
            int[] nb = c.Neighbours;
            if (nb == null) return true;
            for (int k = 0; k < nb.Length; k++)
            {
                if (!inLake.Contains(nb[k])) return true;
            }
            return false;
        }

        /// <summary>三层 value noise（Mathf.PerlinNoise 是确定性的，不需要种子）。返回 -1~1。</summary>
        private static float ClimateNoise(float nx, float nz, float scale)
        {
            float s = Mathf.Max(0.001f, scale);
            float v = 0f;
            v += (Mathf.PerlinNoise(nx / s, nz / s) - 0.5f) * 1.00f;
            v += (Mathf.PerlinNoise(nx / (s * 0.44f), nz / (s * 0.44f)) - 0.5f) * 0.55f;
            v += (Mathf.PerlinNoise(nx / (s * 0.22f), nz / (s * 0.22f)) - 0.5f) * 0.25f;
            return v;
        }

        private static float HotBonus(float nx, float nz, IceHotSpot[] spots)
        {
            if (spots == null || spots.Length == 0) return 0f;
            float add = 0f;
            for (int i = 0; i < spots.Length; i++)
            {
                IceHotSpot s = spots[i];
                if (s == null || s.radius <= 0.0001f) continue;
                float dx = nx - s.position.x;
                float dz = nz - s.position.y;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d >= s.radius) continue;
                add += s.warmDegrees * (1f - d / s.radius);
            }
            return add;
        }

        /// <summary>确定性的 0~1 哈希（给"每个湖一点自己的抖动"用，不能用随机数，否则每次生成都不一样）。</summary>
        private static float Hash01(int a, int salt)
        {
            unchecked
            {
                int h = a * 73856093 ^ salt * 19349663;
                h = (h ^ (h >> 13)) * 1274126177;
                h = h ^ (h >> 16);
                return (h & 0x7FFFFFFF) / 2147483647f;
            }
        }
    }
}
