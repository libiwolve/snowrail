// =============================================================================
//  ExpeditionPoiField.cs —— 节点地标的语义分配（纯算法）
//  归属：Scripts/Exploration/
//
//  为什么单独一层：
//    POI 插图（含温泉营地）不只是装饰，它决定这个节点「像什么」。
//    2026-10-26 之前是按序号轮换，结果出现「两座教堂挨着」「营地长在密林里」。
//    现在改成**地形决定语义**：雪原节点给营地/补给站，林地节点给教堂/废墟，
//    木塔两边都可能出现（高处的瞭望塔），起点固定营地、终点固定灯塔。
//
//  ★ 输出是 byte[]（下标对应 _poiSprites / _poiLabels），写进 ExpeditionMapPlan.NodePoi，
//    表现层和禁放区（ExpeditionLandmarks）都读同一份，避免两边各挑各的。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>POI 种类（顺序必须和 ExpeditionPCGGenerator 的 _poiSprites / _poiLabels 一致）。</summary>
    public static class ExpeditionPoiKinds
    {
        public const int Camp = 0;     // 帐篷 + 篝火：开阔雪原的落脚点
        public const int Tower = 1;    // 木塔：任何地形的制高/瞭望
        public const int Ruins = 2;    // 石拱废墟：林地里的旧建筑
        public const int Chapel = 3;   // 雪顶教堂：林地
        public const int Depot = 4;    // 油罐补给站：雪原上的补给点
        public const int Beacon = 5;   // 灯塔：终点
        public const int HotSpringCamp = 6; // 温泉池与旧营地：仅实际地热格
        public const int AbandonedRailcar = 7; // 废弃车厢：对应列车残骸事件
        public const int AvalancheDeposit = 8;
        public const int IceCave = 9;
        public const int BunkerEntrance = 10;
        public const int LegacyCount = 6;

        public static string NameOf(int kind)
        {
            switch (kind)
            {
                case Camp: return "Camp";
                case Tower: return "Tower";
                case Ruins: return "Ruins";
                case Chapel: return "Chapel";
                case Depot: return "Depot";
                case Beacon: return "Beacon";
                case HotSpringCamp: return "HotSpringCamp";
                case AbandonedRailcar: return "AbandonedRailcar";
                case AvalancheDeposit: return "AvalancheDeposit";
                case IceCave: return "IceCave";
                case BunkerEntrance: return "BunkerEntrance";
                default: return string.Empty;
            }
        }

        public static bool TryKindOf(string name, out int kind)
        {
            for (int candidate = Camp; candidate <= BunkerEntrance; candidate++)
            {
                if (!string.Equals(NameOf(candidate), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                kind = candidate;
                return true;
            }
            kind = -1;
            return false;
        }
    }

    public static class ExpeditionPoiField
    {
        // 语义池：第一项是该地形最「像」的，后面是同地形可以接受的备选。
        private static readonly int[] ForestPool = { ExpeditionPoiKinds.Chapel, ExpeditionPoiKinds.Ruins, ExpeditionPoiKinds.Tower };
        private static readonly int[] SnowPool = { ExpeditionPoiKinds.Depot, ExpeditionPoiKinds.Camp, ExpeditionPoiKinds.Tower };

        /// <summary>同一片区域里尽量不重复同款（相邻两个节点都是塔/教堂会很怪）。</summary>
        private const float RepeatRadius = 3.2f;

        public static byte[] Assign(IList<ExpeditionNodeSpec> nodes, ExpeditionBiome[] biomes, int seed)
            => Assign(nodes, biomes, seed, null);

        /// <summary>
        /// 有沙盘上下文时，地标语义先看事实：聚落旁=礼拜堂/补给站，遗迹/工业=废墟，水边=补给，
        /// 地热=温泉营地/营地/木塔，冰川/雪脊=木塔；没有事实才退回「雪原/林地」两池。
        /// </summary>
        public static byte[] Assign(IList<ExpeditionNodeSpec> nodes, ExpeditionBiome[] biomes, int seed,
                                    PcgExplorationContext context)
        {
            int count = nodes != null ? nodes.Count : 0;
            var result = new byte[Math.Max(0, count)];
            if (count == 0) return result;

            var usage = new int[ExpeditionArtMetrics.PoiCount];

            for (int i = 0; i < count; i++)
            {
                if (nodes[i].IsStart) { result[i] = ExpeditionPoiKinds.Camp; usage[ExpeditionPoiKinds.Camp]++; continue; }
                if (nodes[i].IsGoal) { result[i] = ExpeditionPoiKinds.Beacon; usage[ExpeditionPoiKinds.Beacon]++; continue; }

                bool forest = biomes != null && i < biomes.Length && biomes[i] == ExpeditionBiome.Forest;
                int[] pool = PoolFor(context, nodes[i], forest);

                // 打分：全局用得少的优先；附近 3.2 内用过的重罚；再加一点确定性抖动
                int chosen = pool[0];
                float bestScore = float.MaxValue;
                for (int k = 0; k < pool.Length; k++)
                {
                    int cand = pool[k];
                    float score = usage[cand] * 2.5f;
                    if (UsedNear(result, nodes, i, cand)) score += 6f;
                    score += (Hash(seed, i * 7 + cand) & 0xFFFF) / 65535f;
                    if (score < bestScore) { bestScore = score; chosen = cand; }
                }
                result[i] = (byte)chosen;
                usage[chosen]++;
            }
            return result;
        }

        private static readonly int[] SettlementPool = { ExpeditionPoiKinds.Chapel, ExpeditionPoiKinds.Depot, ExpeditionPoiKinds.Camp };
        private static readonly int[] RuinsPool = { ExpeditionPoiKinds.Ruins, ExpeditionPoiKinds.Tower, ExpeditionPoiKinds.Camp };
        private static readonly int[] WaterPool = { ExpeditionPoiKinds.Depot, ExpeditionPoiKinds.Camp, ExpeditionPoiKinds.Tower };
        private static readonly int[] HighPool = { ExpeditionPoiKinds.Tower, ExpeditionPoiKinds.Camp, ExpeditionPoiKinds.Ruins };
        private static readonly int[] GeothermalPool =
            { ExpeditionPoiKinds.HotSpringCamp, ExpeditionPoiKinds.Camp, ExpeditionPoiKinds.Tower };

        private static int[] PoolFor(PcgExplorationContext context, ExpeditionNodeSpec node, bool forest)
        {
            if (context != null && ExpeditionContextTerrain.TrySampleCell(context, node.X, node.Z, out var cell))
            {
                string terrain = cell.Terrain ?? string.Empty;
                if (terrain == "Ruins" || terrain == "IndustrialSite") return RuinsPool;
                if (terrain == "Station") return SettlementPool;
                if (cell.HasWater || cell.IsLake || cell.IsRiver) return WaterPool;

                var sandboxBiome = ExpeditionBiomeCatalog.FromSandboxCell(cell);
                if (sandboxBiome == ExpeditionBiome.Geothermal) return GeothermalPool;
                if (!string.IsNullOrEmpty(cell.PlaceId)) return SettlementPool;
                if (sandboxBiome == ExpeditionBiome.Glacier || sandboxBiome == ExpeditionBiome.WindRidge
                    || sandboxBiome == ExpeditionBiome.GravelSlope) return HighPool;
            }
            return forest ? ForestPool : SnowPool;
        }

        private static bool UsedNear(byte[] assigned, IList<ExpeditionNodeSpec> nodes, int index, int kind)
        {
            for (int j = 0; j < index; j++)
            {
                if (assigned[j] != kind) continue;
                float dx = nodes[j].X - nodes[index].X;
                float dz = nodes[j].Z - nodes[index].Z;
                if (dx * dx + dz * dz < RepeatRadius * RepeatRadius) return true;
            }
            return false;
        }

        private static uint Hash(int seed, int index)
        {
            unchecked
            {
                uint h = (uint)(seed * 2654435761u) ^ (uint)((index + 7) * 0x9E3779B9u);
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
                return h;
            }
        }
    }
}
