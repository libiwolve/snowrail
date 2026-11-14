using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class WinterExplorationScene
    {
        const string Folder="Assets/LocalWinterFoodWorldV01/";
        const string ScenePath=Folder+"G1cExplorationJourney.unity";
        const string ProfilePath=WinterFoodWorldSource.Folder+"/ExplorationFog.asset";
        [MenuItem("Snowrail/粮食盆地长途沙盘/打开或生成探索旅程")]
        internal static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())Prepare();}
        internal static void Prepare(string folder=Folder)
        {
            folder=folder.TrimEnd('/')+"/";
            string scenePath=folder+"G1cExplorationJourney.unity";
            var profile=AssetDatabase.LoadAssetAtPath<PcgExplorationFogProfile>(ProfilePath);
            if(!profile)throw new InvalidDataException("缺少粮食盆地探索迷雾配置："+ProfilePath);
            profile.Validate();
            if(!File.Exists(folder+"complete.txt"))throw new InvalidOperationException("请先从源生成完整粮食沙盘。");
            var exists=File.Exists(scenePath);
            var scene=EditorSceneManager.OpenScene(exists?scenePath:folder+"G1cSnowJourney.unity");
            PcgSavedWorldScene.Verify(scene);
            var world=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
            if(!exists)
            {
                var component=world.consumers.AddComponent<PcgExplorationJourney>();
                component.profile=profile;component.world=world;component.mapView=UnityEngine.Object.FindObjectOfType<PcgTrainJourneyCamera>();
                if(!component.mapView||!component.mapView.observer||!component.mapView.journey)throw new InvalidOperationException("缺少实际列车或沙盘观察相机。");
                if(!EditorSceneManager.SaveScene(scene,scenePath))throw new IOException("无法保存探索旅程。");
                scene=EditorSceneManager.OpenScene(scenePath);PcgSavedWorldScene.Verify(scene);
                world=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
            }
            var fog=world.consumers.GetComponent<PcgExplorationJourney>();
            if(!fog||fog.profile!=profile||fog.world!=world||!fog.mapView||!fog.mapView.observer)throw new InvalidDataException("探索旅程引用不完整。");
        }
        public static void VerifyDrive()
        {
            string dir=Environment.GetEnvironmentVariable("SNOWRAIL_FOG_PROOF");
            try
            {
                if(string.IsNullOrEmpty(dir)||!Application.isBatchMode)throw new InvalidOperationException("请使用独立验收目录。");
                Prepare();EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(dir))File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
