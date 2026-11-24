using System.Collections.Generic;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 下车前的“可生成性”预检：快照看起来合法，不代表排得下节点图。
    /// 这里只做低成本连通性判断（不跑规划器），把“结构性不可能”的点提前挡在车门外。
    /// </summary>
    public static class ExpeditionFeasibility
    {
        public const int DefaultMinLandCells = 12;

        public readonly struct Result
        {
            public readonly bool Feasible;
            public readonly int LandCells;
            public readonly int LargestLandComponent;
            public readonly int MinLandCells;
            public readonly string Reason;

            public Result(bool feasible, int landCells, int largest, int minLandCells, string reason)
            {
                Feasible = feasible;
                LandCells = landCells;
                LargestLandComponent = largest;
                MinLandCells = minLandCells;
                Reason = reason;
            }
        }

        /// <summary>最近一次 Check 结果，UI 可用来显示“为什么不能下车”。</summary>
        public static Result Last { get; private set; }

        public static Result Check(PcgExplorationContext context, int minLandCells = DefaultMinLandCells)
        {
            if (context == null || context.Area == null)
                return Last = new Result(false, 0, 0, minLandCells, "缺少下车上下文");
            if (!context.MapEntrySuitable)
                return Last = new Result(false, 0, 0, minLandCells,
                    "地图不接受该下车点：" + context.Area.Rejection);

            IReadOnlyList<PcgAreaCell> cells = context.Area.Cells;
            if (cells == null || cells.Count == 0)
                return Last = new Result(false, 0, 0, minLandCells, "快照没有格子");

            var byId = new Dictionary<int, PcgAreaCell>(cells.Count);
            var land = new HashSet<int>();
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                if (c == null) continue;
                byId[c.CellId] = c;
                if (IsStandableLand(context, c)) land.Add(c.CellId);
            }

            int largest = 0;
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (int start in land)
            {
                if (!seen.Add(start)) continue;
                int size = 0;
                queue.Clear();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int id = queue.Dequeue();
                    size++;
                    var c = byId[id];
                    var neighbours = c.Neighbours;
                    if (neighbours == null) continue;
                    for (int k = 0; k < neighbours.Count; k++)
                    {
                        int n = neighbours[k];
                        if (!land.Contains(n) || !seen.Add(n)) continue;
                        queue.Enqueue(n);
                    }
                }
                if (size > largest) largest = size;
            }

            if (largest == 0)
                return Last = new Result(false, land.Count, 0, minLandCells, "快照里没有可站陆地（全是水/未知）");

            bool ok = largest >= minLandCells;
            string reason = ok
                ? $"可站陆地 {land.Count} 格，最大连通块 {largest} 格"
                : $"地形过碎：最大连通陆地块 {largest} 格 < 需要 {minLandCells} 格";
            return Last = new Result(ok, land.Count, largest, minLandCells, reason);
        }

        static bool IsStandableLand(PcgExplorationContext context, PcgAreaCell c)
        {
            if (!c.SurfaceKnown) return false;
            if (c.HasWater || c.IsLake || c.IsRiver) return false;
            // 与节点站台同一判据：碎石坡/风吹雪脊等不能当节点落脚点。
            Vector2 paper = context.MapLocalToPaper(c.MapLocalCenter);
            return ExpeditionContextSurface.CanStand(context, paper.x, paper.y, 0.45f);
        }
    }
}
