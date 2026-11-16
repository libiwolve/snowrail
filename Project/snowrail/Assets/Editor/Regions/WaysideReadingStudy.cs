using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class WaysideReadingStudy
    {
        public static void Damage(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部核验。");
            string output=RailNetworkCandidate.Output()+"/network-handoff";Directory.CreateDirectory(output);
            EditorSceneManager.OpenScene(File.ReadAllText(RailNetworkCandidate.Output()+"/candidate.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var notes=new List<string>{plan.worldId};
            foreach(var h in plan.railNetwork.hazards){
                var edge=plan.railNetwork.edges.Single(e=>e.id==h.edgeId);
                var point=AtlasRailGeometry.At(edge.points,(h.fromArc+h.toArc)*.5f);
                var bundle=Read(point);
                string json=bundle.ToJson(true);var copy=AtlasExplorationBundle.FromJson(json);
                Require(copy.schemaVersion==5,"组合包不是v5。");
                var record=copy.networkDamage.damage.Single(d=>d.id==h.id);
                Require(record.edgeId==h.edgeId&&record.sourceId==h.sourceId&&record.kind==h.kind.ToString()&&
                    record.fromArc==h.fromArc&&record.toArc==h.toArc,"断口身份、来源或弧段丢失。");
                Require(Vector3.Distance(record.missingRailPath.First(),AtlasRailGeometry.At(edge.points,h.fromArc))<.001f&&
                    Vector3.Distance(record.missingRailPath.Last(),AtlasRailGeometry.At(edge.points,h.toArc))<.001f,"断口端点不对应原轨。");
                foreach(bool end in new[]{false,true}){
                    float arc=end?h.toArc:h.fromArc;var outward=end?record.toOutward:record.fromOutward;
                    var expected=AtlasRailGeometry.At(edge.points,arc+(end?.1f:-.1f))-AtlasRailGeometry.At(edge.points,arc);
                    Require(Vector3.Dot(outward,expected.normalized)>.999f,"断口外向指错侧。");
                }
                copy.networkDamage.damage=Array.Empty<AtlasNetworkDamageRecord>();
                bool rejected=false;try{copy.Validate();}catch(ArgumentException){rejected=true;}
                Require(rejected,"丢失网络详情未被拒绝。");
                var before=JsonUtility.ToJson(plan.railNetwork);
                record.missingRailPath[0]+=Vector3.one*100;
                Require(JsonUtility.ToJson(plan.railNetwork)==before,"导出数据反写了权威路网。");
                File.WriteAllText(output+"/"+h.kind+".json",json);notes.Add(h.kind+" endpoint, direction, detached data, roundtrip and missing record checks passed");
            }
            var home=plan.sites.First(s=>s.inhabitedHousehold&&s.supplemental);
            Require(Read(home.position).networkDamage.damage.Length==0,"远方断口泄漏到住户查询。");
            File.WriteAllLines(output+"/local-result.txt",notes);
            CompleteExports();
            AtlasExplorationBundle Read(Vector3 point){
                if(!AtlasExplorationBundle.TryCapture(world,point,3,Vector2.zero,Vector2.up,1,"network-handoff",0,out var b,out var error))throw new InvalidDataException(error);
                return b;
            }
        }
        // Can finish file compatibility checks without reopening or generating any region.
        public static void CompleteExports(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部核验。");
            string output=RailNetworkCandidate.Output()+"/network-handoff";
            var notes=new List<string>();
            foreach(var kind in Enum.GetValues(typeof(AtlasNetworkHazardKind))){
                var bundle=AtlasExplorationBundle.FromJson(File.ReadAllText(output+"/"+kind+".json"));
                Require(bundle.schemaVersion==5&&bundle.networkDamage.damage.Any(d=>d.kind==kind.ToString()),"缺少实际断口导出。");
                notes.Add(bundle.worldId+" "+kind+" v5 export read");
            }
            // Historical files are real prior exports, not fabricated downgrade tests.
            string docs=Path.GetFullPath(Application.dataPath+"/../../../Docs");
            foreach(string relative in new[]{"Examples/AtlasExplorationBundleV1/damage.json","Examples/AtlasExplorationBundleV2/interior.json",
                "Examples/AtlasExplorationBundleV3/site-n1487.json","地区远征第二版照片集-2026-11-14/铁路隧道接入/exploration.json"}){
                var old=AtlasExplorationBundle.FromJson(File.ReadAllText(Path.Combine(docs,relative)));
                Require(old.networkDamage==null,"旧版本被误认为已查询网络。");notes.Add("legacy v"+old.schemaVersion+" read");
            }
            File.WriteAllLines(output+"/result.txt",notes);Debug.Log("NETWORK_HANDOFF_EXPORTS_PASS");
        }
        // Read the saved candidate in a temporary editor session. Never change or resave the scene.
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部核验。");
            var path=RailNetworkCandidate.Output();
            EditorSceneManager.OpenScene(File.ReadAllText(path+"/candidate.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var journey=UnityEngine.Object.FindObjectOfType<RegionAtlasJourney>();
            var network=plan.railNetwork;var notes=new List<string>{plan.worldId};
            foreach(var h in network.hazards){
                var edge=network.edges.Single(e=>e.id==h.edgeId);var point=AtlasRailGeometry.At(edge.points,(h.fromArc+h.toArc)*.5f);
                var reading=Compare(point);Require(reading.railDamage.Contains(Id(h.id)),"缺少"+h.kind);
                if(h.kind==AtlasNetworkHazardKind.NuclearGap)Require(reading.area.Places.Any(p=>p.Kind=="impact-military-ruin"),"弹坑和断路必须共存。");
                notes.Add(h.kind+" "+reading.area.CenterCell+" "+reading.area.Rejection);
            }
            var served=network.nodes.Single(n=>!string.IsNullOrEmpty(n.placeId));
            var yard=plan.traces.Single(t=>t.id==served.placeId);
            var coal=Compare(served.position);
            Require(coal.humanTraces.Contains(Id(yard.id))&&coal.area.Places.Single(p=>p.PlaceId==Id(yard.id)).RouteConnected,"煤仓未登记接轨。");
            var house=plan.sites.First(s=>s.inhabitedHousehold&&s.supplemental);
            var home=Compare(house.position);
            Require(home.inhabitedHouseholds.Contains(Id(house.id))&&!home.humanTraces.Contains(Id(house.id))&&!home.area.Places.Single(p=>p.PlaceId==Id(house.id)).RouteConnected,"离轨住户混入遗留物或车站。");
            var record=plan.reports.First();var outside=Compare(record.position);
            Require(!outside.railDamage.Any()&&plan.reports.All(r=>!Known(r)),"路况记录提前泄漏远方断轨。");
            Require(AtlasRouteIntel.Read(world,record.id,record.position,true,false)&&Known(record),"主动阅读没有揭示对应路线。");
            Require(plan.reports.Where(r=>r.hazardEdgeId!=record.hazardEdgeId).All(r=>!Known(r)),"一次阅读泄漏其他线路。");
            Require(!AtlasWaysideReading.TryRead(world,new Vector3(float.NaN,0,0),4,out _,out var invalid)&&invalid=="InvalidPosition","无效坐标未拒绝。");
            notes.Add("connected trace="+yard.id+"; off-rail inhabited="+house.id+"; local read revealed one obstruction only");
            File.WriteAllText(path+"/wayside-loader.json",JsonUtility.ToJson(coal,true));
            File.WriteAllLines(path+"/wayside-reading.txt",notes);Debug.Log("WAYSIDE_READING_PASS "+plan.worldId);

            bool Known(AtlasReport r)=>AtlasNetworkReports.KnownObstruction(world,r.junctionNodeId,r.outgoingEdgeId);
            string Id(string id)=>plan.worldId+"/"+id;
            AtlasWaysideReading Compare(Vector3 point){
                // Feed the actual leading-car adapter a fixed coordinate; no play mode or movement simulation.
                journey.cars[0].position=point;
                if(!journey.TryReadWayside(3,out var train,out string err))throw new InvalidDataException(err);
                if(!AtlasExplorationBundle.TryCapture(world,point,3,Vector2.zero,Vector2.up,1,"wayside",31,out var bundle,out err))throw new InvalidDataException(err);
                var stop=AtlasWaysideReading.FromArea(world,bundle.context.Area);
                Require(JsonUtility.ToJson(train)==JsonUtility.ToJson(stop),"沿途与探险现场不一致。");
                var center=bundle.fallout.cells.Single(c=>c.cellId==stop.area.CenterCell);
                Require(center.waterUnsafe==train.unsafeWaterAtCenter&&center.unusableResourceIds.SequenceEqual(train.unusableResourcesAtCenter),"中心污染读数不一致。");
                return train;
            }
        }
        static void Require(bool passed,string message){if(!passed)throw new InvalidDataException(message);}
    }
}
