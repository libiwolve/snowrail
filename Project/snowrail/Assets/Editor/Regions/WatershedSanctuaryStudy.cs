using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class WatershedSanctuaryStudy
    {
        const string Art=RegionAtlasScene.Art+"/WatershedStudy";
        public static void Diagnose(){Inspect(false);}
        public static void Build(){Inspect(true);}
        static void Inspect(bool build){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Art+"/AtlasCandidate.asset");
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            if(build){
                var cfg=AssetDatabase.LoadAssetAtPath<AtlasSanctuaryProfile>(Art+"/Sanctuary.asset");
                if(!cfg){cfg=UnityEngine.Object.Instantiate(profile.sanctuary);cfg.name="WatershedSanctuary";AssetDatabase.CreateAsset(cfg,Art+"/Sanctuary.asset");}
                cfg.maximumInteriorRelief=10;cfg.basinFloorInset=2;profile.sanctuary=cfg;EditorUtility.SetDirty(cfg);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
            }
            var notes=new List<string>();var result=AtlasSanctuaryPlanner.Select(plan,profile,notes.Add);
            string folder="../../美术/地区远征-流域桃花源/"+plan.worldId;Directory.CreateDirectory(folder);
            File.WriteAllLines(folder+(build?"/candidate-selection.txt":"/selection.txt"),notes);Debug.Log("SANCTUARY_SELECTION count="+result.Length+" "+string.Join("; ",notes));
            if(build){if(result.Length!=1)throw new InvalidOperationException("未找到满足既有土方/日照/水源约束的粮谷。");WatershedJourneyStudy.Build();}
        }
    }
}
