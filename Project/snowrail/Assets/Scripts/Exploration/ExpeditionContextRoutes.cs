using System.Collections.Generic;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 连线避障：在快照格上找一条「以陆地为主」的折线，允许冰面高代价通过，但绝不跨开阔水/未知。
    /// 只返回路径，不改地形事实；纯净版给规划器用，结果坐标是纸面坐标。
    /// </summary>
    public static class ExpeditionContextRoutes
    {
        const float WaterCostMultiplier = 8f;

        public static bool TryRoute(PcgExplorationContext context, float ax, float az, float bx, float bz,
                                    out List<Vector2> path)
        {
            path = null;
            if (context == null || context.Area == null) return false;

            if (!context.TrySample(new Vector2(ax, az), out PcgAreaCell start)) return false;
            if (!context.TrySample(new Vector2(bx, bz), out PcgAreaCell goal)) return false;

            IReadOnlyList<PcgAreaCell> cells = context.Area.Cells;
            if (cells == null || cells.Count == 0) return false;

            var indexById = new Dictionary<int, int>(cells.Count);
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] != null) indexById[cells[i].CellId] = i;
            }
            if (!indexById.TryGetValue(start.CellId, out int si)) return false;
            if (!indexById.TryGetValue(goal.CellId, out int gi)) return false;
            if (si == gi) return false;

            var dist = new float[cells.Count];
            var prev = new int[cells.Count];
            var visited = new bool[cells.Count];
            for (int i = 0; i < cells.Count; i++) { dist[i] = float.PositiveInfinity; prev[i] = -1; }
            dist[si] = 0f;

            for (int step = 0; step < cells.Count; step++)
            {
                int best = -1;
                float bestD = float.PositiveInfinity;
                for (int i = 0; i < cells.Count; i++)
                {
                    if (visited[i] || dist[i] >= bestD) continue;
                    bestD = dist[i];
                    best = i;
                }
                if (best < 0 || best == gi) break;
                visited[best] = true;

                var cell = cells[best];
                var neighbours = cell.Neighbours;
                if (neighbours == null) continue;
                for (int k = 0; k < neighbours.Count; k++)
                {
                    if (!indexById.TryGetValue(neighbours[k], out int ni)) continue;
                    var next = cells[ni];
                    // 与校验器保持一致：山/碎石坡/风吹雪脊都不算可走的"路"，只有起终点本身例外。
                    if (ni != gi && ni != si && BlockedForPath(next)) continue;
                    float edge = StepCost(context, cell, next);
                    // 贴岸/贴未知区的一圈加价：让折线尽量走陆地内侧，避免校验走廊采样擦到水。
                    if (ni != gi && ni != si && IsNearBlocked(next, cells, indexById)) edge *= 3f;
                    if (float.IsPositiveInfinity(edge)) continue;
                    float nd = dist[best] + edge;
                    if (nd >= dist[ni]) continue;
                    dist[ni] = nd;
                    prev[ni] = best;
                }
            }

            if (float.IsPositiveInfinity(dist[gi])) return false;

            var ids = new List<int>();
            for (int at = gi; at >= 0; at = prev[at])
            {
                ids.Add(at);
                if (at == si) break;
                if (prev[at] < 0) return false;
            }
            ids.Reverse();

            path = new List<Vector2>(ids.Count + 2) { new Vector2(ax, az) };
            for (int i = 0; i < ids.Count; i++)
            {
                Vector2 p = context.MapLocalToPaper(cells[ids[i]].MapLocalCenter);
                if ((p - path[path.Count - 1]).sqrMagnitude > 0.0001f) path.Add(p);
            }
            var end = new Vector2(bx, bz);
            if ((end - path[path.Count - 1]).sqrMagnitude > 0.0001f) path.Add(end);
            return path.Count >= 2;
        }

        static bool IsNearBlocked(PcgAreaCell cell, IReadOnlyList<PcgAreaCell> cells, Dictionary<int,int> indexById)
        {
            var neighbours = cell.Neighbours;
            if (neighbours == null) return false;
            for (int k = 0; k < neighbours.Count; k++)
            {
                if (!indexById.TryGetValue(neighbours[k], out int ni)) continue;
                if (BlockedForPath(cells[ni])) return true;
            }
            return false;
        }

        static bool BlockedForPath(PcgAreaCell c)
        {
            if (c == null || !c.SurfaceKnown) return true;
            if (c.Terrain == "Mountain") return true;
            var biome = ExpeditionBiomeCatalog.FromSandboxCell(c);
            if (biome != ExpeditionBiome.Water) return false;   // 碎石坡/风吹雪脊可走，只是不好看
            return c.ClimateIceClass <= 0;   // 冻湖/冰面可走（StepCost 里加高代价），开阔水禁行
        }

        static float StepCost(PcgExplorationContext context, PcgAreaCell from, PcgAreaCell to)
        {
            if (to == null || !to.SurfaceKnown) return float.PositiveInfinity;

            Vector2 a = context.MapLocalToPaper(from.MapLocalCenter);
            Vector2 b = context.MapLocalToPaper(to.MapLocalCenter);
            float cost = Vector2.Distance(a, b);
            if (to.HasWater || to.IsLake || to.IsRiver)
            {
                // 冰面（ClimateIceClass>0）可以硬着头皮过，但代价高；开阔水一律禁行。
                if (to.ClimateIceClass <= 0) return float.PositiveInfinity;
                cost *= WaterCostMultiplier;
            }
            return cost;
        }
    }
}
