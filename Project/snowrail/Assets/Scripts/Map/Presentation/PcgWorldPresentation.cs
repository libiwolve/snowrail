using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/权威世界表现配方")]
    public sealed class PcgWorldPresentation : ScriptableObject
    {
        public PcgWorldRecipe world;
        [Tooltip("生成的长途场景将车头位置同步给共享世界状态，用于读取本地事件池。")]
        public bool publishJourneyLocation;
        [Tooltip("正常旅程的独立车速与编组配置；留空沿用旧 P1 配置，课堂演示仍使用自己的时长配置。")]
        public PcgTrainJourneyProfile normalJourney;
        [Tooltip("已拟合的聚落轨旁停靠台与入镇路；共享外观、净空和行车端点。")]
        public PcgSettlementRailStop[] settlementStops=new PcgSettlementRailStop[0];
        public Material terrainMaterial;
        public MapDetailProfile terrainDetail;
        public MapStreamingProfile terrainBudget;
        public PcgForestProfile vegetation;
        public SettlementGenerationRequest[] settlements = new SettlementGenerationRequest[0];
        public PcgTownSitingProfile townSiting;
        public PcgStationPlatformProfile stationPlatform;
        public PcgRailSurfaceProfile railSurface;
        [Tooltip("桥梁和路基的独立配置；必须引用上方同一轨面配置。")]
        public PcgRailEngineeringProfile railEngineering;
        [Tooltip("可选的铁路旁旧供电/通信线路美术配置。")]
        public PcgTracksideLineProfile tracksideLine;
        [Tooltip("可选的泉岸沉积与局部蒸汽；不改水域、地形或聚落占地。")]
        public PcgThermalShoreProfile thermalShore;
        [Tooltip("可选的六边冰口边缘，只使用现有湖泊冻结边界。")]
        public PcgFrozenLakeProfile frozenLakes;
        [Tooltip("沿途遗迹的独立配置。旧配方未指定时使用 LongJourneyP1/P1Landmarks；新配方应显式指定。")]
        public PcgLandmarkProfile landmarks;
        [Tooltip("低打扰的零散人为痕迹；独立于大型地标密度，不触发事件或生成停靠站。")]
        public PcgLandmarkProfile humanTraces;
        [Tooltip("现有渔业水岸的废弃捕捞船；不创造不冻港、鱼资源或事件。")]
        public PcgFishingRemainsProfile fishingRemains;
        [Tooltip("弹坑周边手工设定的局部核污染范围；不模拟风/水传播，不自动删除资源。")]
        public PcgLocalRadiationProfile localRadiation;
        [Tooltip("可选的共同地表；用于地形和植被的持久生成升级。")]
        public PcgTerrainSurfaceProfile sharedSurface;
        [Tooltip("可选的同源山系高度及森林适生输入；指定后必须与当前地图/曲线/站区完全匹配。")]
        public PcgLandscapeProfile landscape;
        [Tooltip("可选的城市、村庄、住所和地标地点表；外观、树林净空及运行时查询共同使用。")]
        public PcgPlaceSource places;
        [Tooltip("可选的荒野下车查询；使用共同地表与权威桥梁。旧配方留空时不启用。")]
        public PcgExplorationRules exploration;
        [Tooltip("可选的独立支线源模块；必须匹配最终共同地表和已登记的目的地。")]
        public PcgBranchPresentation[] branches = new PcgBranchPresentation[0];
        [Tooltip("从既有线路分出的废弃铁路外观；共用曲线与逐段森林净空，不加入运营路网。")]
        public PcgAbandonedRailProfile[] abandonedRails = new PcgAbandonedRailProfile[0];
        [Tooltip("聚落预留区内恢复的自然林缘，使用同源生态及实际建筑道路净空。")]
        public PcgSettlementEdgeProfile[] settlementEdges = new PcgSettlementEdgeProfile[0];
        [Tooltip("已烘焙到聚落源的少量维护住屋、封窗与风化住宅。只控制外观，不指定NPC或污染状态。")]
        public PcgSettlementHabitationProfile[] habitation=new PcgSettlementHabitationProfile[0];
        [Tooltip("可选的轨旁岔口标志。只改变外观，不参与线路与地点版本。")]
        public PcgTurnoutScenery turnoutScenery;
        [Tooltip("可选的独立沙盘托板；不移动地图、列车或场景交互位置。")]
        public PcgSandtableBaseProfile sandtableBase;
        [Tooltip("可选的实际坡面积雪/露岩配色；留空保留旧地图配色。启用后生成器必须提供共同地表法线。")]
        public PcgTerrainSlopePalette slopePalette;
        public Material groundForestOverviewMaterial;
        [Range(8, 64)] public int chunkCells = 32;
        [Range(1, 8)] public int overviewStride = 4;
        [Tooltip("地面读取同一世界群落的地面色与暖色变化；关闭保留冷色底版。")]
        public bool useBiomeGroundColors;
        public Color snow = new Color(.82f, .87f, .89f);
        public Color rock = new Color(.35f, .43f, .46f);
        public Color forest = new Color(.51f, .63f, .61f);
        public Color water = new Color(.23f, .43f, .51f);
        public Color ice = new Color(.62f, .77f, .81f);
    }
}

