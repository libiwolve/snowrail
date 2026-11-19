using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RailCorridorStudy
    {
        const string Routes=RegionAtlasScene.Art+"/WatershedStudy/CorridorRoutes.asset";
        const string Output="../../美术/地区远征-备选走廊";
        static RegionRouteRules Rules(RegionAtlasProfile p){
            var r=AssetDatabase.LoadAssetAtPath<RegionRouteRules>(Routes);
            if(!r){r=Object.Instantiate(p.routeRules);r.name="CorridorRoutes";AssetDatabase.CreateAsset(r,Routes);}
            r.alternateCorridorRings=6;r.alternateCorridorCost=4;r.corridorJunctionRadius=24;
            EditorUtility.SetDirty(r);AssetDatabase.SaveAssets();return r;
        }
        static RegionAtlasPlan Saved()=>JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim())+"/Atlas.json"));
        static AtlasSanctuaryProfile Sanctuary(RegionAtlasProfile p){
            string path=RegionAtlasScene.Art+"/WatershedStudy/CorridorSanctuary.asset";
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSanctuaryProfile>(path);
            if(!cfg){cfg=Object.Instantiate(p.sanctuary);cfg.name="CorridorSanctuary";AssetDatabase.CreateAsset(cfg,path);}
            cfg.maximumRailDistance=200;EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();return cfg;
        }
        public static void Probe(){
            var original=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            var p=Object.Instantiate(original);p.routeRules=Rules(original);p.Validate();
            var before=Saved();var plan=Saved();AtlasSettlementPlanner.Populate(plan,p);AtlasTransportPlanner.Connect(plan,p);
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/route-probe.json",JsonUtility.ToJson(plan));
            string summary=Describe(before,plan);File.WriteAllText(Output+"/probe.txt",summary);Debug.Log("CORRIDOR_PROBE "+summary);Object.DestroyImmediate(p);
        }
        static string Describe(RegionAtlasPlan before,RegionAtlasPlan after){
            string report="Near means within 20 map units of the other through line; samples every 5 units, excluding 35 units around fork/merge. Static geometry only.\n";
            for(int i=0;i<after.legs.Length;i++)report+=$"leg {i+1}: {Measure(before.legs[i])} -> {Measure(after.legs[i])}\n";
            return report;
        }
        static string Measure(AtlasLeg l){
            float length=RegionAtlasPlan.Length(l.south),near=0,total=0,sum=0;
            for(float a=0;a<length;a+=5){var p=AtlasRailGeometry.At(l.south,a);
                if(AtlasTracePlanner.Horizontal(p,l.fork)<35||AtlasTracePlanner.Horizontal(p,l.merge)<35)continue;
                var q=AtlasRailGeometry.At(l.north,RegionAtlasPlan.ClosestArc(l.north,p));float d=AtlasTracePlanner.Horizontal(p,q);
                total++;sum+=d;if(d<20)near++;
            }
            return $"southLength={length:F1}, closeShare={near/Mathf.Max(1,total):P1}, meanGap={sum/Mathf.Max(1,total):F1}";
        }
        public static void Build(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            string oldScene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();var before=Saved();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);var previous=p.routeRules;var previousSanctuary=p.sanctuary;bool promoted=false;
            p.routeRules=Rules(p);p.sanctuary=Sanctuary(p);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            try{using(var lease=new PcgGenerationAssetLease(p))RegionAtlasScene.BuildRetained(p,WatershedBaseline.Local+"/CorridorStudy",Output,()=>{
                var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();var plan=world.Plan;
                if(JsonUtility.ToJson(before.nature)!=JsonUtility.ToJson(plan.nature))throw new InvalidDataException("走廊不得修改自然框架。");
                if(plan.legs.First().startSiteId!=before.legs.First().startSiteId||plan.legs.Last().endSiteId!=before.legs.Last().endSiteId)throw new InvalidDataException("走廊改变远征起终点。");
                if(plan.mineSidings.Length==0||plan.springs.Length==0||plan.sanctuaries.Length==0||plan.impacts.Length==0||plan.routeDamage.Length<3)throw new InvalidDataException("主要地标或断路缺失，保留原日常世界。");
                var choices=plan.legs.Select(l=>l.End(0)==AtlasRouteEnd.Through?0:l.End(1)==AtlasRouteEnd.Through?1:-1).ToArray();
                if(choices.Any(c=>c<0))throw new InvalidDataException("远征没有可通路线。");
                void Touch(Vector3 a,Vector3 b){if(Vector3.Distance(a,b)>.01f)throw new InvalidDataException("铁路接头不连通。");}
                for(int i=0;i<plan.legs.Length;i++){var l=plan.legs[i];Touch(l.north[0],l.south[0]);Touch(l.north.Last(),l.south.Last());
                    Touch(l.approach.Last(),l.south[0]);Touch(l.south.Last(),l.departure[0]);
                    if(i+1<plan.legs.Length){Touch(l.departure.Last(),l.connector[0]);Touch(l.connector.Last(),plan.legs[i+1].approach[0]);}}
                Touch(plan.Route(choices).Last(),plan.legs.Last().exit);
                string folder=Output+"/"+plan.worldId;Directory.CreateDirectory(folder);File.WriteAllText(folder+"/result.txt",plan.worldId+"\nbaseline="+before.worldId+"\n"+Describe(before,plan));
                AtlasOverviewCapture.Capture(world,plan,Camera.main);
                File.WriteAllText(WatershedBaseline.Local+"/CorridorStudy/previous-daily.txt",oldScene);
                File.WriteAllText(WatershedBaseline.Local+"/latest.txt",UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path);promoted=true;
                Debug.Log("CORRIDOR_SAVED "+plan.worldId);
            });}finally{if(!promoted){p.routeRules=previous;p.sanctuary=previousSanctuary;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();}}
        }
    }
}
