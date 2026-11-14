using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Source art includes curated town models, tree atlases and paint fields.
    // Every world terrain, forest, rail and engineering block is generated here.
    public static class PcgWhiteWorldGeneration
    {
        public const string Source="Assets/Art/WhiteSnowSource/LocalSandboxCache/G1cSnowJourney/Presentation.asset";
        public const string Folder="Assets/LocalWhiteSnowWorld";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        public const string DemoScene=Folder+"/G1cClassroomDemo.unity";
        public const string DemoProfile=Folder+"/ClassroomTiming.asset";
        static string Output=>Environment.GetEnvironmentVariable("P1_WHITE_COLD");
        static PcgWorldPresentation Load(){
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Source);
            if(!p||!p.world||!p.sharedSurface||p.sharedSurface.world!=p.world)throw new InvalidOperationException("白雪源配方缺失");
            if(AssetDatabase.GetDependencies(Source,true).Any(f=>f.StartsWith("Assets/Local",StringComparison.Ordinal)))throw new Exception("Source still depends on generated local data");
            p.sharedSurface.Validate();PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);return p;
        }
        public static void PreparePackage(){
            try{
                if(!Application.isBatchMode)throw new Exception("Batch source preparation only");
                var p=Load();Directory.CreateDirectory("Library/WhiteWorldSource");
                var input=PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null);
                PcgGenerationFingerprint.SaveNew("Library/WhiteWorldSource/input-files.json",input);
                File.WriteAllText("Library/WhiteWorldSource/ready.txt","Source dependency closure has no local world/cache; cold generation remains unproven.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/首次生成白雪长途沙盘")]
        public static void OpenOrBuild(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());return;}
            Build();
        }
        public static void Batch(){
            try{if(!Application.isBatchMode||string.IsNullOrEmpty(Output))throw new Exception("Cold output directory required");Build();File.WriteAllText(Path.Combine(Output,"generated.txt"),ScenePath);EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Build()=>PcgSourceWorldBuilder.Build(Load(),Folder,"WhiteSnow",Note);
        static void Note(string message){Debug.Log(message);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"progress.txt"),message);}
        public static void Drive(){
            if(!Application.isBatchMode||string.IsNullOrEmpty(Output))throw new Exception("Batch output required");
            EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("P1_WHITE_DEMO")=="1"?DemoScene:ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());EditorApplication.EnterPlaymode();
        }
    }
}

