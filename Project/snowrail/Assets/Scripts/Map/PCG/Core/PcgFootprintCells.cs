using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Conservative art zones mapped to the existing odd-r hex IDs; no separate occupancy grid.</summary>
    public static class PcgFootprintCells
    {
        public static int[] Cover(MapData map, IEnumerable<Bounds> zones, IEnumerable<int> ownedCells)
        {
            if (map == null || zones == null || ownedCells == null) throw new ArgumentNullException("占地输入不完整。");
            var ids = new HashSet<int>(ownedCells);
            if (ids.Any(id => id < 0 || id >= map.Cells.Length)) throw new ArgumentException("行政占地包含越界格号。");
            float halfWidth = map.CellW * .5f, radius = map.CellW / Mathf.Sqrt(3), sin60 = Mathf.Sqrt(3) * .5f;
            foreach (var zone in zones)
            {
                if (float.IsNaN(zone.center.x) || float.IsInfinity(zone.center.x) || float.IsNaN(zone.center.z) || float.IsInfinity(zone.center.z) ||
                    float.IsNaN(zone.size.x) || float.IsInfinity(zone.size.x) || float.IsNaN(zone.size.z) || float.IsInfinity(zone.size.z) || zone.size.x < 0 || zone.size.z < 0)
                    throw new ArgumentException("据点预留范围无效。");
                int firstRow = Math.Max(0, Mathf.CeilToInt((zone.min.z - radius) / 1.5f));
                int lastRow = Math.Min(map.Rows - 1, Mathf.FloorToInt((zone.max.z + radius) / 1.5f));
                for (int row = firstRow; row <= lastRow; row++)
                {
                    float shift = (row & 1) * .5f;
                    int firstCol = Math.Max(0, Mathf.CeilToInt((zone.min.x - halfWidth) / map.CellW - shift));
                    int lastCol = Math.Min(map.Cols - 1, Mathf.FloorToInt((zone.max.x + halfWidth) / map.CellW - shift));
                    for (int col = firstCol; col <= lastCol; col++)
                    {
                        var cell = map.Cells[row * map.Cols + col];
                        float dx = cell.X - zone.center.x, dz = cell.Z - zone.center.z;
                        if (Mathf.Abs(dx) > zone.extents.x + halfWidth || Mathf.Abs(dz) > zone.extents.z + radius) continue;
                        // Remaining separating axes of a pointy hex against an axis-aligned reservation.
                        float support = zone.extents.x * .5f + zone.extents.z * sin60 + halfWidth;
                        if (Mathf.Abs(dx * .5f + dz * sin60) > support || Mathf.Abs(-dx * .5f + dz * sin60) > support) continue;
                        ids.Add(cell.Index);
                    }
                }
            }
            return ids.OrderBy(id => id).ToArray();
        }
    }
}
