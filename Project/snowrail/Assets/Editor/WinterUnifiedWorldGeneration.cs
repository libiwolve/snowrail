using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class WinterUnifiedWorldGeneration
    {
        public const string Folder="Assets/LocalWinterUnifiedWorldV01";
        public const string ScenePath=Folder+"/G1cSnowJourney.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_UNIFIED");
        static PcgWorldPresentation Load()
        {
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
            if(!p||!p.world||!p.sharedSurface||!p.landscape||!p.places||!p.vegetation||!p.thermalShore)
                throw new InvalidDataException("统一源配置不完整。");
            if(AssetDatabase.GetDependencies(WinterLandscapeSource.Presentation,true).Any(path=>path.StartsWith("Assets/Local",StringComparison.Ordinal)))
                throw new InvalidDataException("统一源配方依赖本地生成缓存。");
            foreach(var binding in p.places.bindings)
                if(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(binding.appearance))!=binding.appearanceGuid ||
                    AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(binding.appearance.prefab))!=binding.prefabGuid)
                    throw new InvalidDataException("地点资产 GUID 或 Prefab 引用已变化："+binding.placeId);
            PcgWorldRailEngineering.ValidateProfile(p);p.sharedSurface.Validate();p.thermalShore.Validate();
            PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);return p;
        }
        public static void Build()
        {
            try
            {
                if(string.IsNullOrEmpty(Output))throw new InvalidOperationException("缺少统一世界生成记录目录。");
                PcgSourceWorldBuilder.Build(Load(),Folder,"WinterUnifiedWorldV01",note=>
                {Debug.Log(note);File.WriteAllText(Path.Combine(Output,"progress.txt"),note);});
                File.WriteAllText(Path.Combine(Output,"generated.txt"),ScenePath+"; same-source terrain/ecology/places, normal and 90-second classroom scenes saved/reopened. Driving acceptance remains separate.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/统一长途世界/打开已保存沙盘")]
        public static void Open()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath))throw new FileNotFoundException("统一沙盘尚未生成。");
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
        }
        public static void Drive()
        {
            try
            {
                string scene=Environment.GetEnvironmentVariable("SNOWRAIL_UNIFIED_DEMO")=="1"?Folder+"/G1cClassroomDemo.unity":ScenePath;
                string proof=PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(scene));
                File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("P1_G1C_DRIVE"),"reopened.txt"),proof);
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("P1_G1C_DRIVE"),"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
