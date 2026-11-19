using System.Collections.Generic;
using System.Text;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 资源分布：离线的「哪一格有什么」。
    ///
    /// 只写数据、不画东西 —— `MapCell.Resources`（位掩码）+ `MapCell.ResourceAmount`（每 4 bit 一种的丰度）。
    /// 出模型是后面 `ResourceLayer` 的事。资源不稀不滥的问题，只靠改 `ResourceDef` asset 里的数值解决。
    ///
    /// ★ 位序不靠枚举，靠「所有 `ResourceDef.id` 按 ordinal 排一次序」。
    ///   加一种资源 = 新建一个 ResourceDef asset 拖进 `PcgResourceSettings.resources`，**不动代码**。
    ///   排序是确定性的 ⇒ id 不改则位序不变 ⇒ 旧存档不串味。
    ///   上限：`MapCell.Resources` 是 int ⇒ **最多 32 种**。
    ///
    /// 撒法两层：
    ///   ① 低频噪声 `q` 决定「这一带肥不肥」—— 资源要成簇，不然满图均匀点点像撒芝麻
    ///   ② 每一格再独立掷骰子 —— 簇内也要有疏密
    /// 平均密度 ≈ `def.chance`（噪声项均值 1.0），和雪层那套密度调制同一个套路。
    /// </summary>
    public static class PcgResource
    {
        // ---- 丰度的位打包 ----
        // 一格可能同时有几种资源，每种各有自己的量（枯木 2 + 泥炭 3 是两件事）。
        // 所以 ResourceAmount 不是"总量"，而是每 4 bit 存一种的打包值（0~15，够 1~5 用）。
        // 4 bit × 8 种 = 32 bit ⇒ 丰度最多记 8 种；超出的种类仍会在位掩码里，只是量恒为 1。
        public const int AmountBits = 4;
        public const int AmountMask = (1 << AmountBits) - 1;

        /// <summary>第 index 种资源在位掩码里的那一位。</summary>
        public static int MaskOf(int index) => 1 << index;

        /// <summary>取某格第 index 种资源的丰度（0 = 没有）。</summary>
        public static int AmountOf(MapCell cell, int index)
        {
            if (cell == null) return 0;
            int shift = index * AmountBits;
            if (shift < 0 || shift >= 32) return 0;
            return (cell.ResourceAmount >> shift) & AmountMask;
        }

        /// <summary>写某格第 index 种资源的丰度（内部用；外部读就行）。</summary>
        public static void SetAmount(MapCell cell, int index, int amount)
        {
            if (cell == null) return;
            int shift = index * AmountBits;
            if (shift < 0 || shift >= 32) return;
            int v = Mathf.Clamp(amount, 0, AmountMask);
            cell.ResourceAmount = (cell.ResourceAmount & ~(AmountMask << shift)) | (v << shift);
        }

        public static void Apply(MapData data, PcgResourceSettings set, PcgBiomeSettings biome)
        {
            if (data == null || data.Cells == null) return;
            if (set == null || set.resources == null || set.resources.Length == 0)
            {
                Debug.LogWarning("[PCG] 资源分布没挂任何 ResourceDef，跳过。打开 Assets/Settings/PcgResource.asset 拖几个进去。");
                return;
            }

            MapCell[] cells = data.Cells;
            int n = cells.Length;
            ResourceDef[] defs = set.resources;

            // ---------- ① 收集 id → 排序 → 定下这张图的位序 ----------
            List<string> ids = new List<string>();
            for (int r = 0; r < defs.Length; r++)
            {
                ResourceDef def = defs[r];
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                if (!ids.Contains(def.id)) ids.Add(def.id);
            }
            if (ids.Count > 32)
            {
                Debug.LogError($"[PCG] 资源种类 {ids.Count} 种，超过位掩码上限 32 —— 多出来的会被忽略。");
            }
            ids.Sort(System.StringComparer.Ordinal);
            data.ResourceIds = ids.ToArray();

            int[] defIndex = new int[defs.Length];
            for (int r = 0; r < defs.Length; r++)
            {
                ResourceDef def = defs[r];
                defIndex[r] = (def == null || string.IsNullOrEmpty(def.id)) ? -1 : ids.IndexOf(def.id);
                if (def != null) def.ResolveBiomes(biome);
            }

            // ---------- ② 坡度 + Index→下标 映射（和 PcgBiome 同一把尺子） ----------
            Dictionary<int, int> byIndex = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++) byIndex[cells[i].Index] = i;

            float[] slope = new float[n];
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

            // ---------- ③ 清空 ----------
            for (int i = 0; i < n; i++)
            {
                cells[i].Resources = 0;
                cells[i].ResourceAmount = 0;
            }

            // ---------- ④ 森林距离（多源 BFS，从全部森林格出发） ----------
            // 煤矿的成因是「古代森林被埋 + 地质活动」⇒ 只要近林 + 有地热，不必现在还是森林。
            int[] forestDist = new int[n];
            for (int i = 0; i < n; i++) forestDist[i] = int.MaxValue;
            Queue<int> fq = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (cells[i].Terrain != 3) continue;
                forestDist[i] = 0;
                fq.Enqueue(i);
            }
            while (fq.Count > 0)
            {
                int i = fq.Dequeue();
                int[] nb = cells[i].Neighbours;
                if (nb == null) continue;
                for (int k = 0; k < nb.Length; k++)
                {
                    int j;
                    if (!byIndex.TryGetValue(nb[k], out j)) continue;
                    if (forestDist[j] != int.MaxValue) continue;
                    forestDist[j] = forestDist[i] + 1;
                    fq.Enqueue(j);
                }
            }

            // ---------- ⑤ 按资源逐个撒（同一格多种资源是 |= 累积，顺序无关） ----------
            int totalAmount = 0;
            int[] perKind = new int[ids.Count];
            int[] defHits = new int[defs.Length];
            List<int> hits = new List<int>(n / 4 + 8);

            for (int r = 0; r < defs.Length; r++)
            {
                ResourceDef def = defs[r];
                if (def == null) continue;
                int idx = defIndex[r];
                if (idx < 0 || idx >= 32) continue;

                hits.Clear();
                for (int i = 0; i < n; i++)
                {
                    MapCell c = cells[i];
                    if (!Match(c, data, def, slope[i], forestDist[i], byIndex)) continue;
                    float p = Chance(c, set, def);
                    if (Hash01(c.Index, r * 131 + 7) >= p) continue;
                    hits.Add(i);
                }

                // maxCells：按确定性哈希排序只留前 N 格（不是"撒到 N 就停"，那样会偏地图前半边）
                if (def.maxCells > 0 && hits.Count > def.maxCells)
                {
                    hits.Sort((a, b) => Hash01(cells[a].Index, r * 131 + 313).CompareTo(Hash01(cells[b].Index, r * 131 + 313)));
                    hits.RemoveRange(def.maxCells, hits.Count - def.maxCells);
                }
                defHits[r] = hits.Count;

                for (int k = 0; k < hits.Count; k++)
                {
                    MapCell c = cells[hits[k]];
                    c.Resources |= 1 << idx;
                    int extra = 1 + (int)(Hash01(c.Index, r * 131 + 977) * def.maxAmount);
                    SetAmount(c, idx, Mathf.Clamp(extra, 1, def.maxAmount));
                }
            }

            // ---------- ⑤ 统计 ----------
            int cellsWithAny = 0;
            for (int i = 0; i < n; i++)
            {
                int bits = cells[i].Resources;
                if (bits == 0) continue;
                cellsWithAny++;
                for (int k = 0; k < ids.Count; k++)
                {
                    if ((bits & (1 << k)) == 0) continue;
                    perKind[k]++;
                    totalAmount += AmountOf(cells[i], k);
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("[PCG] 资源分布：").Append(cellsWithAny).Append(" 格有资源（");
            sb.Append((cellsWithAny * 100f / Mathf.Max(1, n)).ToString("F1")).Append("% 全图），总数量 ");
            sb.Append(totalAmount).Append("，共 ").Append(ids.Count).Append(" 种\n");
            for (int r = 0; r < defs.Length; r++)
            {
                ResourceDef def = defs[r];
                if (def == null) continue;
                int idx = defIndex[r];
                sb.Append("  ").Append(def.displayName).Append(" (").Append(def.id).Append(") ")
                  .Append(defHits[r]).Append(" 格");
                if (idx >= 0) sb.Append("，总量 ").Append(perKind[idx]);
                if (def.maxCells > 0) sb.Append("（上限 ").Append(def.maxCells).Append("）");
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>这一格该不该撒这个资源（只看位置/地形/群落/高度/坡度，不看概率）。</summary>
        private static bool Match(MapCell c, MapData data, ResourceDef def, float slope,
                                  int forestDist, Dictionary<int, int> byIndex)
        {
            bool isWater = c.IsLake || c.IsRiver;

            // 地热下限：温泉 / 煤矿都靠它。0 = 不限
            if (def.minGeo > 0.0001f && c.Geo < def.minGeo) return false;

            // 离森林最多几格：煤矿要「古代森林 + 地质活动」，0 = 不限
            if (def.maxForestDist > 0 && forestDist > def.maxForestDist) return false;

            // 高度：按全图归一化 0~1，不是绝对米数
            if (def.minHeight > 0.0001f || def.maxHeight < 0.9999f)
            {
                float h01 = data.Height01(c.Height);
                if (h01 < def.minHeight || h01 > def.maxHeight) return false;
            }

            // 坡度：0 = 不限下限，3 = 不限上限
            if (def.minSlope > 0.0001f && slope < def.minSlope) return false;
            if (def.maxSlope < 2.9999f && slope > def.maxSlope) return false;

            if (def.requireBank)
            {
                // 鱼：只有陆地格、且紧挨水面
                if (isWater) return false;
                return HasWaterNeighbour(c, data, byIndex);
            }

            if (isWater) return false;

            bool[] terr = def.terrainAllow;
            if (terr != null && terr.Length > c.Terrain && !terr[c.Terrain]) return false;

            bool[] bio = def.biomeAllow;
            if (bio != null && bio.Length > 0)
            {
                if (c.Biome < 0 || c.Biome >= bio.Length || !bio[c.Biome]) return false;
            }

            if (def.requireForestCore && !IsForestCore(c, data, byIndex)) return false;

            return true;
        }

        /// <summary>概率 = 基础概率 × 成簇调制。噪声项的均值正好 1.0，所以平均密度仍等于 chance。</summary>
        private static float Chance(MapCell c, PcgResourceSettings set, ResourceDef def)
        {
            float clump = Mathf.Clamp01(set.clump);
            if (clump <= 0.0001f) return Mathf.Clamp01(def.chance);

            // GroundNoise 实测落在 0.32~0.68（四条正弦叠加），先摊回 0~1
            float q = Mathf.Clamp01((MapUtils.GroundNoise(c.X * set.clumpScale / 7f, c.Z * set.clumpScale / 7f) - 0.32f) / 0.36f);
            float k = (1f - clump) + clump * (0.12f + 1.76f * q);
            return Mathf.Clamp01(def.chance * k);
        }

        private static bool HasWaterNeighbour(MapCell c, MapData data, Dictionary<int, int> byIndex)
        {
            int[] nb = c.Neighbours;
            if (nb == null) return false;
            for (int i = 0; i < nb.Length; i++)
            {
                int j;
                if (!byIndex.TryGetValue(nb[i], out j)) continue;
                MapCell n = data.Cells[j];
                if (n.IsLake || n.IsRiver) return true;
            }
            return false;
        }

        private static bool IsForestCore(MapCell c, MapData data, Dictionary<int, int> byIndex)
        {
            if (c.Terrain != 3) return false;
            int[] nb = c.Neighbours;
            if (nb == null || nb.Length < 6) return false;
            for (int i = 0; i < nb.Length; i++)
            {
                int j;
                if (!byIndex.TryGetValue(nb[i], out j)) return false;
                if (data.Cells[j].Terrain != 3) return false;
            }
            return true;
        }

        /// <summary>确定性哈希 0~1。同 seed 同格永远同一个结果 —— 生成可复现。</summary>
        private static float Hash01(int a, int b)
        {
            uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995u;
            h ^= h >> 15;
            return (h & 0xFFFFFFu) / 16777215f;
        }

        /// <summary>有没有第 index 种资源。</summary>
        public static bool Has(MapCell c, int index)
        {
            return (c.Resources & (1 << index)) != 0;
        }

        /// <summary>这一格所有资源名与各自丰度（调试用）。</summary>
        public static string Describe(MapCell c, MapData data)
        {
            if (c == null || c.Resources == 0) return "无";
            string[] ids = data != null ? data.ResourceIds : null;
            if (ids == null || ids.Length == 0) return "有资源但没跑资源层（没有 id 表）";
            StringBuilder sb = new StringBuilder();
            for (int k = 0; k < ids.Length; k++)
            {
                if ((c.Resources & (1 << k)) == 0) continue;
                if (sb.Length > 0) sb.Append("、");
                sb.Append(ids[k]).Append('×').Append(AmountOf(c, k));
            }
            return sb.ToString();
        }
    }
}
