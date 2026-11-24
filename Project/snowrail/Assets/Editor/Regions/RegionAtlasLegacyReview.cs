using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Historical screenshot dispatch and capture preconditions; not part of the daily shared-world path.
    internal static class RegionAtlasLegacyReview
    {
        const string Output=RegionAtlasScene.Output,Local=RegionAtlasScene.Local;
        internal static void RequireCaptureTarget(RegionAtlasPlan plan)
        {
            if(ImpactSceneCapture.OnlyImpact&&plan.impacts.Length==0)throw new InvalidOperationException("当前种子无军事遗址连接落点，保留上版场景。");
            if(SanctuarySceneCapture.OnlySanctuary&&plan.sanctuaries.Length==0)throw new InvalidOperationException("本种子无符合桃花源条件的干燥盆地，未生成替代场景。");
        }
        static void Frame(Camera camera,RegionAtlasProfile p)=>RegionAtlasSceneBuilder.Frame(camera,p);
        public static void Capture()
        {
            if(!Object.FindObjectOfType<RegionAtlasWorld>())EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var camera=Camera.main;
            if(RegionSceneCapture.OnlyDeparture){RegionSceneCapture.CaptureDepartureInScene();return;}
            if(RegionSceneCapture.OnlyJourney){RegionSceneCapture.CaptureJourneyInScene();return;}
            if(FrozenReachCapture.OnlyReach){FrozenReachCapture.Capture(world,camera);return;}
            if(CottageWearAssets.Capturing){CottageWearAssets.Capture(world,plan,camera);return;}
            if(FreightRemainsArt.Capturing){FreightRemainsArt.Capture(world,plan,camera);return;}
            if(MiningHeadframeArt.Capturing){MiningHeadframeCapture.Capture(world,plan,camera);return;}
            if(ForestryYardArt.Capturing){ForestryYardCapture.Capture(world,plan,camera);return;}
            if(FisheryYardArt.Capturing){FisheryYardCapture.Capture(world,plan,camera);return;}
            if(SanctuaryCropArt.Capturing){SanctuaryCropCapture.Capture(world,plan,camera);return;}
            if(GaugeStationArt.Capturing){GaugeStationCapture.Capture(world,plan,camera);return;}
            if(MaintenanceShelterArt.Capturing){MaintenanceShelterCapture.Capture(world,plan,camera);return;}
            if(StationHeadingCapture.Capturing){StationHeadingCapture.Capture(world,plan,camera);return;}
            if(SnowRescueArt.Capturing){SnowRescueCapture.Capture(world,plan,camera);return;}
            if(ForestLookoutArt.Capturing){ForestLookoutCapture.Capture(world,plan,camera);return;}
            if(OverpassCapture.Capturing){OverpassCapture.Capture(world,plan,camera);return;}
            if(FishTradeArt.Capturing){SettlementExpansionCapture.Capture(world,plan,camera,true);return;}
            if(TimberTradeArt.Capturing){TimberTradeCapture.Capture(world,plan,camera);return;}
            if(MineSidingCapture.Capturing){MineSidingCapture.Capture(world,plan,camera);return;}
            if(IceFishArt.Capturing){IceFishCapture.Capture(world,plan,camera);return;}
            if(WindCedarArt.Capturing){WindCedarCapture.Capture(world,plan,camera);return;}
            if(MajorMineArt.Capturing){SettlementExpansionCapture.Capture(world,plan,camera);return;}
            if(LinePoleCapture.OnlyPoles){LinePoleCapture.After(world,plan,camera);return;}
            if(FalloutCapture.OnlyFallout){FalloutCapture.Capture(world,plan,camera);return;}
            if(SuspendedFisheryArt.OnlySupply){SuspendedFisheryArt.Capture(world,plan,camera);return;}
            if(LandmarkScaleCapture.OnlyLandmarks){LandmarkScaleCapture.Capture(world,plan,camera);return;}
            if(ForestPatchCapture.OnlyPatches){ForestPatchCapture.Capture(world,camera);return;}
            if(LaterJourneyCapture.OnlyLater){LaterJourneyCapture.Capture(world,camera);return;}
            if(CoalProspectArt.Capturing){CoalProspectArt.Capture(world,plan,camera);return;}
            if(MilitaryDispatchArt.Capturing){MilitaryDispatchArt.Capture(world,plan,camera);return;}
            if(ReportSceneCapture.OnlyReports){ReportSceneCapture.Capture(world,plan,camera);return;}
            if(SceneryCapture.OnlyScenery){SceneryCapture.Capture(world,plan,camera);return;}
            if(ConfluenceTraceCapture.OnlyConfluence){ConfluenceTraceCapture.Capture(world,plan,camera);return;}
            if(BridgeSceneCapture.OnlyBridges){BridgeSceneCapture.Capture(world,plan,camera);return;}
            if(TurnoutSceneArt.OnlyTurnouts){TurnoutSceneArt.Capture(world,plan,camera);return;}
            if(RailEarthworkCapture.OnlyEarthworks){RailEarthworkCapture.Capture(world,plan,camera);return;}
            if(BuriedHouseArt.OnlyHouses){BuriedHouseArt.Capture(world,plan,camera);return;}
            if(EvacuationCampArt.OnlyCamps){EvacuationCampArt.Capture(world,plan,camera);return;}
            if(RoadsideWorkArt.OnlyWork){RoadsideWorkArt.Capture(world,plan,camera);return;}
            if(SettlementFringeCapture.OnlyFringe){SettlementFringeCapture.Capture(world,plan,camera);return;}
            if(GlacierSceneCapture.OnlyGlacier){GlacierSceneCapture.Capture(world,plan,camera);return;}
            if(WayfindingSceneCapture.OnlyWayfinding){WayfindingSceneCapture.Capture(world,plan,camera);return;}
            if(ForestSceneCapture.OnlyForest){ForestSceneCapture.Capture(world,plan,camera);return;}
            if(SettlementArtCapture.OnlySettlements){SettlementArtCapture.Capture(world,plan,camera);return;}
            if(SettlementEdgeCapture.OnlyEdges){SettlementEdgeCapture.Capture(world,plan,camera);return;}
            if(SettlementEntranceArt.Capturing){SettlementEntranceArt.Capture(world,plan,camera);return;}
            if(StrandedBoatArt.Capturing){StrandedBoatArt.Capture(world,plan,camera);return;}
            if(RelayRuinArt.Capturing){RelayRuinArt.Capture(world,plan,camera);return;}
            if(QuietTraceArt.Capturing){QuietTraceArt.Capture(world,plan,camera);return;}
            if(BuildingWearCapture.OnlyWear){BuildingWearCapture.Capture(world,plan,camera);return;}
            if(RouteDamageCapture.OnlyDamage){RouteDamageCapture.Capture(world,plan,camera);return;}
            if(ImpactSceneCapture.OnlyImpact){ImpactSceneCapture.Capture(world,plan,camera);return;}
            if(SanctuarySceneCapture.OnlySanctuary){SanctuarySceneCapture.Capture(world,plan,camera);return;}
            if(SpringSceneCapture.OnlySpring){SpringSceneCapture.Capture(world,plan,camera);return;}
            Frame(camera,p);RegionSceneCapture.Capture(camera,Path.Combine(Output,"01-四地区全图-制作视图.png"));
            foreach(var scale in new[]{"City","Town","Village","Dwelling"}){
                var site=plan.sites.FirstOrDefault(s=>s.scale==scale&&(s.regionIndex==0||s.regionIndex==1||s.regionIndex==p.regionColumns||s.regionIndex==p.regionColumns+1));if(site==null)continue;RegionSceneCapture.Frame(camera,site.position,scale=="City"?24:18);
                RegionSceneCapture.Capture(camera,Path.Combine(Output,"02-聚落-"+scale+".png"));}
            RegionSceneCapture.Frame(camera,plan.legs[0].fork,24);RegionSceneCapture.Capture(camera,Path.Combine(Output,"03-林区岔口.png"));
            var lake=plan.nature.cells.FirstOrDefault(c=>c.lake&&c.position.x<2*p.Width&&c.position.z<2*p.Depth);
            if(lake!=null){RegionSceneCapture.Frame(camera,lake.position,35);RegionSceneCapture.Capture(camera,Path.Combine(Output,"07-汇水生成的冰湖.png"));}
            var river=plan.nature.cells.Where(c=>c.river&&c.position.x>30&&c.position.z>30&&c.position.x<2*p.Width-30&&c.position.z<2*p.Depth-30)
                .OrderByDescending(c=>c.neighbours.Count(i=>plan.nature.cells[i].river&&plan.nature.cells[i].downstream==c.id))
                .ThenByDescending(c=>c.flow).FirstOrDefault();
            if(river!=null){RegionSceneCapture.Frame(camera,river.position,48);RegionSceneCapture.Capture(camera,Path.Combine(Output,"10-河流汇合.png"));}
            var first=plan.legs[0];if(first.southBreak>0){RegionSceneCapture.Frame(camera,first.southBreakPosition,24);RegionSceneCapture.Capture(camera,Path.Combine(Output,"08-无法穿越的断轨.png"));}
            RegionSceneCapture.Frame(camera,first.spur[first.spur.Length-1],19);RegionSceneCapture.Capture(camera,Path.Combine(Output,"09-旧货场尽头.png"));
            foreach(var rule in p.traces.rules){
                var trace=plan.traces.FirstOrDefault(t=>t.ruleId==rule.id&&(t.regionIndex==0||t.regionIndex==1||t.regionIndex==p.regionColumns||t.regionIndex==p.regionColumns+1));
                if(trace==null)continue;RegionSceneCapture.Frame(camera,trace.position+Vector3.up*.5f,8);
                RegionSceneCapture.Capture(camera,Path.Combine(Output,"痕迹-"+rule.id+".png"));
            }
            Frame(camera,p);EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
    }
}
