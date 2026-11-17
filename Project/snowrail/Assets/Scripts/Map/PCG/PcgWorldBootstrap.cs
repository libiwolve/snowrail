using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.Map.PCG
{
    /// <summary>Prepares one shared world before enabling train/gameplay consumers.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class PcgWorldBootstrap : MonoBehaviour
    {
        public PcgWorldRecipe world;
        [Tooltip("将此旅程真实车头的六边格与区域提供给共享世界状态；不触发事件。")]
        public bool publishJourneyLocation;
        public PcgMapSystem mapSystem;
        [Tooltip("列车等依赖地图的对象放在此根下，保存时保持关闭；完成来源校验后统一启用。")]
        public GameObject consumers;
        [Tooltip("持久场景记录的来源；为空时由世界配方自行校验。生成场景必须填齐，避免新数据配旧模型。")]
        public string expectedTerrainRevision, expectedCurveHash, expectedStationHash;
        [Tooltip("可选的同源表现地表；用于与生成网格一致的位置/地面查询。")]
        public PcgTerrainSurfaceProfile surfaceProfile;
        public PcgLandscapeProfile landscape;
        public string expectedLandscapeFingerprint;
        public PcgPlaceSource places;
        public string expectedPlaceFingerprint;
        public PcgSettlementRailStop[] settlementStops=new PcgSettlementRailStop[0];
        public string expectedStopFingerprint;
        public PcgExplorationRules exploration;
        public PcgBranchPresentation[] branches = new PcgBranchPresentation[0];
        public string expectedBranchFingerprint;
        public PcgLocalRadiationProfile localRadiation;
        public string expectedRadiationFingerprint;
        public PcgLocationQuery Locations { get; private set; }
        public PcgLocalAreaQuery LocalArea { get; private set; }
        public bool IsReady { get; private set; }
        public PcgStationTable Stations { get; private set; }
        public string Failure { get; private set; }

        void Awake()
        {
            if (consumers) consumers.SetActive(false);
            if (mapSystem) mapSystem.enabled = false;
            try
            {
                if (!world || !mapSystem || !consumers || consumers == gameObject ||
                    transform.IsChildOf(consumers.transform) || mapSystem.transform.IsChildOf(consumers.transform))
                    throw new InvalidOperationException("世界配方、地图服务和独立消费根必须完整配置。");
                if (Vector3.Distance(mapSystem.Root.position, world.mapSource.RootOffset) > .001f ||
                    Quaternion.Angle(mapSystem.Root.rotation, Quaternion.identity) > .001f ||
                    Vector3.Distance(mapSystem.Root.lossyScale, Vector3.one) > .001f)
                    throw new InvalidOperationException("P1地图根坐标必须与权威归档一致，不能额外旋转或缩放。");
                var data = world.LoadMapData();
                var rail = world.LoadFinalRail(data);
                Stations = world.LoadStations(data, rail);
                if ((!string.IsNullOrEmpty(expectedTerrainRevision) && expectedTerrainRevision != world.mapSource.Revision) ||
                    (!string.IsNullOrEmpty(expectedCurveHash) && expectedCurveHash != rail.File.pHash) ||
                    (!string.IsNullOrEmpty(expectedStationHash) && expectedStationHash != Stations.SourceHash))
                    throw new InvalidOperationException("持久场景与当前地形/线路/站区不同，请备份并重新生成独立场景。");
                mapSystem.AdoptPreparedData(data, world.settings);
                if(landscape&&!surfaceProfile)throw new InvalidOperationException("山系世界缺少运行时共同地表。");
                if(!landscape&&!string.IsNullOrEmpty(expectedLandscapeFingerprint))throw new InvalidOperationException("保存世界的山系输入丢失。");
                if(surfaceProfile)
                {
                    if(surfaceProfile.world!=world)throw new InvalidOperationException("运行时地表与世界配方不同源。");
                    if(landscape&&(string.IsNullOrEmpty(expectedLandscapeFingerprint)||landscape.ContentFingerprint!=expectedLandscapeFingerprint))throw new InvalidOperationException("保存场景与山系输入不符，请主动重生成。");
                    var prepared=landscape?landscape.Read(data,world.mapSource.Revision,rail.File.pHash,Stations.SourceHash):null;
                    mapSystem.AdoptPreparedSurface(new MapProtectedSurface(data,surfaceProfile,prepared?.Delta));
                }
                if(places && (string.IsNullOrEmpty(expectedPlaceFingerprint)||places.ContentFingerprint!=expectedPlaceFingerprint) ||
                    !places&&!string.IsNullOrEmpty(expectedPlaceFingerprint))throw new InvalidOperationException("保存场景与地点占地来源不同，请主动重生成。");
                PcgPlacePreparation.Apply(places,world,data,mapSystem.Surface,rail.File.pHash,Stations.SourceHash,landscape);
                if(PcgBranchPreparation.ContentFingerprint(branches)!=(expectedBranchFingerprint??""))
                    throw new InvalidOperationException("保存场景的支线源已改变，请主动重生成。");
                PcgBranchPreparation.Apply(branches,world,data,rail,landscape);
                if(localRadiation)
                {
                    localRadiation.Validate();
                    if(localRadiation.terrainRevision!=world.mapSource.Revision||localRadiation.source.centerCell>=data.Cells.Length||
                        localRadiation.ContentFingerprint!=expectedRadiationFingerprint)
                        throw new InvalidOperationException("保存场景与局部核污染来源不符，请重新接入配置。");
                }
                else if(!string.IsNullOrEmpty(expectedRadiationFingerprint))throw new InvalidOperationException("局部核污染配置丢失。");
                if(PcgSettlementStopRegions.ContentFingerprint(settlementStops)!=(expectedStopFingerprint??""))
                    throw new InvalidOperationException("保存场景与聚落停靠区域来源不同。");
                foreach(var stop in settlementStops??Array.Empty<PcgSettlementRailStop>())
                {
                    stop.Validate(world,rail.File.pHash,expectedLandscapeFingerprint);
                    if(stop.places!=places)throw new InvalidOperationException("聚落停靠与世界的地点来源不同。");
                }
                if(places)mapSystem.BindPublishedRegions(rail,Stations,settlementStops);
                if(exploration)Locations=new PcgLocationQuery(mapSystem,exploration,world,rail,
                    PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes(world.mapSource.Revision+":"+
                        System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(surfaceProfile),
                            "\"instanceID\"\\s*:\\s*-?[0-9]+","\"instanceID\":0")+":"+expectedLandscapeFingerprint)),
                    (settlementStops??Array.Empty<PcgSettlementRailStop>()).SelectMany(s=>s.accessObstacles).ToArray());
                if(Locations!=null)LocalArea=new PcgLocalAreaQuery(this);
                if(publishJourneyLocation)PcgJourneyLocationPublisher.Bind(this);
                mapSystem.enabled = true;
                IsReady = true;
                consumers.SetActive(true);
            }
            catch (Exception error)
            {
                Failure = error.Message;
                Debug.LogError("[PcgWorldBootstrap] 未启动世界消费方：" + Failure);
            }
        }
    }
}
