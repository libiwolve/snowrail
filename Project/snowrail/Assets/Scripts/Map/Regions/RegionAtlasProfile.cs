using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/远征骨架与地区配方")]
    public sealed class RegionAtlasProfile : ScriptableObject
    {
        public const int Version=6;
        public int seed=20261114;
        [Tooltip("全图自然框架先生成；2×2地区作为聚落预算分组，铁路由实际地点连接，宽高须为偶数。")]
        [Range(2,8)] public int regionColumns=4,regionRows=4;
        public RegionExpeditionProfile landscape;
        public CompactSiteProfile city,town,village,dwelling;
        public RegionRouteRules routeRules;
        [Tooltip("运输网络的灾后断桥/塌方选址配置；旧分段世界不读取此项。")]
        public AtlasNetworkHazardProfile networkHazards;
        public AtlasRailNetworkProfile networkLayout;
        [Tooltip("完成自然与聚落事实后，生成全图运输网、灾后分支和散居点。旧配方保持关闭。")]
        public bool enableRailNetwork;
        [Tooltip("网络矿场接轨专用配置；不改早期聚落/采装场选址所用的mineSiding。")]
        public AtlasMineSidingProfile networkMineSiding;
        public AtlasHouseholdProfile wildHouseholds;
        public AtlasRouteDamageProfile routeDamage;
        [Tooltip("普通尽头支线的车挡模板；局部原点为保存的轨道终点，沿+Z朝外。")]
        public GameObject terminusStop;
        [Tooltip("在统一路网的普通聚落尽头摆放车挡，不含起终点、损坏线路或专用工业设施。")]
        public bool showNetworkStationBuffers;
        [Min(0), Tooltip("车挡模板原点从轨端向轨道内侧退入的距离。")]
        public float networkBufferInset = 1.2f;
        public AtlasNatureProfile nature;
        public AtlasTraceProfile traces;
        public AtlasSpringProfile spring;
        public AtlasSanctuaryProfile sanctuary;
        public AtlasImpactProfile impact;
        public AtlasReportProfile reports;
        public AtlasForestProfile forest;
        public AtlasSceneryProfile scenery;
        public AtlasGlacierProfile glacier;
        public AtlasBridgeProfile bridges;
        public AtlasOverpassProfile overpasses;
        [Tooltip("启用短山口隧道选址；历史配方默认关闭。启用时必须指定独立配置。")]
        public bool enableTunnels;
        public AtlasTunnelProfile tunnels;
        public AtlasSettlementExpansionProfile expansion;
        public AtlasFishTradeProfile fishTrade;
        public AtlasCommodityTradeProfile commodityTrade;
        public AtlasMineSidingProfile mineSiding;
        public AtlasIceFishProfile iceFish;
        public AtlasRockLayersProfile rockLayers;
        public AtlasLogHaulProfile logHaul;
        public AtlasLogHaulProfile fishHaul;
        public AtlasLogHaulProfile cityLogHaul;
        public AtlasShoreAccessProfile shoreAccess;
        public AtlasBankGrassProfile bankGrass;
        public AtlasTurnoutProfile turnouts;
        public AtlasLinePoleProfile linePoles;
        public AtlasFalloutProfile fallout;
        public AtlasSupplyArtProfile supplyArt;
        public AtlasRailEarthworkProfile railEarthworks;
        public AtlasSettlementArtProfile settlementArt;
        public AtlasSettlementEdgeProfile settlementEdges;
        public AtlasSettlementFringeProfile settlementFringe;
        public CompactSiteProfile miningVillage;
        public SandboxOpeningProfile openingArt;
        public Material lakeIce;
        [Tooltip("初始四区在编辑器保存；后续按列车位置准备邻区，远区释放。")]
        [Range(1,2)] public int prepareRadius=1;
        [Tooltip("从多远开始留意下一地区的通行余量。提前准备与实际停车距离各自计算。")][Min(0)] public float entryDistance=18;
        [Tooltip("沿已经选定的线路，优先准备约多少秒后会进入的第一个未驻留地区。")][Min(10)] public float regionLeadSeconds=50;
        [Tooltip("前方地区未就绪时，停在已加载轨道内的最小余量（六边格中心距）。")][Min(1)] public float regionStopMarginCells=3;
        [Range(120,180)] public float typicalStopSeconds=150;
        public bool discoveryFog=true;
        [Tooltip("当前沙盘按真实画面深度遮挡未发现地区；空值仅保留历史高空平面方案。")]
        public AtlasDiscoveryProfile discoveryOverlay;
        public float Width=>landscape.Width;
        public float Depth=>landscape.Depth;
        public CompactSiteProfile Template(string scale)
        {switch(scale){case "City":return city;case "Town":return town;case "Village":return village;case "Dwelling":return dwelling;default:throw new ArgumentException("Unknown settlement scale "+scale);}}
        public CompactSiteProfile Template(string scale,string livelihood,int identity)=>settlementArt.enabledLayer?settlementArt.Resolve(scale,livelihood,identity):scale=="Village"&&livelihood=="coal"?miningVillage:Template(scale);
        public CompactSiteProfile Template(AtlasSite site)=>site.majorFuelDepot?expansion.mine:Template(site.scale,site.livelihood,site.natureCell);
        public System.Collections.Generic.IEnumerable<CompactSiteModule> Modules(AtlasSite site){
            foreach(var module in Template(site).modules)yield return module;
            if(!string.IsNullOrEmpty(site.fishTradeRole)){
                if(!fishTrade)throw new InvalidOperationException("Saved fish trade site is missing its visual profile.");
                yield return fishTrade.Module(site);
            }
            if(site.commodityTrade!=null&&!string.IsNullOrEmpty(site.commodityTrade.commodity)){
                if(!commodityTrade)throw new InvalidOperationException("保存的资源收购点缺少外观配置。");
                yield return commodityTrade.Module(site.commodityTrade);
            }
        }
        public void Validate()
        {
            if(discoveryOverlay)discoveryOverlay.Validate();
            if(rockLayers)rockLayers.Validate();
            if(logHaul)logHaul.Validate();
            if(fishHaul)fishHaul.Validate();
            if(cityLogHaul)cityLogHaul.Validate();
            if(shoreAccess)shoreAccess.Validate();
            if(enableRailNetwork){
                if(!networkLayout||!networkHazards||!networkMineSiding||!wildHouseholds)
                    throw new InvalidOperationException("已启用运输网络，但网络布局、灾害、矿场接轨或住户配置缺失。");
                networkMineSiding.Validate();
            }
            if(networkHazards)networkHazards.Validate();
            if(networkLayout)networkLayout.Validate();
            if(wildHouseholds)wildHouseholds.Validate();
            if(enableTunnels){if(!tunnels)throw new InvalidOperationException("已启用铁路隧道，但缺少独立配置。");tunnels.Validate();}
            if(!routeRules||!lakeIce)throw new InvalidOperationException("缺少线路阻断规则或冰湖材质，请更新地区远征配置。");routeRules.Validate();
            if(!routeDamage)throw new InvalidOperationException("缺少断路现场外观配置。");routeDamage.Validate();
            if(!terminusStop)throw new InvalidOperationException("缺少尽头支线车挡模板。");
            if(!landscape||regionColumns<2||regionRows<2||regionColumns>8||regionRows>8||regionColumns%2!=0||regionRows%2!=0||landscape.rows%2!=0)throw new InvalidOperationException("地区网格宽高须为2–8的偶数，且六边地区行数须为偶数。");
            if(prepareRadius<1||prepareRadius>2||typicalStopSeconds<120||typicalStopSeconds>180)throw new InvalidOperationException("邻区准备范围须为1–2，普通站间校准时长须为120–180秒。");
            if(!traces)throw new InvalidOperationException("缺少人为痕迹配置；关闭该层请取消配置内的启用选项。");traces.Validate();
            if(!spring)throw new InvalidOperationException("缺少大温泉配置。");spring.Validate();
            if(!sanctuary)throw new InvalidOperationException("缺少桃花源配置。");sanctuary.Validate();
            if(!impact)throw new InvalidOperationException("缺少核打击遗址配置。");impact.Validate();
            if(!reports)throw new InvalidOperationException("缺少路况记录点配置。");reports.Validate();
            landscape.Validate();foreach(var s in new[]{city,town,village,dwelling}){if(!s)throw new InvalidOperationException("四级微缩聚落模板不完整。");s.Validate();}
            if(!nature||!miningVillage)throw new InvalidOperationException("自然框架或矿业模板没有接线。");nature.Validate(this);
            if(!forest)throw new InvalidOperationException("缺少地区群落林相配置。");forest.Validate(nature.biome);
            if(!scenery)throw new InvalidOperationException("缺少地区地貌配置。");scenery.Validate(nature.biome.Count);
            if(bankGrass)bankGrass.Validate(nature.biome.Count);
            if(!glacier)throw new InvalidOperationException("缺少山地冰川露面配置。");glacier.Validate();
            if(!bridges)throw new InvalidOperationException("缺少跨河桥架配置。");bridges.Validate();
            if(!overpasses)throw new InvalidOperationException("缺少高低铁路跨线桥配置。");overpasses.Validate();
            if(!expansion)throw new InvalidOperationException("缺少新增村镇与大矿场配置。");expansion.Validate();
            if(!fishTrade)throw new InvalidOperationException("Missing fish trade profile.");fishTrade.Validate();
            if(!commodityTrade)throw new InvalidOperationException("缺少资源收购点配置。");commodityTrade.Validate();
            if(!mineSiding)throw new InvalidOperationException("缺少矿场运输支线配置。");mineSiding.Validate();
            if(!iceFish)throw new InvalidOperationException("缺少冰岸捕鱼配置。");iceFish.Validate();
            if(!turnouts)throw new InvalidOperationException("缺少道岔机械配置。");turnouts.Validate();
            if(!linePoles)throw new InvalidOperationException("缺少沿轨通信杆配置。");linePoles.Validate();
            if(!fallout)throw new InvalidOperationException("缺少战后污染配置。");fallout.Validate();
            if(!supplyArt)throw new InvalidOperationException("缺少停止补给外观配置。");supplyArt.Validate();
            if(!railEarthworks)throw new InvalidOperationException("缺少铁路雪地净空配置。");railEarthworks.Validate();
            if(!settlementArt)throw new InvalidOperationException("缺少聚落生计外观配置。");settlementArt.Validate(this);
            if(!settlementEdges)throw new InvalidOperationException("缺少聚落旧损边缘配置。");settlementEdges.Validate();
            if(!settlementFringe)throw new InvalidOperationException("缺少聚落自然边缘配置。");settlementFringe.Validate();
        }
    }
}
