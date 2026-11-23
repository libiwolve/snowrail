using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTrainJourneyScene
    {
        public const string ScenePath=PcgLocalScenePaths.BuildStages+"/P1TrainJourneyLocal.unity";
        public const string ProfilePath="Assets/Settings/LongJourneyP1/P1TrainJourney.asset";
        [MenuItem("Snowrail/开发诊断/P1生成中间层/生成或打开列车连接")]
        public static void OpenOrBuild()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请在编辑状态打开实车旅程。");
            PcgWorldEnvironment.VerifyExisting();
            if(File.Exists(ScenePath)){EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Build();
        }
        internal static void Build()
        {
            PcgWorldEnvironment.VerifyExisting();
            if(File.Exists(ScenePath))throw new InvalidOperationException("保留已有实车场景，请先备份再重新生成。");
            EditorSceneManager.OpenScene(PcgWorldEnvironment.ScenePath);
            var environment=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var world=environment.world;var map=world.LoadMapData();var rail=world.LoadFinalRail(map);var stations=world.LoadStations(map,rail);
            var profile=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(ProfilePath);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<PcgTrainJourneyProfile>();profile.name="P1TrainJourney";
                profile.cars=AssetDatabase.LoadAssetAtPath<TrainCarSet>("Assets/Settings/LongJourneyP1/P1TrainCars.asset");
                profile.placeholderMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/LongJourneyP1/P1Terrain.mat");
                AssetDatabase.CreateAsset(profile,ProfilePath);
            }
            profile.Validate();
            if(Object.FindObjectOfType<PcgMapSystem>())throw new InvalidOperationException("独立环境不应含另一地图服务。");
            var serviceRoot=new GameObject("P1 Map Service");serviceRoot.transform.position=world.mapSource.RootOffset;
            var service=serviceRoot.AddComponent<PcgMapSystem>();service.enabled=false;service.mapSource=world.mapSource;service.generationSettings=world.settings;
            var bootstrap=new GameObject("P1 Verified World").AddComponent<PcgWorldBootstrap>();
            var consumers=new GameObject("P1 World Consumers");consumers.SetActive(false);
            bootstrap.world=world;bootstrap.mapSystem=service;bootstrap.consumers=consumers;
            bootstrap.expectedTerrainRevision=world.mapSource.Revision;bootstrap.expectedCurveHash=rail.File.pHash;
            bootstrap.expectedStationHash=stations.SourceHash;
            var focus=GameObject.Find("P1 Environment Focus").transform;
            var journey=consumers.AddComponent<PcgTrainJourney>();journey.world=bootstrap;journey.profile=profile;journey.detailFocus=focus;
            var camera=Camera.main;var follow=camera.gameObject.AddComponent<PcgTrainJourneyCamera>();follow.journey=journey;follow.observer=camera;
            foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
            {
                stream.detail.observers=new[]{camera};stream.detail.detailFoci=new[]{focus};
                PrefabUtility.RecordPrefabInstancePropertyModifications(stream.detail);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath);
        }
        public static void BuildPlayer()
        {
            BuildPlayer(false);
        }
        public static void BuildDressedPlayer()
        {
            BuildPlayer(true);
        }
        static void BuildPlayer(bool dressed)
        {
            const string evidence="Library/P1TrainJourneyBuild";Directory.CreateDirectory(evidence);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Build in the independent validation project.");
                PcgWorldEnvironment.RepairObserverBindings();
                if(!File.Exists(ScenePath))Build();
                else PcgWorldEnvironment.VerifyExisting();
                if(dressed)PcgLandmarkScene.OpenCurrent();
                string playerScene=dressed?PcgLandmarkScene.ScenePath:ScenePath;
                EditorSceneManager.OpenScene(playerScene);
                var view=Camera.main;var focus=GameObject.Find("P1 Environment Focus").transform;
                foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
                {
                    stream.detail.observers=new[]{view};stream.detail.detailFoci=new[]{focus};
                    PrefabUtility.RecordPrefabInstancePropertyModifications(stream.detail);
                }
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                EditorSceneManager.OpenScene(playerScene);
                foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
                    if(stream.detail.observers.Length!=1 || !stream.detail.observers[0] || stream.detail.detailFoci.Length!=1 || !stream.detail.detailFoci[0])
                        throw new InvalidOperationException("Reopened train scene lost observer/focus references: "+stream.name);
                string output=Path.GetFullPath(dressed?"Builds/P1JourneyDressed/P1JourneyDressed.exe":"Builds/P1TrainJourney/P1TrainJourney.exe");Directory.CreateDirectory(Path.GetDirectoryName(output));
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{playerScene},locationPathName=output,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                File.WriteAllText(evidence+"/verified.txt",result.summary.result+"\nBytes="+result.summary.totalSize+"\nErrors="+result.summary.totalErrors+"\nWarnings="+result.summary.totalWarnings);
                EditorApplication.Exit(result.summary.result==BuildResult.Succeeded?0:1);
            }
            catch(Exception error){File.WriteAllText(evidence+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
