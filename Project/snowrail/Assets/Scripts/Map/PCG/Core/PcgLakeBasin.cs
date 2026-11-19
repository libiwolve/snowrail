using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 湖面高程：每个湖按**它自己那一圈岸**算水面，不是全图一个固定下沉量。
    ///
    /// 为什么必须这样：数据里湖格 h 是「水面基准」（生成时按盆内最高 - 0.05 填平），
    /// 比盆外的岸还高 0.3~0.9 米。直接画出来就是地上悬河。
    /// 压一个全局固定值是偷懒 —— 压少了还有 40% 的湖悬在岸上，压多了岸壁变成 0.74 米高的悬崖，
    /// 看着像「岸浮在湖上」。正解：水面 = 这个湖最低的那圈岸 - margin，湖底再低 BottomDrop，
    /// 这样任何湖的岸壁都只露 margin + BottomDrop 米，既不平也不悬。
    ///
    /// 结果写回 `MapCell.LakeSurface`，TerrainLayer（湖底）和 LakeLayer（水面）都读它。
    /// 必须在 TerrainLayer 之前调用 —— 地形层要拿它当湖底高度。
    /// </summary>
    public static class PcgLakeBasin
    {
        /// <summary>湖底比水面再低这么多米，水面才不贴着地面闪。</summary>
        public const float BottomDrop = 0.05f;

        public static void Apply(MapData data, PcgSettings set)
        {
            if (data == null || data.Cells == null || set == null) return;

            float margin = Mathf.Max(0f, set.water.lakeShoreMargin);
            int n = data.Cells.Length;
            var visited = new bool[n];
            var queue = new Queue<int>();
            var lake = new List<MapCell>();

            int lakes = 0, noShore = 0;
            float lo = float.MaxValue, hi = float.MinValue, dropMax = 0f;

            for (int i = 0; i < n; i++)
            {
                if (visited[i]) continue;
                MapCell seed = data.Cells[i];
                if (seed == null || !seed.IsLake) continue;

                lake.Clear();
                queue.Clear();
                queue.Enqueue(i);
                visited[i] = true;

                while (queue.Count > 0)
                {
                    MapCell c = data.Cells[queue.Dequeue()];
                    lake.Add(c);
                    if (c.Neighbours == null) continue;
                    for (int k = 0; k < c.Neighbours.Length; k++)
                    {
                        int ni = c.Neighbours[k];
                        if (ni < 0 || ni >= n || visited[ni]) continue;
                        if (!data.Cells[ni].IsLake) continue;
                        visited[ni] = true;
                        queue.Enqueue(ni);
                    }
                }

                // 这一圈岸里最低的那个（岸 = 湖格的邻居里不是湖的）
                float shoreLow = float.MaxValue;
                for (int k = 0; k < lake.Count; k++)
                {
                    MapCell c = lake[k];
                    if (c.Neighbours == null) continue;
                    for (int e = 0; e < c.Neighbours.Length; e++)
                    {
                        int ni = c.Neighbours[e];
                        if (ni < 0 || ni >= n) continue;
                        MapCell nb = data.Cells[ni];
                        if (nb == null || nb.IsLake) continue;
                        if (nb.Height < shoreLow) shoreLow = nb.Height;
                    }
                }

                float surface;
                if (shoreLow == float.MaxValue)
                {
                    surface = lake[0].Height - margin;   // 整张图都是湖（不该发生），兜底
                    noShore++;
                }
                else
                {
                    surface = shoreLow - margin;
                }

                // 幂等：数据侧可能已经把湖格压好了（并且盆沿也做了渐变），这时别再压第二遍。
                surface = Mathf.Min(surface, lake[0].Height);

                for (int k = 0; k < lake.Count; k++)
                {
                    MapCell c = lake[k];
                    c.LakeSurface = surface;
                    float d = c.Height - surface;
                    if (d > dropMax) dropMax = d;
                }

                if (surface < lo) lo = surface;
                if (surface > hi) hi = surface;
                lakes++;
            }

            if (lakes > 0)
            {
                Debug.Log("[PCG] 湖面高程：" + lakes + " 个湖，水面 " + lo.ToString("F2") + "~" + hi.ToString("F2")
                    + " 米（每个湖取自己最低的岸 - " + margin.ToString("F2") + " 米）"
                    + "；压得最深的湖比原来低 " + dropMax.ToString("F2") + " 米"
                    + (noShore > 0 ? "；" + noShore + " 个湖找不到岸，用了兜底值" : ""));
            }
        }
    }
}
