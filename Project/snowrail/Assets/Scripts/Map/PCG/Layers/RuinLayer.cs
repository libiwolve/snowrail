using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 废墟层：平原上「以前有人在这儿活过」的证据。
    ///
    /// 为什么单独立一层（2026-11-07 用户：「我感觉平原都点空，咱们的人工建筑呢？」
    /// 以及「如果是个平原的话理论上是个大平原你得想好漏」）：
    ///   - 聚落只占平原的 1%，剩下 3 万多格是纯空地，读起来像"还没做完的地图"；
    ///   - 但**不能均匀撒** —— 均匀撒出来是"雪花点"，比空更假。
    ///
    /// 所以按真实世界的**人迹分布规律**撒，三种线 + 一种背景：
    ///   ① 沿河（渡口 / 水磨 / 渔棚）—— 概率最高，河是唯一的水源与运输线
    ///   ② 沿铁轨（会让站 / 水塔 / 扳道房）—— 次高，铁轨本身就是人铺的
    ///   ③ 聚落外围 3~8 格（农田 / 谷仓 / 风车）—— 近郊，成环分布
    ///   ④ 纯平原（孤立农舍 / 货车残骸）—— 千分之三，给荒野留"偶尔撞见一个"的惊喜
    ///
    /// ★ 全局硬上限 220 个 —— 上限靠"按哈希排序后截断"实现，不是"撒够就停"，
    ///   否则会偏地图前半边（同 PcgResource 的 maxCells 教训）。
    /// </summary>
    public sealed class RuinLayer : IPcgLayer
    {
        public string Name { get { return "废墟"; } }
        public bool Enabled { get { return true; } }

        /// <summary>全图上限。平原 3.2 万格，220 个 ≈ 每 145 格一个（约 25 米），读起来是"稀疏但有人烟"</summary>
        // Count and placement thresholds live in PcgRuinSettings.

        private static readonly Color32 Timber = new Color32(112, 96, 78, 255);   // 朽木
        private static readonly Color32 Rust = new Color32(126, 88, 62, 255);     // 锈铁
        private static readonly Color32 Stone = new Color32(132, 128, 122, 255);  // 残墙

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            Transform host = ctx.Root != null ? ctx.Root.Find("PCG聚落") : null;   // 找不到就退回自己的根
            host = host != null ? host : (ctx.Root != null ? ctx.Root.Find("[PCG聚落]") : null);
            var root = host != null ? host.gameObject : ctx.CreateChild("[PCG聚落]");

            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];

            if (data.Layout == null) throw new InvalidOperationException("人迹层需要统一布局。");
            var config = ctx.Settings.ruins;
            if (!config) throw new InvalidOperationException("人迹层缺少配置资产。");
            var rail = data.Layout.RailCells;

            // 候选：算出权重后按哈希排序截断，保证全图均匀
            var hits = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver || c.IsLake) continue;
                if (c.Terrain == 0) continue;                      // 山里不放（雪原/冰川也不要）
                if (c.Terrain == 1 || c.Terrain == 5) continue;    // 冰盖 / 冰川
                if (MapUtils.IsTaken(c.Settlement, c.IsRiver || c.IsLake)) continue;   // ★ 统一排除回路（2026-11-07）                    // 据点格已经有房子了
                if (data.Height01(c.Height) > config.maxHeightNormalized) continue;                    // 太高的地方不是平原

                if (data.Placement != null && data.Placement.Blocks(c.X, c.Z, false, config.footprintRadius)) continue;
                float p = BackgroundRate(c, byIndex, rail, config);
                if (p <= 0f) continue;
                if (Hash01(c.Index, 3301) >= p) continue;

                hits.Add(new KeyValuePair<float, int>(Hash01(c.Index, 3313), c.Index));
            }

            hits.Sort(delegate (KeyValuePair<float, int> a, KeyValuePair<float, int> b)
            {
                return a.Key.CompareTo(b.Key);
            });

            int count = Mathf.Min(config.maxCount, hits.Count);
            var mb = new MeshBuilder();
            var kinds = new int[4];
            for (int i = 0; i < count; i++)
            {
                MapCell c;
                if (!byIndex.TryGetValue(hits[i].Value, out c)) continue;
                int kind = (int)(Hash01(c.Index, 3329) * 4f);
                if (kind > 3) kind = 3;
                BuildOne(mb, c, kind);
                kinds[kind]++;
            }

            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 0) ? ctx.TerrainMats[0] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "废墟", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log(string.Format("[PCG] 废墟层完成：{0} 处（农舍 {1} / 哨塔 {2} / 货车 {3} / 水磨 {4}）→ {5} 个三角面",
                                    count, kinds[0], kinds[1], kinds[2], kinds[3], mb.TriangleCount));
            return root;
        }

        /// <summary>这一格被选中的概率：沿河 &gt; 沿铁轨 &gt; 聚落外围 &gt; 纯平原。</summary>
        private static float BackgroundRate(MapCell c, Dictionary<int, MapCell> byIndex, HashSet<int> rail, PcgRuinSettings config)
        {
            bool nearRiver = false;
            bool nearRail = false;
            int nearSettle = 99;

            if (c.Neighbours != null)
            {
                for (int n = 0; n < c.Neighbours.Length; n++)
                {
                    int j = c.Neighbours[n];
                    if (rail.Contains(j)) nearRail = true;
                    MapCell nb;
                    if (!byIndex.TryGetValue(j, out nb)) continue;
                    if (nb.IsRiver) nearRiver = true;
                    if (nb.Settlement > 0 && nearSettle > 1) nearSettle = 1;
                }
            }

            if (nearRiver) return config.nearWaterChance;        // 渡口 / 水磨 / 渔棚
            if (nearRail) return config.nearRailChance;         // 会让站 / 水塔
            if (nearSettle == 1) return config.nearSettlementChance;  // 近郊农田 / 谷仓（离据点 1 格，成环）
            if (NearSettleWithin(c, byIndex, 3)) return config.outskirtsChance;   // 离据点 2~3 格
            return config.wildernessChance;                      // 纯荒野：千分之三
        }

        private static bool NearSettleWithin(MapCell c, Dictionary<int, MapCell> byIndex, int radius)
        {
            var visited = new HashSet<int> { c.Index };
            var frontier = new List<int> { c.Index };
            for (int depth = 0; depth < radius; depth++)
            {
                var next = new List<int>();
                foreach (int id in frontier)
                    foreach (int n in byIndex[id].Neighbours ?? new int[0])
                        if (byIndex.TryGetValue(n, out var cell) && visited.Add(n))
                        {
                            if (cell.Settlement > 0) return true;
                            next.Add(n);
                        }
                frontier = next;
            }
            return false;
        }

        // ---------------- 四种形态 ----------------

        private static void BuildOne(MeshBuilder mb, MapCell cell, int kind)
        {
            switch (kind)
            {
                case 1: BuildWatchtower(mb, cell); break;
                case 2: BuildWreck(mb, cell); break;
                case 3: BuildMill(mb, cell); break;
                default: BuildFarmstead(mb, cell); break;
            }
        }

        /// <summary>农场废墟：三面残墙 + 一个塌了的谷仓（明显是"曾经有院墙"）</summary>
        private static void BuildFarmstead(MeshBuilder mb, MapCell cell)
        {
            float bottom = cell.Height + 0.09f;

            // 三面墙：细长棱柱沿三个方向摆，第 4 面故意缺（塌了）
            for (int w = 0; w < 3; w++)
            {
                float a = w * 2.0943951f + 0.35f;
                float d = 0.34f;
                float px = cell.X + d * Mathf.Cos(a);
                float pz = cell.Z + d * Mathf.Sin(a);
                float h = 1.10f + 0.70f * Hash01(cell.Index, w * 31 + 7);
                mb.Tint(Stone);
                mb.AddHexPrism(px, pz, bottom + h, bottom, 0.13f + 0.05f * Hash01(cell.Index, w * 31 + 11));
            }

            // 谷仓：一个塌了一半的矮方块
            float bh = 1.60f + 1.00f * Hash01(cell.Index, 41);
            mb.Tint(Timber);
            mb.AddHexPrism(cell.X, cell.Z, bottom + bh, bottom, 0.34f);
        }

        /// <summary>哨塔：一根细高柱 + 一个稍宽的顶盖，剪影一眼能认出来</summary>
        private static void BuildWatchtower(MeshBuilder mb, MapCell cell)
        {
            float bottom = cell.Height + 0.09f;
            float h = 2.60f + 1.20f * Hash01(cell.Index, 51);

            mb.Tint(Timber);
            mb.AddHexPrism(cell.X, cell.Z, bottom + h, bottom, 0.11f);

            mb.Tint(Stone);
            mb.AddHexPrism(cell.X, cell.Z, bottom + h + 0.07f, bottom + h, 0.26f);
        }

        /// <summary>货车残骸：两三个歪倒的长箱子，散在格内（侧翻的车厢）</summary>
        private static void BuildWreck(MeshBuilder mb, MapCell cell)
        {
            float bottom = cell.Height + 0.09f;
            int n = 2 + (int)(Hash01(cell.Index, 61) * 2f);

            for (int k = 0; k < n; k++)
            {
                float a = Hash01(cell.Index, k * 43 + 7) * 6.2831853f;
                float d = 0.06f + 0.26f * Hash01(cell.Index, k * 43 + 13);
                float px = cell.X + d * Mathf.Cos(a);
                float pz = cell.Z + d * Mathf.Sin(a);
                float h = 0.17f + 0.12f * Hash01(cell.Index, k * 43 + 19);

                mb.Tint(k == 0 ? Rust : Timber);
                mb.AddHexPrism(px, pz, bottom + h, bottom, 0.17f + 0.08f * Hash01(cell.Index, k * 43 + 23));
            }
        }

        /// <summary>水磨：一个矮圆台（磨盘）+ 一间小屋 —— 只在沿河的地方会抽到它</summary>
        private static void BuildMill(MeshBuilder mb, MapCell cell)
        {
            float bottom = cell.Height + 0.09f;

            mb.Tint(Stone);
            mb.AddHexPrism(cell.X, cell.Z, bottom + 0.20f, bottom, 0.52f);

            mb.Tint(Timber);
            mb.AddHexPrism(cell.X + 0.28f, cell.Z + 0.10f, bottom + 0.85f, bottom, 0.30f);
        }

        // ---------------- 工具 ----------------

        private static float Hash01(int index, int salt)
        {
            unchecked
            {
                uint h = (uint)(index * 73856093) ^ (uint)(salt * 19349663);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

    }
}
