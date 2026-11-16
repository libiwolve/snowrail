using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class NetworkExpeditionSource
    {
        public const string ProfilePath="Assets/Art/RegionAtlasV02/WatershedStudy/NetworkExpedition.asset";
        const string Local=CurrentSandbox.Local+"/UnifiedNetwork";
        const string Output="../../美术/地区远征-统一网络";
        static RegionAtlasProfile Profile(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);
            if(!p||!p.enableRailNetwork)throw new InvalidOperationException("统一网络源配方缺失或未启用。");
            p.Validate();return p;
        }
        [MenuItem("Snowrail/沙盘/制作工具/打开统一网络沙盘")]
        public static void Open(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(Local+"/latest.txt")){Generate();return;}
            string scene=File.ReadAllText(Local+"/latest.txt").Trim();
            if(!File.Exists(scene))throw new FileNotFoundException("统一网络本地场景缺失，保留指针，请检查文件。",scene);
            EditorSceneManager.OpenScene(scene);
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            if(!world||world.profile!=Profile())throw new InvalidDataException("保存的统一网络与源配置不一致。");
        }
        public static void CaptureSaved(){
            Open();var camera=Camera.main;camera.cullingMask&=~(1<<31);
            RegionSceneCapture.Capture(camera,Output+"/initial-four.png");
            var journey=UnityEngine.Object.FindObjectOfType<RegionAtlasJourney>();
            RegionSceneCapture.Frame(camera,journey.cars[0].position,18);
            RegionSceneCapture.Capture(camera,Output+"/departure.png");
            Debug.Log("UNIFIED_NETWORK_CAPTURE_SAVED");
        }
        [MenuItem("Snowrail/沙盘/制作工具/生成统一网络沙盘")]
        public static void Generate(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var p=Profile();
            using(var lease=new PcgGenerationAssetLease(p))
                RegionAtlasScene.BuildRetained(p,Local,Output,()=>Debug.Log("UNIFIED_NETWORK_SCENE_SAVED"));
        }
        // Assemble from retained natural/settlement facts first, without generating visuals or changing daily entry.
        public static void AssembleSaved(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台装配。");
            string scene=File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim();
            var input=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            string output=RailNetworkCandidate.Output()+"/unified";Directory.CreateDirectory(output);
            var p=Profile();RegionAtlasPlan plan;
            using(var lease=new PcgGenerationAssetLease(p))plan=AtlasNetworkAssembly.Build(input,p);
            File.WriteAllText(output+"/assembled.json",JsonUtility.ToJson(plan));
            File.WriteAllText(output+"/source.txt",scene+"\n"+ProfilePath+"\nASSEMBLY_SAVED");
            Debug.Log("UNIFIED_NETWORK_FACTS_SAVED "+output);
        }
    }
}
