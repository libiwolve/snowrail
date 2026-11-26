using System.Collections.Generic;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 把下车上下文（PcgExplorationContext + 规划图）适配成沙盘可吃的 MapData。
    /// ★ 不跑沙盘的气候/群落/聚落前置：这里只提供"表现层需要的事实"。
    /// </summary>
    public static class ExpeditionContextMapData
    {
        public static MapData Build(PcgExplorationContext context, ExpeditionMapPlan plan,
                                    ExpeditionWorldArt art, out float gridW, out float gridL)
        {
            int cols = Mathf.Max(1, art.cols);
            int rows = Mathf.Max(1, art.rows);
            float cellW = Mathf.Max(0.1f, art.cellW);
            float rowStep = cellW * 0.8660254f;
            gridW = cols * cellW;
            gridL = rows * rowStep;

            var cells = new MapCellDto[cols * rows];
            var rawHeights = new float[cells.Length];
            var lakeHeights = new float[cells.Length];
            var biomeIndices = new int[cells.Length];
            var biomeEnums = new ExpeditionBiome[cells.Length];
            float minH = float.MaxValue, maxH = float.MinValue;

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int i = row * cols + col;
                    float x = (col + 0.5f * (row & 1)) * cellW - gridW * 0.5f + cellW * 0.5f;
                    float z = row * rowStep - gridL * 0.5f + rowStep * 0.5f;
                    float px = x;
                    float pz = z;

                    PcgAreaCell cell = null;
                    if (context != null) ExpeditionContextTerrain.TrySampleCell(context, px, pz, out cell);
                    ExpeditionBiome biome = cell != null
                        ? ExpeditionBiomeCatalog.FromSandboxCell(cell)
                        : (plan != null ? plan.BiomeAt(px, pz) : ExpeditionBiome.Snow);

                    float raw = SampleFactHeight(plan, px, pz);
                    rawHeights[i] = raw;
                    lakeHeights[i] = cell != null && cell.IsLake && cell.SurfaceKnown
                        ? cell.MapLocalCenter.y : raw;
                    if (raw < minH) minH = raw;
                    if (raw > maxH) maxH = raw;

                    cells[i] = new MapCellDto
                    {
                        i = i,
                        x = x,
                        z = z,
                        h = raw,
                        lv = cell != null && cell.HasWater && cell.IsLake ? MapData.LakeLevel : 0,
                        // This is the snapshot's base climate class, not a live
                        // weather simulation or a guarantee that ice is walkable.
                        ice = cell != null ? Mathf.Clamp(cell.ClimateIceClass, 0, MapData.IceKindCount - 1)
                                            : (biome == ExpeditionBiome.Glacier ? 1 : 0),
                        flat = false,
                        nb = null,
                        dn = -1,
                        moi = 0.5f,
                        frst = cell != null ? Mathf.Clamp01(cell.BaseForestWeight) : ForestWeightOf(plan, px, pz),
                        terr = TerrainCodeOf(cell, biome),
                        wn = 0.6f,
                        geo = biome == ExpeditionBiome.Geothermal ? 1f : 0f,
                        wd = cell != null && cell.HasWater ? 0 : 3,
                    };
                    biomeIndices[i] = BiomeIndexOf(art, biome);
                    biomeEnums[i] = biome;
                }
            }

            // 高度归一 → 世界高度；同时保留群落下标（占用 h 之前的临时字段，下面覆盖回去）
            float span = Mathf.Max(0.001f, maxH - minH);
            for (int i = 0; i < cells.Length; i++)
            {
                bool lake = cells[i].lv == MapData.LakeLevel;
                float raw = lake ? lakeHeights[i] : rawHeights[i];
                float baseH = (raw - minH) / span * Mathf.Max(0.1f, art.maxRelief);
                // Preserve a level source lake; decorative land noise must not
                // turn its surface into a staircase. Keep land normalization unchanged.
                float detail = lake ? 0f : ReliefAt(plan, biomeEnums[i], cells[i].x, cells[i].z, art.detailRelief);
                cells[i].h = Mathf.Clamp(baseH + detail,
                                         0f, Mathf.Max(0.1f, art.maxRelief) + 1.8f);
            }

            AssignNeighbours(cells, cols, rows, cellW, rowStep);

            var dto = new MapDataDto
            {
                grid = cols,
                cols = cols,
                rows = rows,
                cellW = cellW,
                relief = Mathf.Max(0.1f, art.maxRelief),
                cells = cells,
            };
            var data = new MapData(dto);
            // DTO 里没有 biome 字段：沙盘本来就靠 PcgBiome.Apply 现算。
            // 我们不跑那一步，直接把上下文对应到的沙盘群落下标写回格子。
            for (int i = 0; i < data.Cells.Length && i < biomeIndices.Length; i++)
            {
                data.Cells[i].Biome = biomeIndices[i];
                if (data.Cells[i].IsLake) data.Cells[i].LakeSurface = data.Cells[i].Height;
            }
            return data;
        }

        /// <summary>
        /// 行走走廊之外的起伏：低频噪声叠群落细节；走廊/节点周围用 ReliefMask 平滑压平，
        /// 保证人物移动、站台和道具仍贴在同一份平坦地面上。
        /// </summary>
        static float ReliefAt(ExpeditionMapPlan plan, ExpeditionBiome biome, float x, float z, float scale)
        {
            if (scale <= 0.001f) return 0f;
            float mask = ReliefMask(plan, x, z);
            if (mask <= 0.001f) return 0f;
            float broad = (Mathf.PerlinNoise(x * 0.22f + 3.7f, z * 0.22f + 9.1f) - 0.5f) * 1.15f;
            float mid = (Mathf.PerlinNoise(x * 0.55f + 17.3f, z * 0.55f + 4.2f) - 0.5f) * 0.55f;
            float fine = BiomeDetail(biome, x, z) * 1.4f;
            return (broad + mid + fine) * scale * mask;
        }

        /// <summary>1=完全允许起伏，0=行走走廊/站点（压平）。</summary>
        static float ReliefMask(ExpeditionMapPlan plan, float x, float z)
        {
            if (plan == null || plan.Nodes == null || plan.Nodes.Count == 0) return 1f;
            const float Stand = 1.1f, Corridor = 1.35f, Soft = 1.6f;
            float d = float.MaxValue;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                var n = plan.Nodes[i];
                float dx = x - n.X, dz = z - n.Z;
                d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dz * dz) - Stand);
            }
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                var a = plan.Nodes[i];
                if (a.Links == null) continue;
                for (int k = 0; k < a.Links.Length; k++)
                {
                    int j = a.Links[k];
                    if (j <= i || j >= plan.Nodes.Count) continue;
                    var b = plan.Nodes[j];
                    d = Mathf.Min(d, SegmentDistance(plan, i, j, x, z) - Corridor);
                }
            }
            if (d <= 0f) return 0f;
            return Mathf.SmoothStep(0f, 1f, d / Soft);
        }

        static float SegmentDistance(ExpeditionMapPlan plan, int a, int b, float x, float z)
        {
            if (plan.LinkRoutes != null &&
                plan.LinkRoutes.TryGetValue(((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b), out var route) &&
                route != null && route.Length >= 4)
            {
                float best = float.MaxValue;
                for (int i = 0; i + 3 < route.Length; i += 2)
                    best = Mathf.Min(best, PointSegmentDistance(x, z, route[i], route[i + 1], route[i + 2], route[i + 3]));
                return best;
            }
            var na = plan.Nodes[a];
            var nb = plan.Nodes[b];
            return PointSegmentDistance(x, z, na.X, na.Z, nb.X, nb.Z);
        }

        static float PointSegmentDistance(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float len2 = dx * dx + dz * dz;
            if (len2 < 0.0001f) return Mathf.Sqrt((px - ax) * (px - ax) + (pz - az) * (pz - az));
            float t = Mathf.Clamp01(((px - ax) * dx + (pz - az) * dz) / len2);
            float qx = ax + dx * t, qz = az + dz * t;
            return Mathf.Sqrt((px - qx) * (px - qx) + (pz - qz) * (pz - qz));
        }

        /// <summary>按群落在事实高度上叠一层细节起伏（泥炭丘/碎石/风脊/冰面），幅度控制在 ±0.2。</summary>
        static float BiomeDetail(ExpeditionBiome biome, float x, float z)
        {
            float n = Mathf.PerlinNoise(x * 0.75f + 13.1f, z * 0.75f + 7.7f) - 0.5f;
            switch (biome)
            {
                case ExpeditionBiome.PeatBog: return n * 0.36f;
                case ExpeditionBiome.GravelSlope: return n * 0.30f;
                case ExpeditionBiome.WindRidge:
                    float ridge = Mathf.Abs(Mathf.Sin(z * 2.2f + n * 2f));
                    return (ridge - 0.5f) * 0.26f + n * 0.10f;
                case ExpeditionBiome.Glacier: return n * 0.10f;
                case ExpeditionBiome.Tundra: return n * 0.18f;
                case ExpeditionBiome.Geothermal: return n * 0.22f;
                case ExpeditionBiome.PineForest:
                case ExpeditionBiome.LarchForest:
                case ExpeditionBiome.BirchForest:
                case ExpeditionBiome.BroadleafForest: return n * 0.12f;
                default: return n * 0.10f;
            }
        }

        static float ForestWeightOf(ExpeditionMapPlan plan, float px, float pz)
        {
            if (plan == null || plan.Grid == null || plan.GridW <= 0) return 0f;
            float u = (px + plan.MapWidth * 0.5f) / Mathf.Max(0.001f, plan.MapWidth);
            float v = (pz + plan.MapLength * 0.5f) / Mathf.Max(0.001f, plan.MapLength);
            int gx = Mathf.Clamp((int)(u * plan.GridW), 0, plan.GridW - 1);
            int gy = Mathf.Clamp((int)(v * plan.GridH), 0, plan.GridH - 1);
            return plan.Grid[gy * plan.GridW + gx] == 0 ? 0f : 0.75f;
        }

        static float SampleFactHeight(ExpeditionMapPlan plan, float px, float pz)
        {
            if (plan == null || plan.SourceHeights == null || plan.SourceHeights.Length == 0 ||
                plan.GridW <= 0 || plan.GridH <= 0) return 0f;

            float u = (px + plan.MapWidth * 0.5f) / Mathf.Max(0.001f, plan.MapWidth);
            float v = (pz + plan.MapLength * 0.5f) / Mathf.Max(0.001f, plan.MapLength);
            int gx = Mathf.Clamp((int)(u * plan.GridW), 0, plan.GridW - 1);
            int gy = Mathf.Clamp((int)(v * plan.GridH), 0, plan.GridH - 1);
            return plan.SourceHeights[gy * plan.GridW + gx];
        }

        static int TerrainCodeOf(PcgAreaCell cell, ExpeditionBiome biome)
        {
            if (cell != null && cell.HasWater) return cell.IsLake ? 4 : 5;
            // A biome is not a replacement for the source terrain. A geothermal
            // forest remains forest; its geothermal palette/decor is assigned
            // independently through BiomeIndexOf below.
            if (cell != null && cell.BaseTerrainCode >= 0 && cell.BaseTerrainCode <= 3)
                return cell.BaseTerrainCode;
            if (biome == ExpeditionBiome.Glacier || biome == ExpeditionBiome.Water) return 1;
            if (biome == ExpeditionBiome.GravelSlope || biome == ExpeditionBiome.WindRidge ||
                biome == ExpeditionBiome.Geothermal) return 0;
            if (ExpeditionBiomeCatalog.IsForest(biome)) return 3;
            return 2;
        }

        static int BiomeIndexOf(ExpeditionWorldArt art, ExpeditionBiome biome)
        {
            if (art == null || art.settings == null || art.settings.biome == null ||
                art.settings.biome.rules == null || art.settings.biome.rules.Length == 0) return -1;

            string want = ExpeditionBiomeCatalog.DisplayName(biome);
            var rules = art.settings.biome.rules;
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i] != null && rules[i].name == want) return i;
            }

            // 雪原/水面/聚落没有对应群落：落到「冻土苔原」，绝不回退到下标 0（那是地热温泉，
            // 会把这些格子染成青绿色的温泉地，并在上面摆硫华泉眼 —— 之前全图串味的元凶）。
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i] != null && rules[i].name == "冻土苔原") return i;
            }
            return -1;
        }

        static void AssignNeighbours(MapCellDto[] cells, int cols, int rows, float cellW, float rowStep)
        {
            float limit = cellW * 1.15f;
            for (int i = 0; i < cells.Length; i++)
            {
                var near = new List<int>(6);
                for (int j = 0; j < cells.Length && near.Count < 6; j++)
                {
                    if (j == i) continue;
                    float dx = cells[j].x - cells[i].x;
                    float dz = cells[j].z - cells[i].z;
                    if (dx * dx + dz * dz <= limit * limit) near.Add(j);
                }
                cells[i].nb = near.ToArray();
            }
        }
    }
}
