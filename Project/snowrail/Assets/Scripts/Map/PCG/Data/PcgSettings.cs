using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 程序化地图的总入口：引用独立的自然环境、布局及表现配置资产。
    ///
    /// 2026-11-05 拆的：原来四十多个字段全挤在这一个 asset 里，改树的参数要先在一百行里翻，
    /// 而且别的系统想复用「河宽」得把整辆大车拖走。现在按 Layer 拆成九个零件：
    ///   气候 PcgClimate / 群落 PcgBiome / 聚落 PcgSettlement / 资源 PcgResource
    ///   地形网格 PcgTerrain / 积雪 PcgSnow / 蒸汽 PcgSteam / 水面与冰 PcgWater / 植被 PcgTree
    ///
    /// 每块都能单独拖到别的组件上用（比如天气系统只关心 PcgSnow、水面物理只关心 PcgWater）。
    /// </summary>
    [CreateAssetMenu(fileName = "PcgSettings", menuName = "Snowrail/地图 PCG 参数")]
    public sealed class PcgSettings : ScriptableObject
    {
        [Header("统一布局：据点、铁路和净空")]
        public PcgLayoutSource layoutSource;
        public SettlementCatalog settlementCatalog;
        public PcgClearanceSettings clearance;
        public PcgSiteAppearance[] siteAppearances = new PcgSiteAppearance[0];
        public PcgRailAppearance railwayAppearance;
        public PcgRuinSettings ruins;

        [Header("气候与冰")]
        [Tooltip("温度场与冰的旋钮（PcgClimate.asset）。留空 = 直接用 JSON 里 Python 算好的冰")]
        public PcgClimateSettings climate;

        [Header("群落")]
        [Tooltip("每格是哪种自然景（PcgBiome.asset）：地面色与树都按它取规则。留空 = 不算群落")]
        public PcgBiomeSettings biome;

        [Header("旧聚落外观参数")]
        [Tooltip("保留旧建筑样式与历史算法参数。现役聚落选址和占地由上面的 layoutSource 提供。")]
        public PcgSettlementSettings settlement;

        [Header("资源")]
        [Tooltip("哪一格有什么（PcgResource.asset）。留空 = 不算资源")]
        public PcgResourceSettings resource;

        [Header("地形网格")]
        [Tooltip("裙边 / 分块 / 格缝 / 格半径 / 逐格物体（PcgTerrain.asset）")]
        public PcgTerrainSettings terrain;

        [Header("积雪")]
        [Tooltip("三个坡度旋钮（PcgSnow.asset）")]
        public PcgSnowSettings snow;

        [Header("蒸汽")]
        [Tooltip("温泉往上冒的白汽（PcgSteam.asset）")]
        public PcgSteamSettings steam;

        [Header("水面与冰")]
        [Tooltip("河宽 / 水面 / 冰 / 湖（PcgWater.asset）")]
        public PcgWaterSettings water;

        [Header("植被")]
        [Tooltip("树 / 灌木 / 土斑 / 河岸退距（PcgTree.asset）")]
        public PcgTreeSettings tree;

        /// <summary>
        /// 没有资产时用的默认值（代码 / 测试里 new 出来就能跑）。
        /// ★ 五个表现层子资产必须一起 CreateInstance，否则 set.terrain.xxx 会直接 NRE。
        /// </summary>
        public static PcgSettings CreateDefault()
        {
            PcgSettings s = CreateInstance<PcgSettings>();
            s.terrain = PcgTerrainSettings.CreateDefault();
            s.snow = PcgSnowSettings.CreateDefault();
            s.steam = PcgSteamSettings.CreateDefault();
            s.water = PcgWaterSettings.CreateDefault();
            s.tree = PcgTreeSettings.CreateDefault();
            // ★ 2026-11-05：这四项原来漏了。PcgMapGenerator 把 settings.climate / biome /
            // settlement 直接往下传，而 PcgClimate.Apply 的第一行就是「set == null 直接 return」
            // ⇒ 资产里没挂的话，温度场、群落、聚落三件事**整段不执行**，而且一条日志都不打
            // （只有 resource 有 CreateDefault 兜底）。表现就是「地图生成了，但全是同一种地形色」。
            s.climate = PcgClimateSettings.CreateDefault();
            s.biome = PcgBiomeSettings.CreateDefault();
            s.settlement = PcgSettlementSettings.CreateDefault();
            s.resource = PcgResourceSettings.CreateDefault();
            return s;
        }
    }
}
