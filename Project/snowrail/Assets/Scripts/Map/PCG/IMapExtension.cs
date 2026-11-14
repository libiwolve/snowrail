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
//
//  ★ 怎么认领（2026-11-02 改版：不再用 Priority 数字）：
//    每个扩展声明自己**认领哪些枚举值**（TerrainClaims / RegionClaims）——
//    "地形"和"区域"本身就是业务上的唯一标识（TerrainType.Ruins 全世界只有一个），
//    所以它们天然就是 unique id，不需要再发明一个优先级数字去排。
//
//    问的顺序由主类的 TerrainOrder / RegionOrder 两张**固定表**决定，只写一处：
//      · 人工压过自然 —— Rail > Station > IndustrialSite > Ruins > 水面 > 山 > 林 > 雪原
//      · 兜底永远在最后 —— Snowfield（地形）/ Wilderness（区域）
//    加一种新的地形时，你只写"我认领 Ruins"，**不用想该填 100 还是 200**；
//    真要调整"谁盖住谁"，去改主类那张表，改一次全生效。
//
//  怎么加一种新的（比如遗迹）：
//    public sealed class RuinsExtension : IMapExtension
//    {
//        static readonly TerrainType[]  T = { TerrainType.Ruins };
//        static readonly RegionType[]   R = { RegionType.Ruins };
//        public string ExtensionName { get { return "Ruins"; } }
//        public TerrainType[] TerrainClaims { get { return T; } }
//        public RegionType[]  RegionClaims  { get { return R; } }
//        public bool TryGetTerrain(HexCoord hex, MapCell c, out TerrainType t)
//        { t = TerrainType.Ruins; return MyRuinsTable.Contains(hex); }
//        public bool TryGetRegion(HexCoord hex, MapCell c, out RegionType r)
//        { r = RegionType.Ruins; return MyRuinsTable.Contains(hex); }
//    }
//    // 注册（什么时候都行，Awake/Start/运行时均可）：
//    PcgMapSystem.TryRegisterExtension(new RuinsExtension());
//
//    ★ 静态数组不要每次 new（TryGetTerrain 每帧可能被问几千次）。
//    ★ 认领同一个枚举值的两个扩展：后注册的赢，并打一条 warning —— 这是配置错误，不是正常用法。
//
//  拿不到 PcgMapSystem 时的退化：TryRegisterExtension 返回 false，调用方可打日志。
// =============================================================================
using Snowrail.Core;

namespace Snowrail.Map.PCG
{
    /// <summary>一格地形 / 区域的一个"提供者"。返回 false = 这格不归我管，交给认领下一个值的扩展。</summary>
    public interface IMapExtension
    {
        /// <summary>日志里显示的名字，建议用目录 / 系统名。</summary>
        string ExtensionName { get; }

        /// <summary>我可能返回的地形。空数组 = 不参与地形判定。</summary>
        TerrainType[] TerrainClaims { get; }

        /// <summary>我可能返回的区域。空数组 = 不参与区域判定。</summary>
        RegionType[] RegionClaims { get; }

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

    /// <summary>聚落：聚落格算 Settlement 区域。</summary>
    public sealed class PcgSettlementExtension : IMapExtension
    {
        readonly PcgMapSystem map;
        public PcgSettlementExtension(){}
        internal PcgSettlementExtension(PcgMapSystem map){this.map=map;}
        static readonly TerrainType[] NoTerrain = new TerrainType[0];
        static readonly RegionType[] Claims = { RegionType.Settlement };

        public string ExtensionName { get { return "Settlement"; } }
        public TerrainType[] TerrainClaims { get { return NoTerrain; } }
        public RegionType[] RegionClaims { get { return Claims; } }

        public bool TryGetTerrain(HexCoord hex, MapCell cell, out TerrainType terrain)
        {
            terrain = default(TerrainType);
            return false;                       // 只贡献区域，不改地形
        }

        public bool TryGetRegion(HexCoord hex, MapCell cell, out RegionType region)
        {
            region = RegionType.Settlement;
            if(cell.Settlement>0||(map&&map.InStationRegion(cell.Index)))return true;
            var layout=map?map.Data?.Layout:null;
            if(layout==null||!layout.IsReservedCell(cell.Index))return false;
            // Legacy town art and its courtyards may exceed the administrative cells.
            // Registered exterior places share the clearance mask, including non-settlements.
            if(!layout.TryGetPlaceAtCell(cell.Index,out var place))return !cell.HasWater&&!cell.IsLake;
            return place.Kind=="city"||place.Kind=="village"||place.Kind=="dwelling"||place.Kind=="town";
        }
    }

    // One claim per provider, so existing RegionOrder and third-party overrides still apply.
    internal sealed class PcgPlaceKindRegion : IMapExtension
    {
        readonly PcgMapSystem map;
        readonly PcgWorldLayout layout;
        readonly string kind;
        readonly RegionType region;
        public PcgPlaceKindRegion(PcgMapSystem map,PcgWorldLayout layout,string kind,RegionType region)
        {this.map=map;this.layout=layout;this.kind=kind;this.region=region;RegionClaims=new[]{region};}
        public string ExtensionName=>"Published place: "+kind;
        public TerrainType[] TerrainClaims=>System.Array.Empty<TerrainType>();
        public RegionType[] RegionClaims {get;}
        public bool TryGetTerrain(HexCoord hex,MapCell cell,out TerrainType value){value=default;return false;}
        public bool TryGetRegion(HexCoord hex,MapCell cell,out RegionType value)
        {value=region;return (layout.TryGetPlaceAtCell(cell.Index,out var place)||map.TryGetPlatformPlace(cell.Index,out place))&&place.Kind==kind;}
    }

    /// <summary>地热温泉：温度 ≥ 4℃ 算 Geothermal 区域（与群落规则同一门槛）。</summary>
    public sealed class PcgGeothermalExtension : IMapExtension
    {
        /// <summary>判定门槛，单位 ℃。跟 PcgBiomeSettings 里温泉那条保持一致。</summary>
        public const float WarmCelsius = 4f;

        static readonly TerrainType[] NoTerrain = new TerrainType[0];
        static readonly RegionType[] Claims = { RegionType.Geothermal };

        public string ExtensionName { get { return "Geothermal"; } }
        public TerrainType[] TerrainClaims { get { return NoTerrain; } }
        public RegionType[] RegionClaims { get { return Claims; } }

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

    /// <summary>水面：lv &gt; 0 的格子，冻住算冰、敞水算水。认领 Water 与 Ice 两个值。</summary>
    public sealed class PcgWaterTerrainExtension : IMapExtension
    {
        static readonly TerrainType[] Claims = { TerrainType.Water, TerrainType.Ice };
        static readonly RegionType[] NoRegion = new RegionType[0];

        public string ExtensionName { get { return "Water"; } }
        public TerrainType[] TerrainClaims { get { return Claims; } }
        public RegionType[] RegionClaims { get { return NoRegion; } }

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

    /// <summary>基础地形：从 MapCell.Terrain 直接映射，兜底用（排在最后问）。</summary>
    public sealed class PcgBaseTerrainExtension : IMapExtension
    {
        static readonly TerrainType[] Claims = { TerrainType.Mountain, TerrainType.Forest, TerrainType.Snowfield };
        static readonly RegionType[] NoRegion = new RegionType[0];

        public string ExtensionName { get { return "BaseTerrain"; } }
        public TerrainType[] TerrainClaims { get { return Claims; } }
        public RegionType[] RegionClaims { get { return NoRegion; } }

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
