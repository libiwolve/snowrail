using System.Text;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 资源分布：离线的「哪一格有什么」。
    ///
    /// 只写数据、不画东西 —— `MapCell.Resources`（位掩码）+ `MapCell.ResourceAmount`（1~5）。
    /// 出模型是后面 `ResourceLayer` 的事，先把「哪里有」定下来，
    /// 这样资源不稀不滥的问题可以只靠改 asset 里的数值解决，不用反复改代码。
    ///
    /// 撒法两层：
    ///   ① 低频噪声 `q` 决定「这一带肥不肥」—— 资源要成簇，不然满图均匀点点像撒芝麻
    ///   ② 每一格再独立掷骰子 —— 簇内也要有疏密
    /// 平均密度 ≈ `chance`（噪声项均值 1.0），和雪层那套密度调制同一个套路。
    /// </summary>
    public static class PcgResource
    {
        // ---- 丰度的位打包 ----
        // 一格可能同时有几种资源，每种各有自己的量（枯木 2 + 泥炭 3 是两件事）。
        // 所以 ResourceAmount 不是"总量"，而是每 4 bit 存一种的打包值（0~15，够 1~5 用）。
        // 6 种资源 × 4 bit = 24 bit，塞得进一个 int。
        public const int AmountBits = 4;
        public const int AmountMask = (1 << AmountBits) - 1;

        /// <summary>某种资源在位掩码里的那一位。</summary>
        public static int MaskOf(ResourceKind kind) => 1 << (int)kind;

        /// <summary>取某格某种资源的丰度（0 = 没有）。</summary>
        public static int AmountOf(MapCell cell, ResourceKind kind)
        {
            if (cell == null) return 0;
            int shift = (int)kind * AmountBits;
            if (shift < 0 || shift >= 32) return 0;
            return (cell.ResourceAmount >> shift) & AmountMask;
        }

        /// <summary>写某格某种资源的丰度（内部用；外部读就行）。</summary>
        public static void SetAmount(MapCell cell, ResourceKind kind, int amount)
        {
            if (cell == null) return;
            int shift = (int)kind * AmountBits;
            if (shift < 0 || shift >= 32) return;
            int v = Mathf.Clamp(amount, 0, AmountMask);
            cell.ResourceAmount = (cell.ResourceAmount & ~(AmountMask << shift)) | (v << shift);
        }

        public static void Apply(MapData data, PcgResourceSettings set, PcgBiomeSettings biome)
        {
            if (data == null || data.Cells == null) return;
            if (set == null || set.rules == null || set.rules.Length == 0)
            {
                Debug.LogWarning("[PCG] 资源分布设置是空的，跳过。点菜单「资源：新建或定位」建一个。");
                return;
            }

            set.ResolveNames(biome);

            MapCell[] cells = data.Cells;
            int[] perKind = new int[(int)ResourceKind.Count];
            int cellsWithAny = 0;
            int totalAmount = 0;

            for (int i = 0; i < cells.Length; i++)
            {
                MapCell c = cells[i];
                c.Resources = 0;
                c.ResourceAmount = 0;

                for (int r = 0; r < set.rules.Length; r++)
                {
                    PcgResourceSettings.Rule rule = set.rules[r];
                    if (rule == null) continue;
                    if (!Match(c, data, rule)) continue;

                    float p = Chance(c, set, rule);
                    if (Hash01(c.Index, r * 131 + 7) >= p) continue;

                    int kind = (int)rule.kind;
                    if (kind < 0 || kind >= (int)ResourceKind.Count) continue;

                    c.Resources |= 1 << kind;
                    int extra = 1 + (int)(Hash01(c.Index, r * 131 + 977) * rule.maxAmount);
                    // ★ 每种资源各存各的量，不能累加成一个总数（不然查枯木会查到泥炭的数）
                    SetAmount(c, rule.kind, Mathf.Clamp(extra, 1, rule.maxAmount));
                }

                int bits = c.Resources;
                if (bits != 0)
                {
                    cellsWithAny++;
                    for (int k = 0; k < (int)ResourceKind.Count; k++)
                    {
                        if ((bits & (1 << k)) != 0) totalAmount += AmountOf(c, (ResourceKind)k);
                    }
                    for (int k = 0; k < (int)ResourceKind.Count; k++)
                    {
                        if ((bits & (1 << k)) != 0) perKind[k]++;
                    }
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("[PCG] 资源分布：").Append(cellsWithAny).Append(" 格有资源（");
            sb.Append((cellsWithAny * 100f / Mathf.Max(1, cells.Length)).ToString("F1")).Append("% 全图），总数量 ");
            sb.Append(totalAmount).Append('\n');
            for (int k = 0; k < (int)ResourceKind.Count; k++)
            {
                sb.Append("  ").Append(((ResourceKind)k).ToString()).Append(' ')
                  .Append(perKind[k]).Append(" 格\n");
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>这一格该不该撒这条规则（只看位置/地形/群落，不看概率）。</summary>
        private static bool Match(MapCell c, MapData data, PcgResourceSettings.Rule rule)
        {
            bool isWater = c.IsLake || c.IsRiver;

            if (rule.requireBank)
            {
                // 鱼：只有陆地格、且紧挨水面
                if (isWater) return false;
                return HasWaterNeighbour(c, data);
            }

            if (isWater) return false;

            bool[] terr = rule.terrainAllow;
            if (terr != null && terr.Length > c.Terrain && !terr[c.Terrain]) return false;

            bool[] bio = rule.biomeAllow;
            if (bio != null && bio.Length > 0)
            {
                if (c.Biome < 0 || c.Biome >= bio.Length || !bio[c.Biome]) return false;
            }

            if (rule.requireForestCore && !IsForestCore(c, data)) return false;

            return true;
        }

        /// <summary>概率 = 基础概率 × 成簇调制。噪声项的均值正好 1.0，所以平均密度仍等于 chance。</summary>
        private static float Chance(MapCell c, PcgResourceSettings set, PcgResourceSettings.Rule rule)
        {
            float clump = Mathf.Clamp01(set.clump);
            if (clump <= 0.0001f) return Mathf.Clamp01(rule.chance);

            // GroundNoise 实测落在 0.32~0.68（四条正弦叠加），先摊回 0~1
            float q = Mathf.Clamp01((MapUtils.GroundNoise(c.X * set.clumpScale / 7f, c.Z * set.clumpScale / 7f) - 0.32f) / 0.36f);
            float k = (1f - clump) + clump * (0.12f + 1.76f * q);
            return Mathf.Clamp01(rule.chance * k);
        }

        private static bool HasWaterNeighbour(MapCell c, MapData data)
        {
            int[] nb = c.Neighbours;
            if (nb == null) return false;
            for (int i = 0; i < nb.Length; i++)
            {
                int idx = nb[i];
                if (idx < 0 || idx >= data.Cells.Length) continue;
                MapCell n = data.Cells[idx];
                if (n.IsLake || n.IsRiver) return true;
            }
            return false;
        }

        private static bool IsForestCore(MapCell c, MapData data)
        {
            if (c.Terrain != 3) return false;
            int[] nb = c.Neighbours;
            if (nb == null || nb.Length < 6) return false;
            for (int i = 0; i < nb.Length; i++)
            {
                int idx = nb[i];
                if (idx < 0 || idx >= data.Cells.Length) return false;
                if (data.Cells[idx].Terrain != 3) return false;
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

        /// <summary>有没有某一种资源。</summary>
        public static bool Has(MapCell c, ResourceKind kind)
        {
            return (c.Resources & (1 << (int)kind)) != 0;
        }

        /// <summary>这一格所有资源名与各自丰度（调试用）。</summary>
        public static string Describe(MapCell c)
        {
            if (c.Resources == 0) return "无";
            StringBuilder sb = new StringBuilder();
            for (int k = 0; k < (int)ResourceKind.Count; k++)
            {
                if ((c.Resources & (1 << k)) == 0) continue;
                if (sb.Length > 0) sb.Append("、");
                ResourceKind kind = (ResourceKind)k;
                sb.Append(kind.ToString()).Append('×').Append(AmountOf(c, kind));
            }
            return sb.ToString();
        }
    }
}
