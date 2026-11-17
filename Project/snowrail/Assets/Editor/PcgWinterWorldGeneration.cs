using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Presentation;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgWinterWorldGeneration
    {
        public const string Folder="Assets/LocalWinterJourney";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        public const string DemoScene=Folder+"/G1cClassroomDemo.unity";
        static string Output=>Environment.GetEnvironmentVariable("P1_WINTER_COLD");
        public static PcgWorldPresentation Load(){
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWinterSourceLibrary.ProfilePath);
            if(!p||!p.world||!p.sharedSurface||p.sharedSurface.world!=p.world||!p.vegetation||!p.vegetation.shareTreeModels)
                throw new InvalidOperationException("冬季旅程源配方缺失或未接线。");
            if(AssetDatabase.GetDependencies(PcgWinterSourceLibrary.ProfilePath,true).Any(x=>x.StartsWith("Assets/Local",StringComparison.Ordinal)))
                throw new InvalidOperationException("冬季旅程源配方不能依赖本机缓存。");
            if(!p.railEngineering)throw new InvalidOperationException("冬季旅程必须连接独立的桥梁与路基配置 railEngineering。");
            PcgWorldRailEngineering.ValidateProfile(p);
            p.sharedSurface.Validate();PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);return p;
        }
        [MenuItem("Snowrail/冬季群落旅程/打开或首次生成")]
        public static void OpenOrBuild(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());return;}
            Build();
        }
        static void Build()=>PcgSourceWorldBuilder.Build(Load(),Folder,"WinterJourney",Note);
        public static void Batch(){
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(Output))throw new InvalidOperationException("请指定首次生成记录目录。");
                Build();File.WriteAllText(Path.Combine(Output,"generated.txt"),ScenePath);EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Note(string value){Debug.Log(value);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"progress.txt"),value);}
        public static void PreparePackage(){
            try{
                if(!Application.isBatchMode)throw new InvalidOperationException("Batch preparation required");
                var p=Load();Directory.CreateDirectory("Library/WinterWorldSource");
                PcgGenerationFingerprint.SaveNew("Library/WinterWorldSource/input-files.json",PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null));
                File.WriteAllText("Library/WinterWorldSource/ready.txt","No local cache dependencies. Fresh project generation remains separate acceptance.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void Drive(){
            if(!Application.isBatchMode||string.IsNullOrEmpty(Output))throw new InvalidOperationException("Batch output required");
            EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("P1_WINTER_DEMO")=="1"?DemoScene:ScenePath);
            File.WriteAllText(Path.Combine(Output,"reopened.txt"),PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene()));EditorApplication.EnterPlaymode();
        }
    }
}
