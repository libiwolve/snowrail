namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 一格地图数据（值对象）。只读、无副作用——所有"这格是什么"的判断都收在这里，
    /// 外面的 Layer 不要再自己去读 lv / flat 这些原始字段。
    /// </summary>
    public sealed class MapCell
    {
        public readonly int Index;
        public readonly int[] Neighbours;
        public readonly float X;
        public readonly float Z;
        public readonly float Height;

        /// <summary>河道等级：0 = 不是河，1 = 主干，2 = 二级，3 = 三级</summary>
        public readonly int Level;

        /// <summary>冰档位：0 敞水 / 1 冰边 / 2 冰盖 / 3 雪盖。
        /// 可写：生成时由 `PcgClimate` 按温度场重算（参数在 PcgClimate.asset 里）</summary>
        public int Ice { get; set; }

        /// <summary>平地湿格（有积水但没成河）</summary>
        public readonly bool Flat;

        /// <summary>高度档（0 最低 ~ 5 最高），由 MapData 按分位数算</summary>
        public readonly int Band;

        /// <summary>下游格索引（-1 = 源头或已到边界）。河网靠它连成树，不再靠“所有邻居两两相连”</summary>
        public readonly int Downstream;

        /// <summary>湿度 0~1（近水度 + 融雪 + 雨噪声）</summary>
        public readonly float Moisture;

        /// <summary>森林权重 0~1，TreeLayer 按它决定撒几棵树</summary>
        public readonly float Forest;

        /// <summary>地形类型：0 山 / 1 雪原 / 2 平原 / 3 森林 / 4 湖 / 5 河（Python 算好写进 JSON）</summary>
        public readonly int Terrain;

        /// <summary>地热强度 0~1（Python 的地热场 GEO）。温泉是它 +「边上刚好有水」的结果，不是温度的产物。</summary>
        public readonly float Geo;

        /// <summary>到最近水面的格数（0 = 自己是水）。温泉要看它，鱼也要看它。</summary>
        public readonly int WaterDist;

        public MapCell(int index, float x, float z, float height, int level, int ice, bool flat,
                       int[] neighbours, int band, int downstream, float moisture, float forest,
                       int terrain, float geo, int waterDist)
        {
            Index = index;
            X = x;
            Z = z;
            Height = height;
            Level = level;
            Ice = ice;
            Flat = flat;
            Neighbours = neighbours;
            Band = band;
            Downstream = downstream;
            Moisture = moisture;
            Forest = forest;
            Terrain = terrain;
            Geo = geo;
            WaterDist = waterDist;
        }

        /// <summary>湖格（由 Python 按「2 条以上河到达的平地」判定，Level = MapData.LakeLevel）</summary>
        /// <summary>河带在世界单位下的宽度（来自数据的累计汇流权重 wn）。
        /// 融水刚出山很细，汇得越多越宽 —— 这才是河，不是等宽水渠。</summary>
        public float WaterWidth { get; set; }

        /// <summary>这一格的温度 ℃，由 `PcgClimate` 算完写回（NaN = 还没算过）。
        /// 群落判定要用它，所以即使 PcgClimate.applyOnLoad 关掉也会填。</summary>
        public float Temperature { get; set; } = float.NaN;

        /// <summary>群落编号（`PcgBiomeSettings.rules` 的下标；-1 = 未定 / 水面）。
        /// 由 `PcgBiome` 算完写回，地面色和树都按它取规则。</summary>
        public int Biome { get; set; } = -1;

        /// <summary>聚落等级：0 = 没人 / 1 = 村 / 2 = 镇 / 3 = 城。
        /// 由 `PcgSettlement` 算完写回；`SettlementLayer` 按它砍树、铺地面。</summary>
        public int Settlement { get; set; }

        /// <summary>湖面高程（米）：由 `PcgLakeBasin` 按**这个湖自己最低的岸**算好写回，非湖格保持 0。
        /// TerrainLayer 画湖底、LakeLayer 画水面，两边都读它 —— 不再用全局 lakeSink。</summary>
        public float LakeSurface { get; set; }

        /// <summary>资源位掩码（第 n 位 = `MapData.ResourceIds[n]` 那种资源，一格可以同时有好几种）。
        /// 由 `PcgResource` 算完写回；后面 `ResourceLayer` 出模型、事件系统查"这里能捡到什么"都读它。</summary>
        public int Resources { get; set; }

        /// <summary>各资源的丰度打包值：每 4 bit 存一种（第 n 种占 bit 4n~4n+3，0~15）。
        /// 不是"总量"—— 枯木 2 + 泥炭 3 是两件事，查的时候用 `PcgResource.AmountOf(cell, index)`。</summary>
        public int ResourceAmount { get; set; }

        public bool IsLake { get { return Level == MapData.LakeLevel; } }

        public bool IsRiver { get { return Level > 0; } }

        /// <summary>有水面（河 或 平地积水）</summary>
        public bool HasWater { get { return IsRiver || (Level <= 0 && Flat); } }

        /// <summary>平地积水格（铺薄冰用的那种）</summary>
        public bool IsFlatWet { get { return Level <= 0 && Flat; } }
    }
}
