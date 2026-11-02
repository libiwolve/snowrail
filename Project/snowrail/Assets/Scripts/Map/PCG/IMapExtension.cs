// =============================================================================
//  IMapExtension.cs —— 地图查询的扩展点（可插拔）
//  归属：Map/PCG。★ 这不是跨子系统契约（那些在 Core/Interfaces/IGameSystems.cs），
//        它是 Map 子系统内部留给自己人加东西的口子，所以放在 Map 目录下。
//
//  为什么要有它：
//    地图上"这一格是什么地形 / 属于什么区域"以后会越加越多 ——
//    人工矿洞、遗迹、旧工业区、地热温室、辐射区、车站、铁轨……
//    如果把判断全写进 PcgMapSystem.GetTerrain / GetRegion 的 if-else，
//    每加一种就得改主类，别人也没法在自己的文件里加。
//    ⇒ 主类只做两件事：**按优先级问一圈扩展**，问不到再给默认值。
//
//  怎么加一种新的（比如遗迹）：
//    public sealed class RuinsExtension : IMapExtension
//    {
//        public string ExtensionName { get { return "Ruins"; } }
//        public int Priority { get { return 200; } }          // 比聚落(100)还大 = 遗迹盖住聚落
//        public bool TryGetTerrain(HexCoord hex, MapCell c, out TerrainType t)
//        { t = TerrainType.Ruins; return MyRuinsTable.Contains(hex); }
//        public bool TryGetRegion(HexCoord hex, MapCell c, out RegionType r)
//        { r = RegionType.Ruins; return MyRuinsTable.Contains(hex); }
//    }
//    // 注册（什么时候都行，Awake/Start/运行时均可）：
//    PcgMapSystem.TryRegisterExtension(new RuinsExtension());
//
//  优先级：数值大的先被问到，第一个返回 true 的生效。同值时先注册的先问。
//  拿不到 PcgMapSystem 时的退化：TryRegisterExtension 返回 false，调用方可打日志。
// =============================================================================
using Snowrail.Core;

namespace Snowrail.Map.PCG
{
    /// <summary>一格地形的"覆盖者"。返回 false = 这格不归我管，交给下一个。</summary>
    public interface IMapExtension
    {
        /// <summary>日志里显示的名字，建议用目录/系统名。</summary>
        string ExtensionName { get; }

        /// <summary>越大越先问。</summary>
        int Priority { get; }

        /// <summary>这一格的地形归不归我管。返回 false 时 terrain 的内容无意义。</summary>
        bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain);

        /// <summary>这一格的区域归不归我管。返回 false 时 region 的内容无意义。</summary>
        bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region);
    }

    /// <summary>扩展的收件箱。PcgMapSystem 实现它；调用方用 Services.Map as IMapExtensionHost 拿。</summary>
    public interface IMapExtensionHost
    {
        void RegisterExtension(IMapExtension ext);
        bool UnregisterExtension(IMapExtension ext);
        int ExtensionCount { get; }
    }

    // =========================================================================
    //  内置扩展（把原来写在 GetTerrain / GetRegion 里的 if-else 搬出来）
    //  搬出来的好处：第三方扩展和内置扩展是同一套机制，没有"特例分支"。
    // =========================================================================

    /// <summary>聚落：聚落格算 Settlement 区域。优先级 100。</summary>
    public sealed class PcgSettlementExtension : IMapExtension
    {
        public string ExtensionName { get { return "Settlement"; } }
        public int Priority { get { return 100; } }

        public bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain)
        {
            terrain = default(TerrainType);
            return false;                       // 只贡献区域，不改地形
        }

        public bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region)
        {
            region = RegionType.Settlement;
            return cell.Settlement > 0;
        }
    }

    /// <summary>地热温泉：温度 ≥ 4℃ 算 Geothermal 区域（与群落规则同一门槛）。优先级 80。</summary>
    public sealed class PcgGeothermalExtension : IMapExtension
    {
        /// <summary>判定门槛，单位 ℃。跟 PcgBiomeSettings 里温泉那条保持一致。</summary>
        public const float WarmCelsius = 4f;

        public string ExtensionName { get { return "Geothermal"; } }
        public int Priority { get { return 80; } }

        public bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain)
        {
            terrain = default(TerrainType);
            return false;
        }

        public bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region)
        {
            region = RegionType.Geothermal;
            return !float.IsNaN(cell.Temperature) && cell.Temperature >= WarmCelsius;
        }
    }

    /// <summary>水面：lv &gt; 0 的格子，冻住算冰、敞水算水。优先级 100（比基础地形先问）。</summary>
    public sealed class PcgWaterTerrainExtension : IMapExtension
    {
        public string ExtensionName { get { return "Water"; } }
        public int Priority { get { return 100; } }

        public bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain)
        {
            if (cell.Level > 0)
            {
                terrain = cell.Ice > 0 ? TerrainType.Ice : TerrainType.Water;
                return true;
            }
            terrain = default(TerrainType);
            return false;
        }

        public bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region)
        {
            region = RegionType.Wilderness;
            return false;                       // 只贡献地形
        }
    }

    /// <summary>基础地形：从 MapCell.Terrain 直接映射。优先级 0（永远排在最后）。</summary>
    public sealed class PcgBaseTerrainExtension : IMapExtension
    {
        public string ExtensionName { get { return "BaseTerrain"; } }
        public int Priority { get { return 0; } }

        public bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain)
        {
            switch (cell.Terrain)
            {
                case 0: terrain = TerrainType.Mountain; break;   // terr 0 山
                case 3: terrain = TerrainType.Forest; break;     // terr 3 森林
                case 1: terrain = TerrainType.Snowfield; break;  // terr 1 雪原
                default: terrain = TerrainType.Snowfield; break; // terr 2 平原 = 开阔地
            }
            return true;
        }

        public bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region)
        {
            region = RegionType.Wilderness;
            return false;
        }
    }
}
