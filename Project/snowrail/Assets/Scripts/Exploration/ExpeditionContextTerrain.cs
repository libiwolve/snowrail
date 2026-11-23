using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 把「沙盘局部事实」转成探险图的 biome 网格 / 节点地形。
    /// 职责边界：只读 PcgExplorationContext，不回掷水陆、不补造范围外地形、不移动沙盘里的湖和镇。
    /// </summary>
    public static class ExpeditionContextTerrain
    {
        /// <summary>范围外保留未知，表现层留白，节点和道具不得进入。</summary>
        public const byte Outside = 255;

        public static bool IsUsable(PcgExplorationContext context)
        {
            return context != null && context.Area != null && context.MapEntrySuitable;
        }

        /// <summary>纸面坐标处的原始沙盘格（POI 语义要用 placeId/terrain 原文时用它）。</summary>
        public static bool TrySampleCell(PcgExplorationContext context, float x, float z, out PcgAreaCell cell)
        {
            cell = null;
            if (context == null) return false;
            return context.TrySample(new Vector2(x, z), out cell);
        }

        /// <summary>纸面坐标处的地形；false = 该处没有快照事实（不是「雪原」）。</summary>
        public static bool TrySample(PcgExplorationContext context, float x, float z, out ExpeditionBiome biome)
        {
            biome = ExpeditionBiome.Snow;
            if (context == null) return false;
            if (!context.TrySample(new Vector2(x, z), out var cell)) return false;
            biome = ExpeditionBiomeCatalog.FromSandboxCell(cell);
            return true;
        }

        /// <summary>
        /// 按纸面网格采样沙盘事实。返回 w*h 的 biome 网格（行优先，y=0 是南边 z=-L/2）。
        /// outsideCount 记录未知格；255 不得被解释成实际地形。
        /// </summary>
        public static byte[] BuildGrid(PcgExplorationContext context, int w, int h,
                                       float mapWidth, float mapLength, out int outsideCount)
        {
            w = Math.Max(8, w);
            h = Math.Max(8, h);
            var grid = new byte[w * h];
            outsideCount = 0;
            if (context == null || !IsUsable(context))
            {
                for (int i = 0; i < grid.Length; i++) grid[i] = Outside;
                outsideCount = grid.Length;
                return grid;
            }

            for (int y = 0; y < h; y++)
            {
                float z = -mapLength * 0.5f + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    float px = -mapWidth * 0.5f + (x + 0.5f) / w * mapWidth;
                    int i = y * w + x;
                    if (TrySample(context, px, z, out var biome))
                    {
                        grid[i] = (byte)biome;
                    }
                    else
                    {
                        grid[i] = Outside;
                        outsideCount++;
                    }
                }
            }

            return grid;
        }

        /// <summary>结构网格：林地家族 → 1，其余 → 0。旧版 0/1 校验与道具逻辑继续成立。</summary>
        public static byte[] ToStructural(byte[] themeGrid)
        {
            if (themeGrid == null) return null;
            var result = new byte[themeGrid.Length];
            for (int i = 0; i < themeGrid.Length; i++)
            {
                var biome = (ExpeditionBiome)themeGrid[i];
                result[i] = ExpeditionBiomeCatalog.IsForest(biome)
                    ? (byte)ExpeditionBiome.Forest
                    : (byte)ExpeditionBiome.Snow;
            }
            return result;
        }

        public static ExpeditionBiome ToStructural(ExpeditionBiome biome)
        {
            return ExpeditionBiomeCatalog.IsForest(biome) ? ExpeditionBiome.Forest : ExpeditionBiome.Snow;
        }

        /// <summary>所有节点包括起终点均读取沙盘事实。</summary>
        public static ExpeditionBiome[] AssignNodeBiomes(PcgExplorationContext context,
            IList<ExpeditionNodeSpec> nodes, int seed, ExpeditionTerrainRules rules, out int outsideCount)
        {
            outsideCount = 0;
            int count = nodes != null ? nodes.Count : 0;
            var result = new ExpeditionBiome[Math.Max(0, count)];
            if (count == 0) return result;

            for (int i = 0; i < count; i++)
            {
                if (TrySample(context, nodes[i].X, nodes[i].Z, out var biome))
                {
                    // 水面不能站人：节点落水上时保留"这是水"的事实，交给校验器报出来。
                    result[i] = biome;
                }
                else
                {
                    outsideCount++;
                    result[i] = ExpeditionBiome.Unknown;
                }
            }
            return result;
        }
    }
}
