using System;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 探险图地形。数值写入 plan.Theme；plan.Grid 保持 0/1 结构语义。
    /// ★ 数值 0/1 沿用旧版 Snow/Forest 语义，旧存档和旧规则不失效。
    /// </summary>
    public enum ExpeditionBiome : byte
    {
        Unknown = 255,       // 捕获范围外，无地理事实
        Snow = 0,            // 雪原
        PineForest = 1,      // 雪松林（旧版 Forest）
        Forest = PineForest, // 旧名别名：全仓旧代码仍按 1 判定，不改语义
        LarchForest = 2,     // 落叶松林
        BirchForest = 3,     // 白桦林
        BroadleafForest = 4, // 阔叶枫林
        GravelSlope = 5,     // 碎石坡
        WindRidge = 6,       // 风吹雪脊
        Glacier = 7,         // 冰川冰原
        PeatBog = 8,         // 冻沼泥炭
        Tundra = 9,          // 冻土苔原
        Geothermal = 10,     // 地热温泉
        Water = 11,          // 水面（湖 / 河 / 冰面）
        Settlement = 12,     // 聚落、遗迹、工业站场等人工地面
    }

    /// <summary>
    /// 沙盘事实 → 探险 biomes 的唯一映射处。
    /// 只认沙盘给出的名字（PcgAreaCell.biomeName / terrain / 水陆 / 地点），不猜数字、不按种子重掷。
    /// </summary>
    public static class ExpeditionBiomeCatalog
    {
        public static bool IsForest(ExpeditionBiome biome)
        {
            return biome == ExpeditionBiome.PineForest || biome == ExpeditionBiome.LarchForest
                || biome == ExpeditionBiome.BirchForest || biome == ExpeditionBiome.BroadleafForest;
        }

        /// <summary>能站人、能摆道具的开阔地（不含水面与人造地面）。</summary>
        public static bool IsOpenGround(ExpeditionBiome biome)
        {
            return biome != ExpeditionBiome.Unknown && !IsForest(biome) && biome != ExpeditionBiome.Water && biome != ExpeditionBiome.Settlement;
        }

        /// <summary>表现层暂时只有雪/林两套纸墨贴图时的回退家族；新贴图接上后按 biome 细分。</summary>
        public static string ArtFamily(ExpeditionBiome biome)
        {
            if (biome == ExpeditionBiome.Unknown) return "unknown";
            if (IsForest(biome)) return "forest";
            if (biome == ExpeditionBiome.Water) return "water";
            if (biome == ExpeditionBiome.Settlement) return "settlement";
            if (biome == ExpeditionBiome.Geothermal) return "geothermal";
            if (biome == ExpeditionBiome.Glacier) return "glacier";
            if (biome == ExpeditionBiome.GravelSlope || biome == ExpeditionBiome.WindRidge) return "rock";
            if (biome == ExpeditionBiome.PeatBog || biome == ExpeditionBiome.Tundra) return "tundra";
            return "snow";
        }

        /// <summary>按沙盘单格事实判定探险地形。水陆优先于群落名，地点占地优先于自然群落。</summary>
        public static ExpeditionBiome FromSandboxCell(PcgAreaCell cell)
        {
            if (cell == null) return ExpeditionBiome.Unknown;
            if (cell.HasWater || cell.IsLake || cell.IsRiver || cell.Terrain == "Water") return ExpeditionBiome.Water;
            // 人工地面：地点占地格在快照里带 PlaceId。
            if (!string.IsNullOrEmpty(cell.PlaceId))
            {
                string kind = cell.Terrain ?? string.Empty;
                if (kind == "Ruins" || kind == "IndustrialSite" || kind == "Station" || kind == "Rail")
                    return ExpeditionBiome.Settlement;
            }
            var named = FromBiomeName(cell.BiomeName);
            if (named.HasValue) return named.Value;
            return FromTerrainName(cell.Terrain);
        }

        /// <summary>沙盘 PcgBiome.asset 里的十种群落名（中文名就是权威身份）。</summary>
        public static ExpeditionBiome? FromBiomeName(string biomeName)
        {
            if (string.IsNullOrEmpty(biomeName)) return null;
            switch (biomeName)
            {
                case "地热温泉": return ExpeditionBiome.Geothermal;
                case "冰川冰原": return ExpeditionBiome.Glacier;
                case "碎石坡": return ExpeditionBiome.GravelSlope;
                case "风吹雪脊": return ExpeditionBiome.WindRidge;
                case "雪松林": return ExpeditionBiome.PineForest;
                case "落叶松林": return ExpeditionBiome.LarchForest;
                case "白桦林": return ExpeditionBiome.BirchForest;
                case "阔叶枫林": return ExpeditionBiome.BroadleafForest;
                case "冻沼泥炭": return ExpeditionBiome.PeatBog;
                case "冻土苔原": return ExpeditionBiome.Tundra;
                default: return null;
            }
        }

        /// <summary>没有群落名时的兜底：按 TerrainType 名字判。</summary>
        public static ExpeditionBiome FromTerrainName(string terrain)
        {
            switch (terrain)
            {
                case "Water": return ExpeditionBiome.Water;
                case "Ice": return ExpeditionBiome.Glacier;
                case "Mountain": return ExpeditionBiome.GravelSlope;
                case "Forest": return ExpeditionBiome.PineForest;
                case "Ruins":
                case "IndustrialSite":
                case "Station": return ExpeditionBiome.Settlement;
                case "Rail": return ExpeditionBiome.GravelSlope;
                default: return ExpeditionBiome.Snow;
            }
        }

        /// <summary>人类可读的名字（报告、调试面板用）。</summary>
        public static string DisplayName(ExpeditionBiome biome)
        {
            switch (biome)
            {
                case ExpeditionBiome.Unknown: return "未覆盖区域";
                case ExpeditionBiome.Snow: return "雪原";
                case ExpeditionBiome.PineForest: return "雪松林";
                case ExpeditionBiome.LarchForest: return "落叶松林";
                case ExpeditionBiome.BirchForest: return "白桦林";
                case ExpeditionBiome.BroadleafForest: return "阔叶枫林";
                case ExpeditionBiome.GravelSlope: return "碎石坡";
                case ExpeditionBiome.WindRidge: return "风吹雪脊";
                case ExpeditionBiome.Glacier: return "冰川冰原";
                case ExpeditionBiome.PeatBog: return "冻沼泥炭";
                case ExpeditionBiome.Tundra: return "冻土苔原";
                case ExpeditionBiome.Geothermal: return "地热温泉";
                case ExpeditionBiome.Water: return "水面";
                case ExpeditionBiome.Settlement: return "聚落";
                default: return biome.ToString();
            }
        }

        public const int Count = 13;
    }
}
