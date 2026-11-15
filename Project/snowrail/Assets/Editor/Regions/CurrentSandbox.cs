using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Daily entry, configuration and regeneration share one explicit source recipe.
    // Historical authoring tools retain their original RegionAtlasScene entry points.
    public static class CurrentSandbox
    {
        public const string ProfilePath=RegionAtlasScene.Art+"/WatershedStudy/AtlasCandidate.asset";
        public const string Local=RegionAtlasScene.Local+"/WatershedStudy";
        const string Output="../../美术/地区远征-当前沙盘";
        [MenuItem("Snowrail/沙盘/打开当前沙盘")]
        public static void Open(){
            if(!MayChangeScene())return;
            var profile=Profile();
            if(!File.Exists(Local+"/latest.txt")){Generate(profile);return;}
            var scene=File.ReadAllText(Local+"/latest.txt").Trim();
            if(!File.Exists(scene))throw new FileNotFoundException("已保存沙盘缺失，请检查本地文件或主动重新生成。",scene);
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            if(!world||world.profile!=profile)throw new InvalidDataException("当前沙盘与日常配方不一致，保留场景，请检查配置。");
        }
        [MenuItem("Snowrail/沙盘/配置")]
        public static void Configure(){Selection.activeObject=Profile();}
        [MenuItem("Snowrail/沙盘/重新生成")]
        public static void Build(){if(MayChangeScene())Generate(Profile());}
        static bool MayChangeScene(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            return Application.isBatchMode||EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }
        static RegionAtlasProfile Profile(){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);
            if(!profile||!profile.nature||profile.nature.terrainMode!=AtlasTerrainMode.WatershedRanges)
                throw new InvalidOperationException("缺少当前连续山系沙盘配方，请同步完整源码资产。");
            profile.Validate();return profile;
        }
        static void Generate(RegionAtlasProfile profile){
            using(var lease=new PcgGenerationAssetLease(profile))RegionAtlasScene.BuildRetained(profile,Local,Output,()=>{
                var world=Object.FindObjectOfType<RegionAtlasWorld>();
                Debug.Log("CURRENT_SANDBOX_SAVED "+world.document.name+" scene="+EditorSceneManager.GetActiveScene().path);
            });
        }
        public static void CheckEntry(){
            var result=JsonUtility.FromJson<WatershedFirstLegRide.Result>(File.ReadAllText(WatershedFirstLegRide.Report));
            Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(result.worldId!=plan.worldId||result.scene!=EditorSceneManager.GetActiveScene().path||
                result.seconds-result.waitingSeconds<120||result.seconds-result.waitingSeconds>180)
                throw new InvalidDataException("当前入口不是首段试车通过的世界。");
            Configure();if(Selection.activeObject!=world.profile)throw new InvalidDataException("配置入口错配。");
            if(plan.springs.Length==0||plan.sanctuaries.Length==0||plan.impacts.Length==0||plan.mineSidings.Length==0)
                throw new InvalidDataException("当前交付缺少已接入的主要地标。");
            File.WriteAllText(Local+"/daily-entry.txt",plan.worldId+"\n"+result.scene+"\n"+ProfilePath);
            Debug.Log("CURRENT_SANDBOX_ENTRY_PASS "+plan.worldId+" firstLeg="+result.seconds);
        }
    }
}
