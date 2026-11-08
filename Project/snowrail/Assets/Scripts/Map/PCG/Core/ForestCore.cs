using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 森林"核心区"判定：本体 + **两圈以内**的森林邻居都够湿润 ⇒ 离林缘还远。
    /// 用途：密林核心不刷土斑、不露残雪点，让重色成块、有"秤砣感"
    /// （2026-10-27 评审意见：密林里夹杂的白点土斑偏多，整块感和重量感被稀释）。
    /// </summary>
    public sealed class ForestCoreMap
    {
        private const float SelfMin = 0.70f;   // 本体密度门槛
        private const float Ring1Min = 0.60f;  // 第一圈
        private const float Ring2Min = 0.48f;  // 第二圈

        private readonly Dictionary<int, MapCell> _byIndex;
        private readonly Dictionary<int, float> _dens;

        public ForestCoreMap(MapData data, PcgSettings set)
        {
            int n = data.Cells.Length;
            _byIndex = new Dictionary<int, MapCell>(n);
            _dens = new Dictionary<int, float>(n);
            float minF = set.tree.treeMinForest;
            float inv = 1f / Mathf.Max(0.01f, 1f - minF);
            for (int i = 0; i < n; i++)
            {
                MapCell c = data.Cells[i];
                _byIndex[c.Index] = c;
                _dens[c.Index] = Mathf.Clamp01((c.Forest - minF) * inv);
            }
        }

        private float DensOf(MapCell c)
        {
            float d;
            return _dens.TryGetValue(c.Index, out d) ? d : 0f;
        }

        /// <summary>本体与两圈内的每一格都是森林且够密 ⇒ 核心区</summary>
        public bool IsCore(MapCell c)
        {
            if (c.Terrain != 3) return false;
            if (DensOf(c) < SelfMin) return false;
            if (c.Neighbours == null) return false;

            for (int a = 0; a < c.Neighbours.Length; a++)
            {
                MapCell n1;
                if (!_byIndex.TryGetValue(c.Neighbours[a], out n1)) return false;
                if (n1.Terrain != 3) return false;
                if (DensOf(n1) < Ring1Min) return false;

                if (n1.Neighbours == null) return false;
                for (int b = 0; b < n1.Neighbours.Length; b++)
                {
                    int id2 = n1.Neighbours[b];
                    if (id2 == c.Index) continue;
                    MapCell n2;
                    if (!_byIndex.TryGetValue(id2, out n2)) continue;
                    if (n2.Terrain != 3) return false;
                    if (DensOf(n2) < Ring2Min) return false;
                }
            }
            return true;
        }
    }
}